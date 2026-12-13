using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Debugging;
using CheatEngine.Client.Dispatching;
using CheatEngine.Client.Inspection;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Debugging;
using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Core.Domains;

internal interface IDebuggerPort
{
	public bool Start(int processId, [NotNullWhen(true)] out IDebuggerHandle? handle);
}

internal interface IDebuggerHandle
{
	public int ProcessId
	{
		get;
	}
	public bool TryGetState(out DebuggerObservation state);
	public InspectionStatus TryGetBreakpoints(Span<Address> buffer, out int count);
	public bool TryPause();
	public bool TryResume();
	public bool TryDetach();
}

internal sealed class SdkDebuggerPort : IDebuggerPort
{
	public bool Start(int processId, [NotNullWhen(true)] out IDebuggerHandle? handle)
	{
		handle = null;
		if (!LocalDebuggerSession.TryStart(processId, out LocalDebuggerSession? session))
		{
			return false;
		}

		handle = new Handle(session);
		return true;
	}

	private sealed class Handle(LocalDebuggerSession session) : IDebuggerHandle
	{
		public int ProcessId => session.ProcessId;
		public bool TryGetState(out DebuggerObservation state) => session.TryGetState(out state);
		public InspectionStatus TryGetBreakpoints(Span<Address> buffer, out int count) => session.TryGetBreakpoints(buffer, out count);
		public bool TryPause() => session.TryPause();
		public bool TryResume() => session.TryResume();
		public bool TryDetach() => session.TryDetach();
	}
}

internal sealed class LocalDebuggerClient(ICheatEngineDispatcher dispatcher, CoreLifetime lifetime, IDebuggerPort port)
	: ILocalDebuggerClient
{
	public bool TryStart(int expectedProcessId, [NotNullWhen(true)] out ILocalDebuggerSession? session,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		const string Operation = "LocalDebugger.Start";
		lifetime.ThrowIfInactive(Operation);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(expectedProcessId);
		session = null;
		long epoch = lifetime.TargetSelection.Epoch;
		DebuggerLease? acquired = null;
		CheatEngineFailure? registrationFailure = null;
		if (!SdkBoundary.TryInvoke(dispatcher, Operation, Acquire, CheatEngineHostEffect.Unknown, lifetime,
				out failure, cancellationToken))
		{
			acquired?.Dispose();
			return false;
		}

		if (acquired is null)
		{
			failure = registrationFailure ?? Rejected(Operation);
			return false;
		}

		session = acquired;
		return true;

		void Acquire()
		{
			lifetime.TargetSelection.ThrowIfExpired(epoch, Operation);
			if (!port.Start(expectedProcessId, out IDebuggerHandle? handle))
			{
				return;
			}

			try
			{
				acquired = new DebuggerLease(dispatcher, lifetime, epoch, handle);
				acquired.Register(lifetime, epoch);
			}
			catch (Exception registration)
			{
				acquired = null;
				UnpublishedRelease released = UnpublishedRelease.Capture(handle, DetachHandle);
				if (registration is not (CheatEngineClientException or ObjectDisposedException))
				{
					throw;
				}

				registrationFailure = released.RegistrationFailed(lifetime, Operation, registration, "the new debugger session");
			}
		}
	}

	public ILocalDebuggerSession Start(int expectedProcessId, CancellationToken cancellationToken = default)
	{
		if (!TryStart(expectedProcessId, out ILocalDebuggerSession? session, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return session;
	}

	private static CheatEngineFailure Rejected(string operation) => new(CheatEngineFailureKind.OperationRejected,
		operation, "The selected local process or debugger could not confirm the requested state. Check CE before retrying.");

	private static LeaseReleaseOutcome DetachHandle(IDebuggerHandle handle) => handle.TryDetach()
		? new LeaseReleaseOutcome(LeaseReleaseKind.Released, CheatEngineHostEffect.Completed)
		: new LeaseReleaseOutcome(LeaseReleaseKind.CleanupUnconfirmed, CheatEngineHostEffect.Unknown);

	private sealed class DebuggerLease(ICheatEngineDispatcher dispatcher, CoreLifetime lifetime, long epoch,
		IDebuggerHandle handle)
		: HostResourceLease("LocalDebugger.Release", dispatcher, lifetime.Diagnostics), ILocalDebuggerSession
	{
		private readonly ICheatEngineDispatcher _dispatcher = dispatcher;

		public int ProcessId => handle.ProcessId;

		public bool TryGetState(out DebuggerObservation state, out CheatEngineFailure failure,
			CancellationToken cancellationToken = default)
		{
			DebuggerObservation captured = default;
			bool ok = Invoke("LocalDebugger.GetState", () => handle.TryGetState(out captured), out failure, cancellationToken);
			state = ok ? captured : default;
			return ok;
		}

		public DebuggerObservation GetState(CancellationToken cancellationToken = default)
		{
			if (!TryGetState(out DebuggerObservation result, out CheatEngineFailure failure, cancellationToken))
			{
				failure.Throw(cancellationToken);
			}

			return result;
		}

		public bool TryGetBreakpoints(InspectionCollectionRequest request, out ImmutableArray<Address> addresses,
			out CheatEngineFailure failure, CancellationToken cancellationToken = default)
		{
			const string Operation = "LocalDebugger.GetBreakpoints";
			if (request.MaximumItems is < 1 or > 65_536)
			{
				throw new ArgumentOutOfRangeException(nameof(request));
			}

			addresses = [];
			Address[] buffer = new Address[request.MaximumItems];
			int count = 0;
			InspectionStatus status = InspectionStatus.InvalidResult;
			if (!Invoke(Operation, Read, out failure, cancellationToken) || !InspectionClient.TryMap(status, Operation, out failure))
			{
				return false;
			}

			addresses = ImmutableArray.Create(buffer, 0, count);
			return true;

			bool Read()
			{
				status = handle.TryGetBreakpoints(buffer, out count);
				if (status == InspectionStatus.Success && (count < 0 || count > buffer.Length))
				{
					status = InspectionStatus.InvalidResult;
				}

				return true;
			}
		}

		public ImmutableArray<Address> GetBreakpoints(InspectionCollectionRequest request, CancellationToken cancellationToken = default)
		{
			if (!TryGetBreakpoints(request, out ImmutableArray<Address> result, out CheatEngineFailure failure, cancellationToken))
			{
				failure.Throw(cancellationToken);
			}

			return result;
		}

		public bool TryPause(out CheatEngineFailure failure, CancellationToken cancellationToken = default) =>
			Invoke("LocalDebugger.Pause", handle.TryPause, out failure, cancellationToken);

		public void Pause(CancellationToken cancellationToken = default)
		{
			if (!TryPause(out CheatEngineFailure failure, cancellationToken))
			{
				failure.Throw(cancellationToken);
			}
		}

		public bool TryResumeExecution(out CheatEngineFailure failure, CancellationToken cancellationToken = default) =>
			Invoke("LocalDebugger.ResumeExecution", handle.TryResume, out failure, cancellationToken);

		public void ResumeExecution(CancellationToken cancellationToken = default)
		{
			if (!TryResumeExecution(out CheatEngineFailure failure, cancellationToken))
			{
				failure.Throw(cancellationToken);
			}
		}

		public LeaseReleaseOutcome Detach() => Release();

		protected override LeaseReleaseOutcome ReleaseOnMainThread() => DetachHandle(handle);

		private bool Invoke(string operation, Func<bool> work, out CheatEngineFailure failure, CancellationToken cancellationToken)
		{
			lifetime.ThrowIfDispatchRefused(operation);
			bool ok = false;
			if (!SdkBoundary.TryInvoke(_dispatcher, operation, Execute, CheatEngineHostEffect.Unknown,
					lifetime, out failure, cancellationToken))
			{
				return false;
			}

			if (!ok)
			{
				failure = Rejected(operation);
			}

			return ok;

			void Execute()
			{
				lifetime.TargetSelection.ThrowIfExpired(epoch, operation);
				ok = !IsReleased && !RequiresManualRecovery && work();
			}
		}
	}
}
