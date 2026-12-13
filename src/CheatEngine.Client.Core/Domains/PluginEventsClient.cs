using System.Diagnostics.CodeAnalysis;

using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Dispatching;
using CheatEngine.Client.Events;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.AddressList;
using CheatEngine.SDK.Engine.Events;

namespace CheatEngine.Client.Core.Domains;

internal sealed class PluginEventsClient(ICheatEngineDispatcher dispatcher, CoreLifetime lifetime, TableClient tables)
	: IPluginEventsClient
{
	public bool TryStartTimer(int milliseconds, Action tick, [NotNullWhen(true)] out IPluginSubscription? subscription,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(milliseconds);
		ArgumentNullException.ThrowIfNull(tick);
		return Register("PluginEvents.StartTimer", null,
			() => HostSubscription.TryStartTimer(milliseconds, tick, out HostSubscription? result) ? result : null,
			out subscription, out failure, cancellationToken);
	}

	public IPluginSubscription StartTimer(int milliseconds, Action tick, CancellationToken cancellationToken = default)
	{
		if (!TryStartTimer(milliseconds, tick, out IPluginSubscription? result, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return result;
	}

	public bool TryRegisterHotkey(ReadOnlySpan<int> keys, Action handler, [NotNullWhen(true)] out IPluginSubscription? subscription,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(handler);
		if (keys.Length is < 1 or > 5)
		{
			throw new ArgumentOutOfRangeException(nameof(keys));
		}

		// Reject bad arguments before the dispatch boundary translates SDK exceptions into host failures.
		for (int i = 0; i < keys.Length; i++)
		{
			if (keys[i] is < 1 or > 254 || keys[..i].Contains(keys[i]))
			{
				throw new ArgumentException("Expected distinct virtual keys from 1 to 254.", nameof(keys));
			}
		}

		int[] chord = keys.ToArray();
		return Register("PluginEvents.RegisterHotkey", null,
			() => HostSubscription.TryRegisterHotkey(chord, handler, out HostSubscription? result) ? result : null,
			out subscription, out failure, cancellationToken);
	}

	public IPluginSubscription RegisterHotkey(ReadOnlySpan<int> keys, Action handler, CancellationToken cancellationToken = default)
	{
		if (!TryRegisterHotkey(keys, handler, out IPluginSubscription? result, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return result;
	}

	public bool TryWatchRecord(MemoryRecordId id, bool userEditsOnly, Action handler,
		[NotNullWhen(true)] out IPluginSubscription? subscription, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(handler);
		return Register("PluginEvents.WatchRecord", id,
			() => HostSubscription.TryWatchRecord(id, userEditsOnly, handler, out HostSubscription? result) ? result : null,
			out subscription, out failure, cancellationToken);
	}

	public IPluginSubscription WatchRecord(MemoryRecordId id, bool userEditsOnly, Action handler,
		CancellationToken cancellationToken = default)
	{
		if (!TryWatchRecord(id, userEditsOnly, handler, out IPluginSubscription? result,
				out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return result;
	}

	private bool Register(string operation, MemoryRecordId? id, Func<HostSubscription?> acquire,
		[NotNullWhen(true)] out IPluginSubscription? subscription, out CheatEngineFailure failure, CancellationToken token)
	{
		lifetime.ThrowIfInactive(operation);
		subscription = null;
		Subscription? lease = null;
		bool dispatched = id.HasValue
			? tables.TryDispatchDetails(operation, id, Install, out failure, token)
			: SdkBoundary.TryInvoke(dispatcher, operation, Install, CheatEngineHostEffect.Unknown, lifetime, out failure, token);
		if (!dispatched)
		{
			lease?.Dispose();
			return false;
		}

		if (lease is null)
		{
			failure = new CheatEngineFailure(CheatEngineFailureKind.OperationRejected, operation,
				"CE refused the registration. Verify the record and check for an existing handler.");
			return false;
		}

		subscription = lease;
		return true;

		void Install()
		{
			if (acquire() is not { } handle)
			{
				return;
			}

			try
			{
				lease = new Subscription(dispatcher, lifetime, handle);
				lease.Register(lifetime);
			}
			catch
			{
				handle.Dispose();
				throw;
			}
		}
	}

	private sealed class Subscription(ICheatEngineDispatcher dispatcher, CoreLifetime lifetime, HostSubscription handle)
		: HostResourceLease("PluginEvents.Release", dispatcher, lifetime.Diagnostics), IPluginSubscription
	{
		public Exception? LastCallbackException => handle.LastCallbackException;

		protected override LeaseReleaseOutcome ReleaseOnMainThread()
		{
			try
			{
				handle.Dispose();
			}
			catch (InvalidOperationException) when (!handle.IsDisposed)
			{
				// Releasing inside the handler is refused before teardown. Retain the lease for a later attempt.
				return new LeaseReleaseOutcome(LeaseReleaseKind.CleanupUnavailable, CheatEngineHostEffect.NotStarted);
			}

			return handle.IsDisposed && handle.LastCleanupException is null
				? new LeaseReleaseOutcome(LeaseReleaseKind.Released, CheatEngineHostEffect.Completed)
				: new LeaseReleaseOutcome(LeaseReleaseKind.CleanupUnconfirmed, CheatEngineHostEffect.Unknown);
		}
	}
}
