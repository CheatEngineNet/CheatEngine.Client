using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Assembly;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Core.Domains.Assembly;

/// <summary>One admitted call with a verified selected target. A failed edit may still have reached the host.</summary>
internal interface IAssemblyCommentPort
{
	public bool TryRunAdmitted(string operation, Action work, out CheatEngineFailure admissionFailure);
	public InstructionOperationStatus ObserveProfile(out InstructionProfileObservation profile);
	public InstructionOperationStatus ReadComment(InstructionProfileObservation profile, Address address,
		int maximumUtf8Bytes, out string comment);
	public InstructionOperationStatus WriteComment(InstructionProfileObservation profile, Address address,
		string comment, out bool callAttempted);
}
