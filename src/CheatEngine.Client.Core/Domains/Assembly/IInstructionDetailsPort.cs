using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Assembly;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Core.Domains.Assembly;

internal interface IInstructionDetailsPort
{
	public bool TryRunAdmitted(string operation, Action work, out CheatEngineFailure admissionFailure);
	public InstructionOperationStatus ObserveProfile(out InstructionProfileObservation profile);
	public InstructionOperationStatus DisassembleBytes(ReadOnlySpan<byte> bytes, Address? origin,
		int maximumUtf8Bytes, out string text);
	public InstructionOperationStatus GetHeader(InstructionProfileObservation profile, Address address,
		int maximumUtf8Bytes, out string header);
	public InstructionOperationStatus EstimateFunctionRange(InstructionProfileObservation profile, Address address,
		out EstimatedFunctionRange? range);
	public InstructionOperationStatus DecodeInstruction(InstructionProfileObservation profile, Address address,
		int maximumUtf8Bytes, out DecodedInstruction instruction);
}
