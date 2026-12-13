using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Assembly;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Core.Domains.Assembly;

/// <summary>Reuses the instruction port's admission and profile observation without opening another session.</summary>
internal sealed class SdkInstructionDetailsPort : IInstructionDetailsPort
{
	public bool TryRunAdmitted(string operation, Action work, out CheatEngineFailure admissionFailure)
	{
		return SdkInstructionPort.Instance.TryRunAdmitted(operation, work, out admissionFailure);
	}

	public InstructionOperationStatus ObserveProfile(out InstructionProfileObservation profile)
	{
		return SdkInstructionPort.Instance.ObserveProfile(out profile);
	}

	public InstructionOperationStatus DisassembleBytes(ReadOnlySpan<byte> bytes, Address? origin,
		int maximumUtf8Bytes, out string text)
	{
		return InstructionDetails.TryDisassembleBytes(bytes, origin,
			maximumUtf8Bytes, out text);
	}

	public InstructionOperationStatus GetHeader(InstructionProfileObservation profile, Address address,
		int maximumUtf8Bytes, out string header)
	{
		return InstructionDetails.TryGetHeader(profile.Sdk, address,
			maximumUtf8Bytes, out header);
	}

	public InstructionOperationStatus EstimateFunctionRange(InstructionProfileObservation profile, Address address,
		out EstimatedFunctionRange? range)
	{
		return InstructionDetails.TryEstimateFunctionRange(profile.Sdk, address,
			out range);
	}

	public InstructionOperationStatus DecodeInstruction(InstructionProfileObservation profile, Address address,
		int maximumUtf8Bytes, out DecodedInstruction instruction)
	{
		return InstructionDetails.TryDecodeInstruction(profile.Sdk, address,
			maximumUtf8Bytes, out instruction);
	}
}
