using CheatEngine.Client.Core.Dispatching;
using CheatEngine.Client.Core.Domains.Assembly;
using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Core.Tests.TestSupport;
using CheatEngine.Client.Memory;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Assembly;
using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Runtime;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Core.Tests.Domains;

public sealed class InstructionDetailsClientTests
{
	private readonly Port _port = new();

	[Fact]
	public void BufferPreviewNeverRequiresATargetProfileAndPreservesInputAcrossDispatch()
	{
		InstructionDetailsClient details = CreateClient();
		byte[] source = [0x90];
		_port.BeforeDispatch = () => source[0] = 0;
		string text = details.DisassembleBytes(source, new Address(ulong.MaxValue), TestContext.Current.CancellationToken);
		Assert.Equal("nop", text);
		Assert.Equal(0, _port.Profiles);
		Assert.Equal(1, _port.Calls);
	}

	[Fact]
	public void AnInvalidOrCancelledPreviewDoesNotDispatch()
	{
		InstructionDetailsClient details = CreateClient();
		CancellationToken token = TestContext.Current.CancellationToken;
		Assert.Throws<ArgumentOutOfRangeException>(() => details.DisassembleBytes([], null, token));
		Assert.Throws<ArgumentOutOfRangeException>(() => details.DisassembleBytes(new byte[5], null, token));
		Assert.False(details.TryDisassembleBytes([0x90], null, out string text, out CheatEngineFailure failure,
			new CancellationToken(true)));
		Assert.Empty(text);
		Assert.Equal(CheatEngineFailureKind.Cancelled, failure.Kind);
		Assert.Equal(0, _port.Admissions);
	}

	[Fact]
	public void MetadataRequiresAProfileAndSuppressesResultsOnTargetChange()
	{
		InstructionDetailsClient details = CreateClient();
		CancellationToken token = TestContext.Current.CancellationToken;
		Assert.Equal("header", details.GetHeader(42UL, token));
		Assert.Equal(new EstimatedFunctionRange(41UL, 43UL), details.EstimateFunctionRange(42UL, token));
		Assert.Equal("nop", details.DecodeInstruction(42UL, token).Opcode);
		Assert.Equal(3, _port.Profiles);
		Assert.Equal(3, _port.Calls);

		_port.Status = InstructionOperationStatus.TargetChanged;
		Assert.False(details.TryGetHeader(42UL, out string header, out CheatEngineFailure failure, token));
		Assert.Empty(header);
		Assert.Equal(CheatEngineFailureKind.TargetChanged, failure.Kind);
		Assert.False(details.TryEstimateFunctionRange(42UL, out EstimatedFunctionRange? estimate, out failure, token));
		Assert.Null(estimate);
		Assert.Equal(CheatEngineFailureKind.TargetChanged, failure.Kind);
		Assert.Throws<CheatEngineOperationException>(() => details.DecodeInstruction(42UL, token));
	}

	[Fact]
	public void InvalidAddressesAndOversizedDecodesCannotEscapeTheAdapter()
	{
		InstructionDetailsClient details = CreateClient();
		CancellationToken token = TestContext.Current.CancellationToken;
		Assert.False(details.TryGetHeader(ulong.MaxValue, out _, out CheatEngineFailure failure, token));
		Assert.Equal(CheatEngineFailureKind.OperationRejected, failure.Kind);
		Assert.Equal(0, _port.Calls);
		_port.LongDecode = true;
		Assert.False(details.TryDecodeInstruction(42UL, out DecodedInstruction result, out failure, token));
		Assert.Equal(default, result);
		Assert.Equal(CheatEngineFailureKind.ResultLimitExceeded, failure.Kind);
		Assert.Equal("InstructionDetails.DecodeInstruction", failure.Operation);
	}

	private InstructionDetailsClient CreateClient()
	{
		CoreLifetime lifetime = InertCoreLifetime.Create();
		return new InstructionDetailsClient(new SdkMainThreadDispatcher(lifetime, new InlineMainThreadInvoker()),
			lifetime, new MemoryResourceLimits { MaximumReadBytes = 4, MaximumStringBytes = 6 }, _port);
	}

	private sealed class Port : IInstructionDetailsPort
	{
		internal Action? BeforeDispatch
		{
			get; set;
		}
		internal int Admissions
		{
			get; private set;
		}
		internal int Profiles
		{
			get; private set;
		}
		internal int Calls
		{
			get; private set;
		}
		internal bool LongDecode
		{
			get; set;
		}
		internal InstructionOperationStatus Status
		{
			get; set;
		} = InstructionOperationStatus.Success;

		public bool TryRunAdmitted(string operation, Action work, out CheatEngineFailure admissionFailure)
		{
			Admissions++;
			BeforeDispatch?.Invoke();
			admissionFailure = default;
			work();
			return true;
		}

		public InstructionOperationStatus ObserveProfile(out InstructionProfileObservation profile)
		{
			Profiles++;
			profile = new InstructionProfileObservation(default, new TargetProcessId(42), CheatEngineArchitecture.X86,
				PointerSize.Bit32);
			return InstructionOperationStatus.Success;
		}

		public InstructionOperationStatus DisassembleBytes(ReadOnlySpan<byte> bytes, Address? origin,
			int maximumUtf8Bytes, out string text)
		{
			Calls++;
			text = bytes is [0x90] && origin?.Value == ulong.MaxValue && maximumUtf8Bytes == 6 ? "nop" : "unexpected";
			return Status;
		}

		public InstructionOperationStatus GetHeader(InstructionProfileObservation profile, Address address,
			int maximumUtf8Bytes, out string header)
		{
			Calls++;
			header = "header";
			return Status;
		}

		public InstructionOperationStatus EstimateFunctionRange(InstructionProfileObservation profile, Address address,
			out EstimatedFunctionRange? range)
		{
			Calls++;
			range = new EstimatedFunctionRange(41UL, 43UL);
			return Status;
		}

		public InstructionOperationStatus DecodeInstruction(InstructionProfileObservation profile, Address address,
			int maximumUtf8Bytes, out DecodedInstruction instruction)
		{
			Calls++;
			instruction = new DecodedInstruction(address, "", "nop", "", "", LongDecode ? [1, 2, 3, 4, 5] : [0x90]);
			return Status;
		}
	}
}
