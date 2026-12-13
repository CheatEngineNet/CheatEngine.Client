using System.Collections.Immutable;

using CheatEngine.Client.Core.Dispatching;
using CheatEngine.Client.Core.Domains;
using CheatEngine.Client.Core.Domains.Assembly;
using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Core.Tests.TestSupport;
using CheatEngine.Client.Inspection;
using CheatEngine.Client.Memory;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Assembly;
using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Runtime;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Core.Tests.Domains;

public sealed class HostFeatureTests
{
	private static readonly Address Location = new(0x4100);
	private readonly Port _port = new();
	private readonly CoreLifetime _lifetime = InertCoreLifetime.Create();

	[Fact]
	[Trait("Qualification", "Q49")]
	public void CommentsPreserveUnicodeAndClearOnlyOnRequest()
	{
		AssemblyCommentClient comments = Comments();
		CancellationToken token = TestContext.Current.CancellationToken;
		Assert.Empty(comments.GetComment(Location, token));
		comments.SetComment(Location, "λ🙂", token);
		Assert.Equal("λ🙂", comments.GetComment(Location, token));
		comments.ClearComment(Location, token);
		Assert.Empty(comments.GetComment(Location, token));
		Assert.Equal(5, _port.Admissions);
		Assert.Equal(2, _port.Edits);
	}

	[Fact]
	public void TextValidationPrecedesDispatchAndCountsUtf8Bytes()
	{
		AssemblyCommentClient comments = Comments();
		CancellationToken token = TestContext.Current.CancellationToken;
		foreach (string invalid in (string[]) ["a\0b", "λ🙂x", "\ud800"])
		{
			Assert.ThrowsAny<ArgumentException>(() => comments.TrySetComment(Location, invalid, out _, token));
		}

		Assert.Throws<ArgumentNullException>(() => comments.SetComment(Location, null!, token));
		Assert.Equal(0, _port.Admissions);
	}

	[Fact]
	public void ACommentReadNeverPublishesTextAfterFailure()
	{
		_port.Text = "private";
		AssemblyCommentClient comments = Comments();
		Assert.False(comments.TryGetComment(Location, out string text, out CheatEngineFailure failure,
			TestContext.Current.CancellationToken));
		Assert.Empty(text);
		Assert.Equal(CheatEngineFailureKind.ResultLimitExceeded, failure.Kind);
		Assert.Equal(CheatEngineHostEffect.Completed, failure.HostEffect);
		Assert.DoesNotContain(_port.Text, failure.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(false, CheatEngineHostEffect.NotStarted)]
	[InlineData(true, CheatEngineHostEffect.Unknown)]
	public void AnEditIsNeverRetriedOnTargetChange(bool attempted, CheatEngineHostEffect expected)
	{
		_port.EditAttempted = attempted;
		_port.EditStatus = InstructionOperationStatus.TargetChanged;
		Assert.False(Comments().TryClearComment(Location, out CheatEngineFailure failure,
			TestContext.Current.CancellationToken));
		Assert.Equal(CheatEngineFailureKind.TargetChanged, failure.Kind);
		Assert.Equal("AssemblyComments.ClearComment", failure.Operation);
		Assert.Equal(expected, failure.HostEffect);
		Assert.Equal(1, _port.Edits);
	}

	[Fact]
	public void ACommentOutsideTheSelectedAddressWidthNeverReachesTheHost()
	{
		Assert.False(Comments().TrySetComment(new Address(0x1_0000_0000), "note", out CheatEngineFailure failure,
			TestContext.Current.CancellationToken));
		Assert.Equal(CheatEngineFailureKind.OperationRejected, failure.Kind);
		Assert.Equal(CheatEngineHostEffect.NotStarted, failure.HostEffect);
		Assert.Equal(0, _port.Edits);
	}

	[Fact]
	public void DetachedLuaAdmissionRejectsCommentEditsBeforeTheyStart()
	{
		AssemblyCommentClient comments = new(new SdkMainThreadDispatcher(_lifetime, new InlineMainThreadInvoker()),
			_lifetime, new MemoryResourceLimits(), SdkInstructionPort.Instance);
		CheatEngineActivationExpiredException error = Assert.Throws<CheatEngineActivationExpiredException>(() =>
			comments.ClearComment(Location, TestContext.Current.CancellationToken));
		Assert.Equal("AssemblyComments.ClearComment", error.Failure.Operation);
		Assert.Equal(CheatEngineHostEffect.NotStarted, error.Failure.HostEffect);
	}

	[Fact]
	public void AFailedProfileStopsCommentReadsAndEditsBeforeAccess()
	{
		_port.ProfileStatus = InstructionOperationStatus.TargetNotSelected;
		_port.Text = "saved";
		AssemblyCommentClient comments = Comments();
		CancellationToken token = TestContext.Current.CancellationToken;
		CheatEngineOperationException read = Assert.Throws<CheatEngineOperationException>(() =>
			comments.GetComment(Location, token));
		CheatEngineOperationException write = Assert.Throws<CheatEngineOperationException>(() =>
			comments.SetComment(Location, "edit", token));

		Assert.Equal("AssemblyComments.GetComment", read.Failure.Operation);
		Assert.Equal("AssemblyComments.SetComment", write.Failure.Operation);
		Assert.Equal(CheatEngineFailureKind.TargetNotAttached, read.Failure.Kind);
		Assert.Equal(CheatEngineFailureKind.TargetNotAttached, write.Failure.Kind);
		Assert.Equal(CheatEngineHostEffect.NotStarted, write.Failure.HostEffect);
		Assert.Equal(0, _port.Edits);
		Assert.Equal("saved", _port.Text);
	}

	[Fact]
	public void DetachedDiagnosticsCannotReturnAnIdleStateInsteadOfAnError()
	{
		HostDiagnosticsClient host = new(new SdkMainThreadDispatcher(_lifetime, new InlineMainThreadInvoker()),
			_lifetime, new SdkHostDiagnosticsPort());
		CancellationToken token = TestContext.Current.CancellationToken;
		Refused("GetDebuggerStarted", () => host.GetDebuggerStarted(token));
		Refused("GetDebuggerPaused", () => host.GetDebuggerPaused(token));
		Refused("GetDbvmInitialized", () => host.GetDbvmInitialized(token));
		Refused("GetSpeedFactor", () => host.GetSpeedFactor(token));
		Refused("GetBreakpoints", () => host.GetBreakpoints(new InspectionCollectionRequest(1), token));

		static void Refused(string operation, Action read)
		{
			CheatEngineOperationException error = Assert.Throws<CheatEngineOperationException>(read);
			Assert.Equal($"HostDiagnostics.{operation}", error.Failure.Operation);
			Assert.Equal(CheatEngineFailureKind.OperationRejected, error.Failure.Kind);
			Assert.IsType<InvalidOperationException>(error.InnerException);
		}
	}

	[Fact]
	[Trait("Qualification", "Q50")]
	public void DiagnosticQueriesAreIndependentAndCopyOnlyTheReportedItems()
	{
		HostDiagnosticsClient host = Diagnostics();
		CancellationToken token = TestContext.Current.CancellationToken;
		Assert.Equal(0, _port.Queries);
		Assert.True(host.GetDebuggerStarted(token));
		Assert.False(host.GetDebuggerPaused(token));
		Assert.False(host.GetDbvmInitialized(token));
		Assert.Equal(1.25, host.GetSpeedFactor(token));
		Assert.Equal([Location], host.GetBreakpoints(new InspectionCollectionRequest(2), token));
		Assert.Equal(5, _port.Queries);
	}

	[Theory]
	[InlineData(InspectionStatus.NotFound, CheatEngineFailureKind.NotFound)]
	[InlineData(InspectionStatus.GlobalUnavailable, CheatEngineFailureKind.CapabilityUnavailable)]
	[InlineData(InspectionStatus.LuaFailure, CheatEngineFailureKind.LuaError)]
	[InlineData(InspectionStatus.DestinationTooSmall, CheatEngineFailureKind.ResultLimitExceeded)]
	[InlineData(InspectionStatus.InvalidResult, CheatEngineFailureKind.InvalidHostResult)]
	public void AnUnavailableQueryNeverReturnsAFabricatedValue(InspectionStatus status, CheatEngineFailureKind kind)
	{
		_port.Status = status;
		HostDiagnosticsClient host = Diagnostics();
		CancellationToken token = TestContext.Current.CancellationToken;
		Assert.False(host.TryGetBreakpoints(new InspectionCollectionRequest(2), out ImmutableArray<Address> points,
			out CheatEngineFailure failure, token));
		Assert.True(points.IsEmpty);
		Assert.Equal(kind, failure.Kind);
		Assert.False(host.TryGetSpeedFactor(out double factor, out failure, token));
		Assert.Equal(0, factor);
		Assert.Equal(kind, failure.Kind);
		Assert.False(host.TryGetDebuggerStarted(out bool started, out failure, token));
		Assert.False(started);
		Assert.Equal(kind, failure.Kind);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(65537)]
	[InlineData(int.MaxValue)]
	public void BreakpointLimitsAreCheckedBeforeDispatch(int maximum)
	{
		InspectionCollectionRequest request = maximum == 0 ? default : new InspectionCollectionRequest(maximum);
		Assert.Throws<ArgumentOutOfRangeException>(() => Diagnostics().GetBreakpoints(request,
			TestContext.Current.CancellationToken));
		Assert.Equal(0, _port.Queries);
	}

	[Fact]
	public void InvalidBreakpointCountsCannotEscapeAsPartialLists()
	{
		_port.Count = 2;
		Assert.False(Diagnostics().TryGetBreakpoints(new InspectionCollectionRequest(1),
			out ImmutableArray<Address> points, out CheatEngineFailure failure, TestContext.Current.CancellationToken));
		Assert.True(points.IsEmpty);
		Assert.Equal(CheatEngineFailureKind.InvalidHostResult, failure.Kind);
	}

	[Fact]
	public void CancellationPreventsBothKindsOfHostCalls()
	{
		CancellationToken canceled = new(true);
		Assert.False(Comments().TrySetComment(Location, "test", out CheatEngineFailure failure, canceled));
		Assert.Equal(CheatEngineFailureKind.Cancelled, failure.Kind);
		Assert.False(Diagnostics().TryGetDbvmInitialized(out _, out failure, canceled));
		Assert.Equal(CheatEngineFailureKind.Cancelled, failure.Kind);
		Assert.Equal(0, _port.Admissions);
		Assert.Equal(0, _port.Queries);
	}

	[Fact]
	public void ExpiredActivationCannotAccessEitherService()
	{
		using ControlledCoreLifetimeContext context = new();
		CoreLifetime lifetime = new(context);
		SdkMainThreadDispatcher dispatcher = new(lifetime, new InlineMainThreadInvoker());
		AssemblyCommentClient comments = new(dispatcher, lifetime, new MemoryResourceLimits(), _port);
		HostDiagnosticsClient diagnostics = new(dispatcher, lifetime, _port);
		context.IsCurrent = false;
		CancellationToken token = TestContext.Current.CancellationToken;
		Assert.Throws<CheatEngineActivationExpiredException>(() => comments.TryClearComment(Location, out _, token));
		Assert.Throws<CheatEngineActivationExpiredException>(() => diagnostics.TryGetDebuggerStarted(out _, out _, token));
		Assert.Equal(0, _port.Admissions);
		Assert.Equal(0, _port.Queries);
	}

	private AssemblyCommentClient Comments()
	{
		return new AssemblyCommentClient(new SdkMainThreadDispatcher(_lifetime, new InlineMainThreadInvoker()),
			_lifetime, new MemoryResourceLimits { MaximumStringBytes = 6 }, _port);
	}

	private HostDiagnosticsClient Diagnostics()
	{
		return new HostDiagnosticsClient(new SdkMainThreadDispatcher(_lifetime, new InlineMainThreadInvoker()),
			_lifetime, _port);
	}

	private sealed class Port : IAssemblyCommentPort, IHostDiagnosticsPort
	{
		internal int Admissions
		{
			get; private set;
		}
		internal int Edits
		{
			get; private set;
		}
		internal int Queries
		{
			get; private set;
		}
		internal string Text { get; set; } = string.Empty;
		internal int Count { get; set; } = 1;
		internal InspectionStatus Status { get; set; } = InspectionStatus.Success;
		internal InstructionOperationStatus ProfileStatus { get; set; } = InstructionOperationStatus.Success;
		internal bool EditAttempted { get; set; } = true;
		internal InstructionOperationStatus EditStatus { get; set; } = InstructionOperationStatus.Success;

		public bool TryRunAdmitted(string operation, Action work, out CheatEngineFailure admissionFailure)
		{
			Admissions++;
			admissionFailure = default;
			work();
			return true;
		}

		public InstructionOperationStatus ObserveProfile(out InstructionProfileObservation profile)
		{
			profile = new InstructionProfileObservation(default, new TargetProcessId(42), CheatEngineArchitecture.X86, PointerSize.Bit32);
			return ProfileStatus;
		}

		public InstructionOperationStatus ReadComment(InstructionProfileObservation profile, Address address,
			int maximumUtf8Bytes, out string comment)
		{
			comment = Text;
			return System.Text.Encoding.UTF8.GetByteCount(Text) > maximumUtf8Bytes
				? InstructionOperationStatus.OutputTooLong
				: InstructionOperationStatus.Success;
		}

		public InstructionOperationStatus WriteComment(InstructionProfileObservation profile, Address address,
			string comment, out bool callAttempted)
		{
			Edits++;
			callAttempted = EditAttempted;
			if (callAttempted)
			{
				Text = comment;
			}

			return EditStatus;
		}

		public InspectionStatus GetBreakpoints(Span<Address> destination, out int count)
		{
			Queries++;
			destination[0] = Location;
			count = Count;
			return Status;
		}

		public InspectionStatus GetDebuggerStarted(out bool started)
		{
			Queries++;
			started = true;
			return Status;
		}

		public InspectionStatus GetDebuggerPaused(out bool paused)
		{
			Queries++;
			paused = false;
			return Status;
		}

		public InspectionStatus GetSpeedFactor(out double factor)
		{
			Queries++;
			factor = 1.25;
			return Status;
		}

		public InspectionStatus GetDbvmInitialized(out bool initialized)
		{
			Queries++;
			initialized = false;
			return Status;
		}
	}
}
