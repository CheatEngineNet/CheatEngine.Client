using CheatEngine.Client.Core.Domains;
using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Core.Qualification;
using CheatEngine.Client.Runtime;
using CheatEngine.SDK.Engine.Runtime;

namespace CheatEngine.Client.Core.Tests.Qualification;

/// <summary>
///     The qualification gate of a capability is derived from the embedded host evidence only: Satisfied for the exact
///     tuple of a recorded run in which every required scenario passed without a waiver, and Unknown, naming the first
///     condition that does not hold, for anything else, including evidence that names another tuple than this build's.
/// </summary>
public sealed class HostQualificationGateTests
{
	private const string NoEvidence = "no evidence";
	private const string RunId = "20260930T101530Z-a1b2";
	private const string SdkIdentity = "2.0.0+325c47b573f8bd39a247f1d0101f110fa36c1696";

	private static readonly HostQualificationContext Exact = new(true, SdkIdentity, CheatEngineVersion.Ce77010621,
		PointerSize.Bit64, CheatEngineOperatingSystem.Windows, TargetBackend.LocalProcess, CheatEngineArchitecture.X64,
		"1.0.0");

	private static ClientCapabilityDescriptor TypedMemory =>
		ClientCapabilityCatalog.Entries.Single(static entry => entry.Id == ClientCapabilityId.TypedMemory);

	[Fact]
	public void RecordedScenariosApplyOnlyToTheQualifiedFrameworkAndTarget()
	{
		HostQualificationRecord run = HostQualificationEvidence.Net11;
		Assert.Equal("2.1.0", run.ClientVersion);
		Assert.Equal(new CheatEngineVersion(7, 7, 3, 10978), run.CheatEngineVersion);
		HostQualificationContext context = Exact with
		{
			ClientVersion = run.ClientVersion,
			CheatEngineVersion = run.CheatEngineVersion,
			SdkInformationalVersion = run.SdkInformationalVersion
		};

		Assert.DoesNotContain(run.Capabilities, entry => entry.Capability == ClientCapabilityId.UnsafeLuaExecution);
		ClientCapabilityDescriptor structures = ClientCapabilityCatalog.Entries.Single(
			static entry => entry.Id == ClientCapabilityId.StructureInspection);
		Assert.Equal(ClientCapabilityEvidenceState.Satisfied, HostQualificationGate.Evaluate(structures, run, context, NoEvidence).State);
		foreach (HostQualifiedCapability result in run.Capabilities)
		{
			ClientCapabilityDescriptor entry = ClientCapabilityCatalog.Entries.Single(row => row.Id == result.Capability);
			Assert.Equal(entry.RequiredScenarios.ToArray(), result.PassedScenarios.ToArray());
			Assert.Empty(result.WaivedScenarios);
			Assert.Equal(CheatEngineArchitecture.X64, Assert.Single(result.Architectures));
			Assert.Equal(ClientCapabilityEvidenceState.Satisfied, HostQualificationGate.Evaluate(entry, run, context, NoEvidence).State);
		}

#if NET11_0
		Assert.Same(Environment.Version.Major == 11 ? run : null, HostQualificationEvidence.Recorded);
#else
		Assert.Null(HostQualificationEvidence.Recorded);
#endif
	}

	[Fact]
	public void OnlyTheExactTupleOfARecordedRunIsSatisfied()
	{
		ClientCapabilityEvidenceGate gate = HostQualificationGate.Evaluate(TypedMemory, Evidence(), Exact, NoEvidence);

		Assert.Equal(ClientCapabilityEvidenceState.Satisfied, gate.State);
		Assert.Contains(RunId, gate.Reason, StringComparison.Ordinal);
		Assert.Contains(SdkIdentity, gate.Reason, StringComparison.Ordinal);
		Assert.Contains(ConsumedSdkIdentity.SupportedHostProfileId, gate.Reason, StringComparison.Ordinal);
	}

	[Fact]
	public void ANewerHostQualifiesOnlyWithEvidenceForItsOwnVersion()
	{
		CheatEngineVersion version = new(7, 7, 3, 10978);
		HostQualificationContext newerHost = Exact with
		{
			CheatEngineVersion = version
		};
		HostQualificationRecord newerEvidence = Evidence() with
		{
			CheatEngineVersion = version,
			HostProfile = "ce-7.7.3.10978-x64-managed-hostfxr"
		};

		ClientCapabilityEvidenceGate qualified = HostQualificationGate.Evaluate(TypedMemory, newerEvidence, newerHost, NoEvidence);
		ClientCapabilityEvidenceGate oldReceipt = HostQualificationGate.Evaluate(TypedMemory, Evidence(), newerHost, NoEvidence);

		Assert.Equal(ClientCapabilityEvidenceState.Satisfied, qualified.State);
		Assert.Contains(newerEvidence.HostProfile, qualified.Reason, StringComparison.Ordinal);
		Assert.Equal(ClientCapabilityEvidenceState.Unknown, oldReceipt.State);
	}

	[Fact]
	public void WithoutEvidenceTheGateIsUnknownWithTheGivenReason()
	{
		ClientCapabilityEvidenceGate gate = HostQualificationGate.Evaluate(TypedMemory, null, Exact, NoEvidence);

		Assert.Equal(ClientCapabilityEvidenceState.Unknown, gate.State);
		Assert.Equal($"{NoEvidence} Client.TypedMemory requires Q20, Q21, Q33.", gate.Reason);
	}

	[Fact]
	public void UnsafeLuaExecutionIsNeverQualified()
	{
		ClientCapabilityDescriptor unsafeLua =
			ClientCapabilityCatalog.Entries.Single(static entry => entry.Id == ClientCapabilityId.UnsafeLuaExecution);

		ClientCapabilityEvidenceGate gate = HostQualificationGate.Evaluate(unsafeLua, Evidence(), Exact, NoEvidence);

		Assert.Equal(ClientCapabilityEvidenceState.Unknown, gate.State);
		Assert.Contains("never host-qualified", gate.Reason, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("identity", "(" + SdkIdentity + ") is not exactly the CheatEngine.SDK package")]
	[InlineData("no-loaded-identity", "not the loaded CheatEngine.SDK.Engine (no informational version)")]
	[InlineData("version", "is not Cheat Engine 7.7.0.10621 64-bit on Windows")]
	[InlineData("unknown-version", "is not Cheat Engine 7.7.0.10621 64-bit on Windows")]
	[InlineData("bitness", "(observed 7.7.0.10621, an unknown width, Windows)")]
	[InlineData("32-bit", "(observed 7.7.0.10621, 32-bit, Windows)")]
	[InlineData("operating-system", "is not Cheat Engine 7.7.0.10621 64-bit on Windows")]
	[InlineData("backend", "reached through FileAsProcess")]
	[InlineData("client-version", "is not the Client 1.0.0")]
	[InlineData("no-client-version", "is not the Client 1.0.0")]
	[InlineData("architecture", "on a X86 target")]
	public void EveryOtherHostOrTargetIsUnknownWithItsReason(string mismatch, string reason)
	{
		HostQualificationContext context = mismatch switch
		{
			"identity" => Exact with
			{
				ExactReviewedIdentity = false
			},
			"no-loaded-identity" => Exact with
			{
				SdkInformationalVersion = null
			},
			"version" => Exact with
			{
				CheatEngineVersion = new CheatEngineVersion(7, 6, 0, 0)
			},
			"unknown-version" => Exact with
			{
				CheatEngineVersion = null
			},
			"bitness" => Exact with
			{
				CheatEngineBitness = PointerSize.Unknown
			},
			"32-bit" => Exact with
			{
				CheatEngineBitness = PointerSize.Bit32
			},
			"operating-system" => Exact with
			{
				OperatingSystem = CheatEngineOperatingSystem.Linux
			},
			"backend" => Exact with
			{
				Backend = TargetBackend.FileAsProcess
			},
			"client-version" => Exact with
			{
				ClientVersion = "1.0.1"
			},
			"no-client-version" => Exact with
			{
				ClientVersion = null
			},
			"architecture" => Exact with
			{
				TargetArchitecture = CheatEngineArchitecture.X86
			},
			_ => throw new ArgumentOutOfRangeException(nameof(mismatch), mismatch, null)
		};

		ClientCapabilityEvidenceGate gate = HostQualificationGate.Evaluate(TypedMemory, Evidence(), context, NoEvidence);

		Assert.Equal(ClientCapabilityEvidenceState.Unknown, gate.State);
		Assert.Contains(reason, gate.Reason, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("sdk", "used CheatEngine.SDK 2.0.1+325c47b573f8bd39a247f1d0101f110fa36c1696, not the loaded " +
					   "CheatEngine.SDK.Engine (" + SdkIdentity + ")")]
	[InlineData("sdk-commit", "used CheatEngine.SDK 2.0.0+0000000000000000000000000000000000000000")]
	[InlineData("cheat-engine", "recorded Cheat Engine 7.6.0.0; qualification requires Cheat Engine 7.7 or later")]
	[InlineData("host-profile", "recorded the host profile ce-7.7.0.10621-x86-managed-hostfxr; expected " +
								"ce-7.7.0.10621-x64-managed-hostfxr for that version")]
	public void EvidenceOfAnotherTupleIsUnknownWithItsReason(string mismatch, string reason)
	{
		HostQualificationRecord evidence = mismatch switch
		{
			"sdk" => Evidence() with
			{
				SdkInformationalVersion = "2.0.1+325c47b573f8bd39a247f1d0101f110fa36c1696"
			},
			"sdk-commit" => Evidence() with
			{
				SdkInformationalVersion = "2.0.0+0000000000000000000000000000000000000000"
			},
			"cheat-engine" => Evidence() with
			{
				CheatEngineVersion = new CheatEngineVersion(7, 6, 0, 0)
			},
			"host-profile" => Evidence() with
			{
				HostProfile = "ce-7.7.0.10621-x86-managed-hostfxr"
			},
			_ => throw new ArgumentOutOfRangeException(nameof(mismatch), mismatch, null)
		};

		ClientCapabilityEvidenceGate gate = HostQualificationGate.Evaluate(TypedMemory, evidence, Exact, NoEvidence);

		Assert.Equal(ClientCapabilityEvidenceState.Unknown, gate.State);
		Assert.Contains(reason, gate.Reason, StringComparison.Ordinal);
	}

	[Fact]
	public void ACapabilityTheRunDidNotRecordIsUnknown()
	{
		ClientCapabilityDescriptor tables = ClientCapabilityCatalog.Entries.Single(static entry => entry.Id == ClientCapabilityId.Tables);

		ClientCapabilityEvidenceGate gate = HostQualificationGate.Evaluate(tables, Evidence(), Exact, NoEvidence);

		Assert.Equal(ClientCapabilityEvidenceState.Unknown, gate.State);
		Assert.Contains($"recorded no qualification of {ClientCapabilityId.Tables.Value}", gate.Reason, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("Client.ValueScanning", "Q25, Q26, Q54")]
	[InlineData("Client.Allocations", "Q30.a")]
	[InlineData("Client.Assembly", "Q32")]
	[InlineData("Client.AutoAssemblerPatches", "Q35, Q44")]
	[InlineData("Client.AssemblyComments", "Q49")]
	[InlineData("Client.HostDiagnostics", "Q50")]
	[InlineData("Client.TableDetails", "Q51")]
	[InlineData("Client.InspectionDetails", "Q52")]
	[InlineData("Client.InstructionDetails", "Q53")]
	[InlineData("Client.PluginEvents", "Q55")]
	[InlineData("Client.LocalDebugger", "Q56")]
	[InlineData("Client.StructureInspection", "Q57")]
	public void MissingEvidenceNamesTheRequiredChecksAndAmbiguousRecordsCannotQualify(string capability, string expected)
	{
		ClientCapabilityDescriptor entry = ClientCapabilityCatalog.Entries.Single(row => row.Id.Value == capability);
		ClientCapabilityEvidenceGate empty = HostQualificationGate.Evaluate(entry, null, Exact, NoEvidence);
		Assert.Equal(ClientCapabilityEvidenceState.Unknown, empty.State);
		Assert.Equal($"{NoEvidence} {capability} requires {expected}.", empty.Reason);

		HostQualifiedCapability complete = new(entry.Id, entry.RequiredScenarios, [], [CheatEngineArchitecture.X64]);
		HostQualificationRecord valid = Evidence() with
		{
			Capabilities = [complete]
		};
		Assert.Equal(ClientCapabilityEvidenceState.Satisfied, HostQualificationGate.Evaluate(entry, valid, Exact, NoEvidence).State);
		HostQualifiedCapability incomplete = complete with
		{
			PassedScenarios = []
		};
		foreach (HostQualificationRecord invalid in (HostQualificationRecord[])
				 [valid with { Capabilities = [complete, incomplete] }, valid with { Capabilities = [incomplete] },
				  valid with { Capabilities = [complete with { WaivedScenarios = entry.RequiredScenarios }] },
				  valid with { Capabilities = [complete with { PassedScenarios = default }] }])
		{
			Assert.Equal(ClientCapabilityEvidenceState.Unknown, HostQualificationGate.Evaluate(entry, invalid, Exact, NoEvidence).State);
		}
	}

	[Fact]
	public void AMissingOrWaivedScenarioNeverQualifies()
	{
		ClientCapabilityEvidenceGate missing = HostQualificationGate.Evaluate(TypedMemory, Evidence(passed: ["Q20", "Q21"]),
			Exact, NoEvidence);
		ClientCapabilityEvidenceGate waived = HostQualificationGate.Evaluate(TypedMemory,
			Evidence(passed: ["Q20", "Q21", "Q33"], waived: ["Q33"]), Exact, NoEvidence);

		Assert.Equal(ClientCapabilityEvidenceState.Unknown, missing.State);
		Assert.Contains("Scenario Q33 of Client.TypedMemory did not pass", missing.Reason, StringComparison.Ordinal);
		Assert.Equal(ClientCapabilityEvidenceState.Unknown, waived.State);
		Assert.Contains("is waived", waived.Reason, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("1.0.0+0123456789abcdef", "1.0.0")]
	[InlineData("1.0.0-rc.1", "1.0.0-rc.1")]
	[InlineData("", null)]
	[InlineData(null, null)]
	public void TheClientVersionDropsItsBuildMetadata(string? informational, string? expected)
	{
		Assert.Equal(expected, HostQualificationGate.WithoutMetadata(informational));
	}

	private static HostQualificationRecord Evidence(string[]? passed = null, string[]? waived = null)
	{
		return new HostQualificationRecord(RunId, "1.0.0", SdkIdentity, ConsumedSdkIdentity.SupportedHostProfileId,
			CheatEngineVersion.Ce77010621,
		[
			new HostQualifiedCapability(ClientCapabilityId.TypedMemory, [.. passed ?? ["Q20", "Q21", "Q33"]], [.. waived ?? []],
				[CheatEngineArchitecture.X64])
		]);
	}
}
