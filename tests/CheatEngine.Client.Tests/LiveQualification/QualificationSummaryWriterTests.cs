using System.Runtime.Versioning;
using System.Text.Json;

namespace CheatEngine.Client.Tests.LiveQualification;

/// <summary>
///     The run summary (<c>cheatengine-client-qualification-summary/v1</c>): verdicts are derived from the receipts and
///     never invented, a capability passes only when all its scenarios passed, and the text is redacted like a receipt.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class QualificationSummaryWriterTests
{
	private const string RunDirectory = @"C:\runs\20260924T101530Z-a1b2";
	private const string RunId = "20260924T101530Z-a1b2";

	private static readonly QualificationReceipt[] Receipts =
	[
		Receipt("S1", "Q05", "harness-identity", ReceiptStatus.Passed),
		Receipt("S1", "Q05", "identification-line", ReceiptStatus.Passed),
		Receipt("S2", "Q05", "reenable-epochs", ReceiptStatus.Passed),
		Receipt("S2", "Q06", "failed-enable-reported", ReceiptStatus.Failed),
		Receipt("S2", "Q43", "cleanup-continues-past-fault", ReceiptStatus.Passed),
		Receipt("S2", "Q43", "failures-aggregated", ReceiptStatus.NotExecuted)
	];

	[Fact]
	public void AScenarioPassesOnlyWhenEveryCheckPassed()
	{
		QualificationSummary summary = Summary(Tuple("runtime")) with
		{
			Receipts = [.. Enumerable.Reverse(Receipts)]
		};
		Assert.Equal(
		[
			new QualificationVerdict("Q05", ReceiptStatus.Passed, string.Empty),
			new QualificationVerdict("Q06", ReceiptStatus.Failed, "S2/failed-enable-reported"),
			new QualificationVerdict("Q43", ReceiptStatus.NotExecuted, "S2/failures-aggregated")
		], QualificationSummaryWriter.Scenarios(summary));
	}

	[Fact]
	public void ACapabilityPassesOnlyWhenEveryScenarioPassed()
	{
		Dictionary<string, IReadOnlyList<string>> mapping = new(StringComparer.Ordinal)
		{
			["Client.Unmapped"] = [],
			["Client.Lifecycle"] = ["Q05", "Q06"],
			["Client.Identity"] = ["Q05"],
			["Client.Cleanup"] = ["Q05", "Q43"],
			["Client.Missing"] = ["Q05", "Q99"]
		};

		IReadOnlyList<QualificationVerdict> verdicts = QualificationSummaryWriter.Capabilities(mapping,
			QualificationSummaryWriter.Scenarios(Summary(Tuple("runtime"))));

		Assert.Equal(
		[
			new QualificationVerdict("Client.Cleanup", ReceiptStatus.NotExecuted, "Q43: S2/failures-aggregated"),
			new QualificationVerdict("Client.Identity", ReceiptStatus.Passed, string.Empty),
			new QualificationVerdict("Client.Lifecycle", ReceiptStatus.Failed, "Q06: S2/failed-enable-reported"),
			new QualificationVerdict("Client.Missing", ReceiptStatus.NotExecuted, "Q99: Q99 has no receipt"),
			new QualificationVerdict("Client.Unmapped", ReceiptStatus.NotExecuted, "no scenario is mapped")
		], verdicts);
	}

	[Fact]
	public void TheSummaryCarriesTheTupleVerdictsSessionsAndRegistryRestoration()
	{
		QualificationSummary summary = Summary(Tuple(RunDirectory + @"\ce\ce.runtimeconfig.json")) with
		{
			Sessions = [new SessionSummary("S1", SessionOutcome.TimedOut, "host TimedOut")]
		};
		string text = QualificationSummaryWriter.Serialize(summary, Redaction());

		using JsonDocument document = JsonDocument.Parse(text);
		JsonElement root = document.RootElement;
		Assert.Equal(QualificationSummaryWriter.Schema, root.GetProperty("schema").GetString());
		Assert.Equal("20260924T101530Z-a1b2", root.GetProperty("runId").GetString());
		JsonElement tuple = root.GetProperty("tuple");
		Assert.Equal(["CheatEngine.Client", "CheatEngine.Client.Core"],
			tuple.GetProperty("clientPackages").EnumerateArray().Select(static package => package.GetProperty("id").GetString()));
		Assert.Equal(new string('d', 64), tuple.GetProperty("qualifiedSourceDigest").GetString());
		Assert.Equal("b008c8d8", tuple.GetProperty("sdk").GetProperty("bridgeSha256").GetString());
		Assert.False(tuple.GetProperty("sdk").GetProperty("reviewCandidate").GetBoolean());
		Assert.Equal("ce-7.7.0.10621-x64-managed-hostfxr", tuple.GetProperty("profile").GetString());
		Assert.Equal("<run>\\ce\\ce.runtimeconfig.json", tuple.GetProperty("dotnetRuntime").GetString());
		Assert.Equal("TimedOut", root.GetProperty("sessions")[0].GetProperty("outcome").GetString());
		Assert.Equal(["Q05", "Q06", "Q43"], root.GetProperty("scenarios").EnumerateArray().Select(static verdict => verdict.GetProperty("id").GetString()));
		Assert.Equal("NotExecuted", root.GetProperty("capabilities")[0].GetProperty("status").GetString());
		Assert.Equal("Q05: S1 ended with TimedOut", root.GetProperty("capabilities")[0].GetProperty("reason").GetString());
		Assert.True(root.GetProperty("registryRestored").GetBoolean());
	}

	[Theory]
	[InlineData("Client.ValueScanning", "Q25")]
	[InlineData("Client.ValueScanning", "Q26")]
	[InlineData("Client.Allocations", "Q30.a")]
	[InlineData("Client.Assembly", "Q32")]
	[InlineData("Client.AutoAssemblerPatches", "Q35")]
	[InlineData("Client.AutoAssemblerPatches", "Q44")]
	public void EveryRequiredCheckMustBePresentInItsOwnSession(string capability, string scenario)
	{
		QualificationSummary summary = CompleteRun();
		Assert.Equal(ReceiptStatus.Passed, Capability(summary, capability).Status);
		QualificationReceipt[] required = [.. summary.Receipts.Where(receipt => receipt.Scenario == scenario)];
		Assert.NotEmpty(required);
		foreach (QualificationReceipt missing in required)
		{
			QualificationSummary partial = summary with
			{
				Receipts = [.. summary.Receipts.Where(receipt => receipt != missing)]
			};
			QualificationVerdict verdict = Capability(partial, capability);
			Assert.Equal(ReceiptStatus.NotExecuted, verdict.Status);
			Assert.Equal($"{scenario}: missing receipt for {missing.Session}/{missing.Check}", verdict.Reason);
		}
	}

	[Fact]
	public void AnInterruptedRunListsMissingSessionsAndKeepsObservedFailures()
	{
		QualificationSummary complete = CompleteRun();
		QualificationSummary partial = complete with
		{
			Sessions = [.. complete.Sessions.Where(static session => session.Session == "S1")],
			Receipts = [.. complete.Receipts.Where(static receipt => receipt.Session == "S1")]
		};
		Assert.Equal("Q26: missing session S3", Capability(partial, "Client.ValueScanning").Reason);
		Assert.Equal("Q30.a: missing session S3", Capability(partial, "Client.Allocations").Reason);
		Assert.Equal("Q32: missing session S3", Capability(partial, "Client.Assembly").Reason);
		Assert.Contains(QualificationSummaryWriter.Scenarios(partial),
			static verdict => verdict is { Id: "Q44", Status: ReceiptStatus.NotExecuted, Reason: "missing session S2" });
		QualificationSummary failed = partial with
		{
			Receipts = [.. partial.Receipts, Receipt("S1", "Q35", "benign-disabled", ReceiptStatus.Failed)]
		};
		Assert.Equal(new QualificationVerdict("Client.AutoAssemblerPatches", ReceiptStatus.Failed, "Q35: S1/benign-disabled"),
			Capability(failed, "Client.AutoAssemblerPatches"));
	}

	[Fact]
	public void AReceiptCannotBeReusedAcrossRunsLevelsOrChecks()
	{
		QualificationSummary complete = CompleteRun();
		QualificationReceipt first = complete.Receipts.First(static receipt => receipt.Scenario == "Q25");
		QualificationReceipt other = complete.Receipts.First(receipt => receipt.Scenario == "Q25" && receipt != first);
		QualificationReceipt[] invalidReceipts = [first with { RunId = "other" }, first with { Level = "C4" }, other];
		foreach (QualificationReceipt invalid in invalidReceipts)
		{
			QualificationSummary partial = complete with
			{
				Receipts = [.. complete.Receipts.Where(receipt => receipt != first), invalid]
			};
			Assert.Equal(ReceiptStatus.NotExecuted, Capability(partial, "Client.ValueScanning").Status);
		}
	}

	[Fact]
	public void ASessionReceiptDoesNotAuthorizeUnknownOrRepeatedScenarios()
	{
		QualificationSummary complete = CompleteRun();
		QualificationSummary summary = complete with
		{
			Sessions = [.. complete.Sessions, new SessionSummary("S4", SessionOutcome.Completed, string.Empty)],
			Receipts =
			[
				.. complete.Receipts,
				Receipt("S1", "S1", "session-completed", ReceiptStatus.Passed),
				Receipt("S1", "Q99", "unknown", ReceiptStatus.Passed),
				Receipt("S1", "Q25", "unexpected", ReceiptStatus.Passed)
			]
		};
		IReadOnlyList<QualificationVerdict> scenarios = QualificationSummaryWriter.Scenarios(summary);
		Assert.Contains(new QualificationVerdict("S1", ReceiptStatus.Passed, string.Empty), scenarios);
		Assert.Contains(new QualificationVerdict("Q99", ReceiptStatus.NotExecuted, "unknown scenario"), scenarios);
		Assert.Equal("Q32: duplicate session S4", Capability(summary, "Client.Assembly").Reason);
		Assert.Equal("Q25: unexpected receipt outside the scenario plan", Capability(summary, "Client.ValueScanning").Reason);
	}

	[Fact]
	public void QualificationSessionsCanAddTargetsButCannotMixReleaseAndReviewPackages()
	{
		QualificationTuple tuple = Tuple("runtime");
		Assert.True(tuple.MatchesRun(Tuple("runtime") with
		{
			ClientPackages = [.. tuple.ClientPackages.Reverse()],
			Targets = []
		}));
		Assert.False(tuple.MatchesRun(tuple with
		{
			SdkReviewCandidate = true
		}));
		Assert.False(tuple.MatchesRun(tuple with
		{
			ClientPackages = []
		}));
		Assert.False(tuple.MatchesRun(tuple with
		{
			QualifiedSourceDigest = "changed"
		}));
	}

	[Fact]
	public void LocalSdkRunsAreMarkedAsReviewCandidates()
	{
		QualificationTuple tuple = Tuple("Microsoft.NETCore.App 11.0.1") with
		{
			SdkReviewCandidate = true
		};
		using JsonDocument document = JsonDocument.Parse(QualificationSummaryWriter.Serialize(Summary(tuple), Redaction()));

		Assert.True(document.RootElement.GetProperty("tuple").GetProperty("sdk").GetProperty("reviewCandidate").GetBoolean());
	}

	[Fact]
	public void ASummaryThatStillDisclosesAPathIsRefused()
	{
		InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() =>
			QualificationSummaryWriter.Serialize(Summary(Tuple(@"D:\elsewhere\ce.runtimeconfig.json")), Redaction()));

		Assert.Contains("a local path", refused.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("elsewhere", refused.Message, StringComparison.Ordinal);
	}

	private static QualificationRedaction Redaction()
	{
		return new QualificationRedaction(RunDirectory, ["jdoe"]);
	}

	private static QualificationSummary Summary(QualificationTuple tuple)
	{
		return new QualificationSummary(RunId, tuple,
			[new SessionSummary("S1", SessionOutcome.Completed, string.Empty), new SessionSummary("S2", SessionOutcome.Completed, string.Empty)],
			Receipts, new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["Client.Identity"] = ["Q05"] }, true);
	}

	private static QualificationSummary CompleteRun()
	{
		static QualificationReceipt Observed(QualificationCheck check)
		{
			// The separate PID reuse check can remain unobserved while Q30.a passes.
			ReceiptStatus status = check.Scenario == "Q30.b" ? ReceiptStatus.NotExecuted : ReceiptStatus.Passed;
			string level = ScenarioCatalog.Scenarios.Single(scenario => scenario.Id == check.Scenario).Level;
			return new QualificationReceipt(RunId, check.Session, check.Scenario, check.Name, level, status, check.Expectation, "observed");
		}

		return new QualificationSummary(RunId, Tuple("runtime"),
			[.. SessionPlans.All.Select(static plan => new SessionSummary(plan.Session, SessionOutcome.Completed, string.Empty))],
			[.. ScenarioEvaluators.Checks.Select(Observed)], ScenarioCatalog.CapabilityScenarios, true);
	}

	private static QualificationVerdict Capability(QualificationSummary summary, string capability)
	{
		return Assert.Single(QualificationSummaryWriter.Capabilities(summary.CapabilityScenarios,
			QualificationSummaryWriter.Scenarios(summary)), verdict => verdict.Id == capability);
	}

	private static QualificationTuple Tuple(string runtime)
	{
		return new QualificationTuple(
			[new PackageIdentity("CheatEngine.Client.Core", "1.0.0", "cc"), new PackageIdentity("CheatEngine.Client", "1.0.0", "aa")],
			"0123456789abcdef", new string('d', 64), "2.0.0", "325c47b", "NLEdZ", "b008c8d8", "ce-7.7.0.10621-x64-managed-hostfxr", "7.7.0.10621",
			"9727076D", [new TargetIdentity("gtutorial-x86_64.exe", "2DABEFFD")], runtime, "10.0.26200.0", SdkReviewCandidate: false);
	}

	private static QualificationReceipt Receipt(string session, string scenario, string check, ReceiptStatus status)
	{
		return new QualificationReceipt(RunId, session, scenario, check, "C3", status, "expected", "observed");
	}
}
