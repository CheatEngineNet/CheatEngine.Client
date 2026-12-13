using System.Collections.Immutable;

using CheatEngine.Client.Core.Dispatching;
using CheatEngine.Client.Core.Domains;
using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Core.Tests.TestSupport;
using CheatEngine.Client.Debugging;
using CheatEngine.Client.Inspection;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Core.Tests.Domains;

/// <summary>Exercises admission, target lifetime and the debugger cleanup protocol without starting a debugger.</summary>
[Trait("Qualification", "Q56")]
public sealed class LocalDebuggerClientTests
{
	private readonly CoreLifetime _lifetime = InertCoreLifetime.Create();
	private readonly FakeDebugger _port = new();

	private LocalDebuggerClient Service => new(new SdkMainThreadDispatcher(_lifetime, new InlineMainThreadInvoker()), _lifetime, _port);

	[Fact]
	public void AcquiredSessionCopiesBreakpointsAndDetachesExactlyOnce()
	{
		CancellationToken token = TestContext.Current.CancellationToken;
		using ILocalDebuggerSession session = Service.Start(123, token);
		Assert.Equal(123, session.ProcessId);
		Assert.True(session.GetState(token).IsDebugging);
		Assert.Equal(new Address(42), Assert.Single(session.GetBreakpoints(new InspectionCollectionRequest(1), token)));
		session.Pause(token);
		Assert.True(session.GetState(token).IsPaused);
		session.ResumeExecution(token);
		Assert.False(session.GetState(token).IsPaused);
		Assert.True(session.Detach().IsComplete);
		Assert.True(session.Release().IsComplete);
		Assert.Equal(1, _port.Detaches);
		Assert.False(session.TryPause(out _, token));
		Assert.False(_port.Paused);
	}

	[Fact]
	public void RejectedStartCannotPublishASessionOrDetachAnExistingDebugger()
	{
		_port.Reject = true;
		Assert.False(Service.TryStart(123, out ILocalDebuggerSession? session, out CheatEngineFailure failure,
			TestContext.Current.CancellationToken));
		Assert.Null(session);
		Assert.Equal(CheatEngineFailureKind.OperationRejected, failure.Kind);
		Assert.Equal(0, _port.Detaches);
	}

	[Fact]
	public void TargetChangeReleasesThePreviousSessionAndReportsUnconfirmedCleanup()
	{
		using ILocalDebuggerSession session = Service.Start(123, TestContext.Current.CancellationToken);
		_port.RefuseDetach = true;
		_ = _lifetime.TargetSelection.Advance("Processes.Attach");
		Assert.Equal(1, _port.Detaches);
		Assert.True(session.RequiresManualRecovery);
		Assert.Equal(LeaseReleaseKind.CleanupUnconfirmed, session.LastReleaseOutcome?.Kind);
		Assert.False(session.Release().IsComplete);
		Assert.Equal(1, _port.Detaches);
	}

	[Theory]
	[InlineData(false, false, CheatEngineHostEffect.Completed)]
	[InlineData(true, false, CheatEngineHostEffect.CleanupUnconfirmed)]
	[InlineData(false, true, CheatEngineHostEffect.CleanupUnconfirmed)]
	public void TargetChangeDuringStartPreservesTheFailureAndReportsCleanup(bool refuseDetach, bool throwOnDetach,
		CheatEngineHostEffect expected)
	{
		_port.DuringStart = () => _lifetime.TargetSelection.Advance("Processes.Attach");
		_port.RefuseDetach = refuseDetach;
		_port.ThrowOnDetach = throwOnDetach;
		Assert.False(Service.TryStart(123, out ILocalDebuggerSession? session, out CheatEngineFailure failure,
			TestContext.Current.CancellationToken));

		Assert.Null(session);
		Assert.Equal(CheatEngineFailureKind.TargetChanged, failure.Kind);
		Assert.Equal("LocalDebugger.Start", failure.Operation);
		Assert.Equal(expected, failure.HostEffect);
		Assert.Equal(1, _port.Detaches);
	}

	[Fact]
	public void CancellationPreventsStart()
	{
		Assert.False(Service.TryStart(123, out _, out CheatEngineFailure failure, new CancellationToken(true)));
		Assert.Equal(CheatEngineFailureKind.Cancelled, failure.Kind);
		Assert.Equal(0, _port.Starts);
	}

	[Fact]
	public void DetachedSdkRefusesStartupWithoutPublishingAHandle()
	{
		LocalDebuggerClient service = new(new SdkMainThreadDispatcher(_lifetime, new InlineMainThreadInvoker()),
			_lifetime, new SdkDebuggerPort());
		CheatEngineOperationException error = Assert.Throws<CheatEngineOperationException>(() =>
			service.Start(Environment.ProcessId, TestContext.Current.CancellationToken));

		Assert.Equal(CheatEngineFailureKind.OperationRejected, error.Failure.Kind);
		Assert.Equal("LocalDebugger.Start", error.Failure.Operation);
		Assert.IsType<InvalidOperationException>(error.Failure.Exception);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(65_537)]
	public void InvalidBreakpointBoundsNeverReachTheDebugger(int limit)
	{
		CancellationToken token = TestContext.Current.CancellationToken;
		using ILocalDebuggerSession session = Service.Start(123, token);
		InspectionCollectionRequest request = limit == 0 ? default : new InspectionCollectionRequest(limit);
		Assert.Throws<ArgumentOutOfRangeException>("request", () => session.GetBreakpoints(request, token));
		Assert.Equal(0, _port.BreakpointReads);
	}

	[Theory]
	[InlineData(-1, InspectionStatus.Success, CheatEngineFailureKind.InvalidHostResult)]
	[InlineData(2, InspectionStatus.Success, CheatEngineFailureKind.InvalidHostResult)]
	[InlineData(1, InspectionStatus.DestinationTooSmall, CheatEngineFailureKind.ResultLimitExceeded)]
	public void FailedBreakpointReadsNeverPublishAPartialList(int count, InspectionStatus status,
		CheatEngineFailureKind expected)
	{
		CancellationToken token = TestContext.Current.CancellationToken;
		using ILocalDebuggerSession session = Service.Start(123, token);
		InspectionCollectionRequest request = new(1);
		_port.BreakpointCount = count;
		_port.BreakpointStatus = status;

		Assert.False(session.TryGetBreakpoints(request, out ImmutableArray<Address> result,
			out CheatEngineFailure failure, token));
		Assert.True(result.IsEmpty);
		Assert.Equal(expected, failure.Kind);
		CheatEngineOperationException error = Assert.Throws<CheatEngineOperationException>(() =>
			session.GetBreakpoints(request, token));
		Assert.Equal(expected, error.Failure.Kind);
		Assert.Equal("LocalDebugger.GetBreakpoints", error.Failure.Operation);
	}

	[Fact]
	public void CancelledCommandsLeaveTheSessionUsable()
	{
		CancellationToken token = TestContext.Current.CancellationToken;
		using ILocalDebuggerSession session = Service.Start(123, token);
		CancellationToken cancelled = new(true);
		Assert.Throws<CheatEngineOperationCanceledException>(() => session.GetState(cancelled));
		Assert.Throws<CheatEngineOperationCanceledException>(() => session.Pause(cancelled));
		Assert.False(_port.Paused);

		session.Pause(token);
		Assert.Throws<CheatEngineOperationCanceledException>(() => session.ResumeExecution(cancelled));
		Assert.True(_port.Paused);
		session.ResumeExecution(token);
		Assert.False(_port.Paused);
	}

	private sealed class FakeDebugger : IDebuggerPort, IDebuggerHandle
	{
		internal bool Reject;
		internal bool RefuseDetach;
		internal bool ThrowOnDetach;
		internal Action? DuringStart;
		internal bool Paused;
		internal int Detaches;
		internal int Starts;
		internal int BreakpointReads;
		internal int BreakpointCount = 1;
		internal InspectionStatus BreakpointStatus = InspectionStatus.Success;
		public int ProcessId => 123;

		public bool Start(int processId, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out IDebuggerHandle? handle)
		{
			Starts++;
			DuringStart?.Invoke();
			handle = Reject ? null : this;
			return !Reject;
		}

		public bool TryGetState(out DebuggerObservation state)
		{
			state = new DebuggerObservation(Paused, true, 1, true, false, false);
			return true;
		}

		public InspectionStatus TryGetBreakpoints(Span<Address> buffer, out int count)
		{
			BreakpointReads++;
			buffer[0] = new Address(42);
			count = BreakpointCount;
			return BreakpointStatus;
		}

		public bool TryPause()
		{
			Paused = true;
			return true;
		}

		public bool TryResume()
		{
			Paused = false;
			return true;
		}

		public bool TryDetach()
		{
			Detaches++;
			if (ThrowOnDetach)
			{
				throw new InvalidOperationException("The debugger host is no longer available.");
			}

			return !RefuseDetach;
		}
	}
}
