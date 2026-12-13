using System.Diagnostics.CodeAnalysis;

using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Dispatching;
using CheatEngine.Client.Events;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.AddressList;
using CheatEngine.SDK.Engine.Events;

namespace CheatEngine.Client.Core.Domains;

/// <summary>Installs a callback on the host thread, returning null when CE refuses registration.</summary>
internal interface IPluginEventPort
{
	public IPluginEventHandle? StartTimer(int milliseconds, Action tick);
	public IPluginEventHandle? RegisterHotkey(ReadOnlySpan<int> keys, Action handler);
	public IPluginEventHandle? WatchRecord(MemoryRecordId id, bool userEditsOnly, Action handler);
}

internal interface IPluginEventHandle : IDisposable
{
	public bool IsDisposed
	{
		get;
	}

	public Exception? LastCallbackException
	{
		get;
	}

	public Exception? LastCleanupException
	{
		get;
	}
}

internal sealed class SdkPluginEventPort : IPluginEventPort
{
	public IPluginEventHandle? StartTimer(int milliseconds, Action tick) =>
		HostSubscription.TryStartTimer(milliseconds, tick, out HostSubscription? result) ? new Handle(result) : null;

	public IPluginEventHandle? RegisterHotkey(ReadOnlySpan<int> keys, Action handler) =>
		HostSubscription.TryRegisterHotkey(keys, handler, out HostSubscription? result) ? new Handle(result) : null;

	public IPluginEventHandle? WatchRecord(MemoryRecordId id, bool userEditsOnly, Action handler) =>
		HostSubscription.TryWatchRecord(id, userEditsOnly, handler, out HostSubscription? result) ? new Handle(result) : null;

	private sealed class Handle(HostSubscription owner) : IPluginEventHandle
	{
		public bool IsDisposed => owner.IsDisposed;
		public Exception? LastCallbackException => owner.LastCallbackException;
		public Exception? LastCleanupException => owner.LastCleanupException;
		public void Dispose() => owner.Dispose();
	}
}

internal sealed class PluginEventsClient(ICheatEngineDispatcher dispatcher, CoreLifetime lifetime, TableClient tables,
	IPluginEventPort port) : IPluginEventsClient
{
	internal PluginEventsClient(ICheatEngineDispatcher dispatcher, CoreLifetime lifetime, TableClient tables)
		: this(dispatcher, lifetime, tables, new SdkPluginEventPort())
	{
	}

	public bool TryStartTimer(int milliseconds, Action tick, [NotNullWhen(true)] out IPluginSubscription? subscription,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(milliseconds);
		ArgumentNullException.ThrowIfNull(tick);
		return Register("PluginEvents.StartTimer", null,
			() => port.StartTimer(milliseconds, tick),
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
			() => port.RegisterHotkey(chord, handler),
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
			() => port.WatchRecord(id, userEditsOnly, handler),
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

	private bool Register(string operation, MemoryRecordId? id, Func<IPluginEventHandle?> acquire,
		[NotNullWhen(true)] out IPluginSubscription? subscription, out CheatEngineFailure failure, CancellationToken token)
	{
		lifetime.ThrowIfInactive(operation);
		subscription = null;
		Subscription? lease = null;
		CheatEngineFailure? registrationFailure = null;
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
			failure = registrationFailure ?? new CheatEngineFailure(CheatEngineFailureKind.OperationRejected, operation,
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
			catch (Exception registration)
			{
				lease = null;
				UnpublishedRelease released = UnpublishedRelease.Capture(handle, ReleaseHandle);
				if (registration is not (CheatEngineClientException or ObjectDisposedException))
				{
					throw;
				}

				registrationFailure = released.RegistrationFailed(lifetime, operation, registration, "the new subscription");
			}
		}
	}

	private static LeaseReleaseOutcome ReleaseHandle(IPluginEventHandle handle)
	{
		handle.Dispose();
		return handle.IsDisposed && handle.LastCleanupException is null
			? new LeaseReleaseOutcome(LeaseReleaseKind.Released, CheatEngineHostEffect.Completed)
			: new LeaseReleaseOutcome(LeaseReleaseKind.CleanupUnconfirmed, CheatEngineHostEffect.Unknown);
	}

	private sealed class Subscription(ICheatEngineDispatcher dispatcher, CoreLifetime lifetime, IPluginEventHandle handle)
		: HostResourceLease("PluginEvents.Release", dispatcher, lifetime.Diagnostics), IPluginSubscription
	{
		public Exception? LastCallbackException => handle.LastCallbackException;

		protected override LeaseReleaseOutcome ReleaseOnMainThread()
		{
			try
			{
				return ReleaseHandle(handle);
			}
			catch (InvalidOperationException) when (!handle.IsDisposed)
			{
				// Releasing inside the handler is refused before teardown. Retain the lease for a later attempt.
				return new LeaseReleaseOutcome(LeaseReleaseKind.CleanupUnavailable, CheatEngineHostEffect.NotStarted);
			}
		}
	}
}
