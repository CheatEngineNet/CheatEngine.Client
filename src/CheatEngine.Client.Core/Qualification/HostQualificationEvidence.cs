using CheatEngine.Client.Runtime;
using CheatEngine.SDK.Engine.Runtime;

namespace CheatEngine.Client.Core.Qualification;

/// <summary>Release evidence from the signed SDK and the .NET 11 plugin on a local x64 target.</summary>
/// <remarks>
///     The reviewed summary and receipts live under tests/CheatEngine.Client.Tests/LiveQualification/Evidence.
///     This data file is excluded from the shipping source digest. A waiver never contributes a passing scenario.
/// </remarks>
internal static class HostQualificationEvidence
{
	/// <summary>Only the tested framework running on its matching runtime can claim this run.</summary>
#if NET11_0
	internal static HostQualificationRecord? Recorded => Environment.Version.Major == 11 ? Net11 : null;
#else
	internal static HostQualificationRecord? Recorded => null;
#endif

	/// <summary>Passed scenarios on the specific release, host profile and target architecture.</summary>
	internal static HostQualificationRecord Net11
	{
		get;
	} = new(
		"20261226T030911Z-bdae", "2.1.0", "3.1.0+897164b293c135a57e315a42d0c6aa6d07d98cb9",
		"ce-7.7.3.10978-x64-managed-hostfxr", new CheatEngineVersion(7, 7, 3, 10978),
		[
			new(ClientCapabilityId.ProcessSelection, ["Q30.a", "Q31", "Q32"], [], [CheatEngineArchitecture.X64]),
			new(ClientCapabilityId.TypedMemory, ["Q20", "Q21", "Q33"], [], [CheatEngineArchitecture.X64]),
			new(ClientCapabilityId.PatternScanning, ["Q27", "Q28", "Q29"], [], [CheatEngineArchitecture.X64]),
			new(ClientCapabilityId.ValueScanning, ["Q25", "Q26", "Q54"], [], [CheatEngineArchitecture.X64]),
			new(ClientCapabilityId.Inspection, ["Q16.b", "Q28"], [], [CheatEngineArchitecture.X64]),
			new(ClientCapabilityId.Tables, ["Q34"], [], [CheatEngineArchitecture.X64]),
			new(ClientCapabilityId.ProtectedLua, ["Q05", "Q16", "Q19"], [], [CheatEngineArchitecture.X64]),
			new(ClientCapabilityId.Allocations, ["Q30.a"], [], [CheatEngineArchitecture.X64]),
			new(ClientCapabilityId.Assembly, ["Q32"], [], [CheatEngineArchitecture.X64]),
			new(ClientCapabilityId.AutoAssemblerPatches, ["Q35", "Q44"], [], [CheatEngineArchitecture.X64]),
			new(ClientCapabilityId.AssemblyComments, ["Q49"], [], [CheatEngineArchitecture.X64]),
			new(ClientCapabilityId.HostDiagnostics, ["Q50"], [], [CheatEngineArchitecture.X64]),
			new(ClientCapabilityId.TableDetails, ["Q51"], [], [CheatEngineArchitecture.X64]),
			new(ClientCapabilityId.InspectionDetails, ["Q52"], [], [CheatEngineArchitecture.X64]),
			new(ClientCapabilityId.InstructionDetails, ["Q53"], [], [CheatEngineArchitecture.X64]),
			new(ClientCapabilityId.PluginEvents, ["Q55"], [], [CheatEngineArchitecture.X64]),
			new(ClientCapabilityId.StructureInspection, ["Q57"], [], [CheatEngineArchitecture.X64]),
			new(ClientCapabilityId.LocalDebugger, ["Q56"], [], [CheatEngineArchitecture.X64])
		]);
}
