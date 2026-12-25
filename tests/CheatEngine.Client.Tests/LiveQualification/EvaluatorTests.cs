using System.Globalization;
using System.Runtime.Versioning;
using System.Text;

namespace CheatEngine.Client.Tests.LiveQualification;

/// <summary>
///     The evaluators on canned evidence: each check passes on the observation it requires and fails on its opposite,
///     a missing step is NotExecuted, an operator step the driver did not see done keeps its check NotExecuted, and
///     nothing that depends on a fact the spike records is guessed.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class EvaluatorTests
{
	[Theory]
	[InlineData("Q49", "comment-round-trip", "assembly-comments", "{\"ok\":true,\"roundTrip\":true,\"restored\":true}", true)]
	[InlineData("Q49", "comment-round-trip", "assembly-comments", "{\"ok\":true,\"roundTrip\":true,\"restored\":false}", false)]
	[InlineData("Q50", "idle-debugger", "host-status", "{\"debuggerIdle\":true,\"noBreakpoints\":true}", true)]
	[InlineData("Q50", "idle-debugger", "host-status", "{\"noBreakpoints\":true}", false)]
	[InlineData("Q50", "host-observations", "host-status", "{\"speedRead\":true,\"dbvmRead\":true}", true)]
	[InlineData("Q50", "host-observations", "host-status", "{\"speedRead\":true}", false)]
	[InlineData("Q55", "hotkey", "plugin-events", "{\"hotkey\":true}", true)]
	[InlineData("Q55", "hotkey", "plugin-events", "{\"registeredKey\":true}", false)]
	[InlineData("Q56", "breakpoints", "local-debugger", "{\"breakpoints\":true}", true)]
	[InlineData("Q56", "breakpoints", "local-debugger", "{\"started\":true}", false)]
	[InlineData("Q56", "removed", "local-debugger", "{\"removed\":true}", true)]
	[InlineData("Q56", "removed", "local-debugger", "{\"breakpoints\":true,\"removed\":false}", false)]
	[InlineData("Q56", "removal-request", "observe-breakpoint", "true", true)]
	[InlineData("Q56", "removal-request", "observe-breakpoint", "false", false)]
	[InlineData("Q56", "after-detach", "check-removed", "false", false)]
	[InlineData("Q56", "after-detach", "check-removed", "true", true)]
	[InlineData("Q57", "catalog", "structure-inspection", "{\"catalog\":true}", true)]
	[InlineData("Q57", "last-field", "structure-inspection", "{\"firstField\":true}", false)]
	[InlineData("Q57", "cleanup", "structure-cleanup", "true", true)]
	[InlineData("Q57", "cleanup", "structure-cleanup", "false", false)]
	public void HostFeaturesRequireExplicitEvidence(string scenario, string name, string step, string observation, bool passed)
	{
		QualificationCheck check = Check(scenario, "S1", name);
		Assert.Equal(passed ? ReceiptStatus.Passed : ReceiptStatus.Failed, check.Evaluate(Evidence((step, observation))).Status);
		Assert.Equal(ReceiptStatus.NotExecuted, check.Evaluate(Evidence()).Status);
	}

	[Theory]
	[InlineData("0", true)]
	[InlineData("4294967295", true)]
	[InlineData("-1", false)]
	[InlineData("4294967296", false)]
	[InlineData("null", false)]
	public void ActiveHarnessAcceptsOnlyUnsignedPluginIds(string id, bool expected)
	{
		QualificationCheck check = Check("Q05", "S1", "harness-identity");
		string status = $$$"""{"plugin":{"active":true,"pluginId":{{{id}}},"epoch":1}}""";

		Assert.Equal(expected ? ReceiptStatus.Passed : ReceiptStatus.Failed, check.Evaluate(Evidence(("status", status))).Status);
	}

	[Theory]
	[InlineData("bytes-with-nul", true)]
	[InlineData("utf8-multibyte", false)]
	[InlineData("utf16-text", false)]
	[InlineData("utf16-with-nul", false)]
	public void OnlyByteRoundTripsCanOmitTextEquality(string kind, bool expected)
	{
		QualificationCheck check = Check("Q20", "S1", kind);
		const string MissingText = """{"ok":true,"bytesEqual":true,"originalRestored":true}""";

		Assert.Equal(expected ? ReceiptStatus.Passed : ReceiptStatus.Failed,
			check.Evaluate(Evidence(("roundtrip-" + kind, MissingText))).Status);
	}

	[Theory]
	[InlineData("utf8-multibyte", "HostString", true, true)]
	[InlineData("utf16-text", "HostString", true, true)]
	[InlineData("utf16-text", "Utf16Bytes", true, false)]
	[InlineData("utf16-with-nul", "Utf16Bytes", true, true)]
	[InlineData("utf16-with-nul", "HostString", true, false)]
	[InlineData("utf16-with-nul", "Utf16Bytes", false, false)]
	public void TextRoundTripsRequireTheDeclaredSourceAndExactText(string kind, string source, bool textEqual,
		bool expected)
	{
		QualificationCheck check = Check("Q20", "S1", kind);
		string result = """{"ok":true,"bytesEqual":true,"originalRestored":true,"textRead":true""" +
						$$""","textSource":"{{source}}","textEqual":{{(textEqual ? "true" : "false")}}}""";

		Assert.Equal(expected ? ReceiptStatus.Passed : ReceiptStatus.Failed,
			check.Evaluate(Evidence(("roundtrip-" + kind, result))).Status);
	}

	[Fact]
	public void AnIndeterminateGlobalZeroPassesAndAFactualZeroDoesNot()
	{
		QualificationCheck check = Check("Q27", "S1", "absent-pattern-indeterminate");

		Assert.Equal(ReceiptStatus.Passed, check.Evaluate(Evidence(("aob-absent",
			"""{"ok":false,"route":{"hostOutcome":"NoResult"},"failure":{"kind":"IndeterminateHostResult"},"checks":{"globalZeroIsIndeterminate":true}}"""))).Status);
		Assert.Equal(ReceiptStatus.Failed, check.Evaluate(Evidence(("aob-absent",
			"""{"ok":true,"route":{"hostOutcome":"NoMatches"},"checks":{"globalZeroIsIndeterminate":false}}"""))).Status);
	}

	[Fact]
	public void AModuleScanMustBeBoundedVerifiedAndExact()
	{
		QualificationCheck check = Check("Q28", "S1", "module-scan-exact");
		const string Exact = """{"route":{"scope":"HostBoundedRange","reason":"ScopedRequestOnQualifiedTarget","targetIdentityVerified":true},"moduleCheck":{"containsBase":true,"filterExact":true,"globalComplete":true}}""";

		Assert.Equal(ReceiptStatus.Passed, check.Evaluate(Evidence(("aob-module", Exact))).Status);
		Assert.Equal(ReceiptStatus.Failed, check.Evaluate(Evidence(("aob-module",
			Exact.Replace("\"filterExact\":true", "\"filterExact\":false", StringComparison.Ordinal)))).Status);
		Assert.Equal(ReceiptStatus.Failed, check.Evaluate(Evidence(("aob-module",
			Exact.Replace("HostBoundedRange", "GlobalHostScanWithManagedFilter", StringComparison.Ordinal)))).Status);
	}

	[Theory]
	[InlineData(true, true, false, 12, true, "rule: ordinary rounding")]
	[InlineData(false, false, false, 12, true, "rule: the documented range")]
	[InlineData(true, false, false, 12, false, "float and double disagree")]
	[InlineData(true, true, true, 12, false, "unmet: DoubleFloat with 2 decimals")]
	[InlineData(true, true, false, 11, false, "11 cases")]
	public void TheDecimalToleranceMeetsEveryExpectationAndNamesTheRoundingRule(bool singleFound, bool doubleFound,
		bool lastFound, int count, bool passes, string observation)
	{
		QualificationCheck check = Check("Q25", "S1", "decimal-tolerance");
		StringBuilder cases = new("""{"ok":true,"cases":[""");
		for (int index = 0; index < count; index++)
		{
			// Per type: 5 decimals, the discriminating 3 decimals, 2, 0, then 3.2 and 3.15, which must not match.
			string type = index < 6 ? "SingleFloat" : "DoubleFloat";
			string decimals = (index % 6) switch
			{
				0 => "5",
				1 => "3",
				2 => "2",
				3 => "0",
				4 => "1",
				_ => "2"
			};
			string item = index % 6 == 1
				? "{\"type\":\"" + type + "\",\"decimals\":3,\"discriminating\":true,\"expectedFound\":null,\"scanned\":true," +
				  "\"found\":" + ((index < 6 ? singleFound : doubleFound) ? "true" : "false") + "}"
				: "{\"type\":\"" + type + "\",\"decimals\":" + decimals + ",\"discriminating\":false,\"expectedFound\":" +
				  (index % 6 < 4 ? "true" : "false") + ",\"scanned\":true,\"found\":" +
				  ((index == 11 ? lastFound : index % 6 < 4) ? "true" : "false") + "}";
			cases.Append(index == 0 ? string.Empty : ",").Append(item);
		}

		CheckResult result = check.Evaluate(Evidence(("value-scan-decimals", cases.Append("]}").ToString())));

		Assert.Equal(passes ? ReceiptStatus.Passed : ReceiptStatus.Failed, result.Status);
		Assert.Contains(observation, result.Observation, StringComparison.Ordinal);
	}

	[Fact]
	public void TheAutoAssemblerPolicyRefusalNeedsNoClientAndAMissingPolicyGate()
	{
		QualificationCheck check = Check("Q44", "S2", "auto-assembler-policy-refused");
		const string Refused = """{"ok":true,"processUnchanged":true,"families":[{"capability":"Client.AutoAssemblerPatches","state":"Unavailable","gates":{"policy":"Missing"},"policyRefusal":{"serviceRegistered":false}}]}""";

		Assert.Equal(ReceiptStatus.Passed, check.Evaluate(Evidence(("capabilities-policy", Refused))).Status);
		Assert.Equal(ReceiptStatus.Failed, check.Evaluate(Evidence(("capabilities-policy",
			Refused.Replace("\"serviceRegistered\":false", "\"serviceRegistered\":true", StringComparison.Ordinal)))).Status);
		Assert.Equal(ReceiptStatus.Failed, check.Evaluate(Evidence(("capabilities-policy",
			Refused.Replace("\"Missing\"", "\"Satisfied\"", StringComparison.Ordinal)))).Status);
	}

	[Fact]
	public void ARefusedReleaseAfterATargetChangeEndsTheLease()
	{
		QualificationCheck check = Check("Q30.a", "S3", "refused-after-target-change");

		Assert.Equal(ReceiptStatus.Passed, check.Evaluate(Evidence(("allocation-state-on-b",
			"""{"lease":{"released":true,"requiresManualRecovery":true},"lastRelease":{"kind":"RefusedTargetChanged"}}"""))).Status);
		Assert.Equal(ReceiptStatus.Failed, check.Evaluate(Evidence(("allocation-state-on-b",
			"""{"lease":{"released":true,"requiresManualRecovery":false},"lastRelease":{"kind":"Released"}}"""))).Status);
	}

	[Theory]
	[InlineData(4243, 2, true)]
	[InlineData(4242, 2, false)]
	[InlineData(4243, 1, false)]
	[InlineData(4243, 3, false)]
	public void ATargetSwitchReportsTheSelectedProcessWithALaterEpoch(int processOnB, int epochOnB, bool passes)
	{
		QualificationCheck check = Check("Q32", "S3", "target-change-observed");
		static string Runtime(int processId, int epoch)
		{
			return "{\"ok\":true,\"process\":{\"processId\":" + processId.ToString(CultureInfo.InvariantCulture) +
				   ",\"selectionEpoch\":" + epoch.ToString(CultureInfo.InvariantCulture) + "}}";
		}

		CheckResult result = check.Evaluate(Evidence(("opened-process-a", "4242"), ("runtime-on-a", Runtime(4242, 1)),
			("opened-process-b", "4243"), ("runtime-on-b", Runtime(processOnB, epochOnB)),
			("opened-process-a-again", "4242"), ("runtime-back-on-a", Runtime(4242, 3))));

		Assert.Equal(passes ? ReceiptStatus.Passed : ReceiptStatus.Failed, result.Status);
		Assert.Contains("opened-process-b=4243: runtime-on-b process " + processOnB.ToString(CultureInfo.InvariantCulture),
			result.Observation, StringComparison.Ordinal);
		Assert.Equal(ReceiptStatus.NotExecuted, check.Evaluate(Evidence(("opened-process-a", "4242"),
			("runtime-on-a", Runtime(4242, 1)))).Status);
	}

	[Fact]
	public void ALeaseEndedByATargetChangeIsNeverReleasedOnTheOtherProcess()
	{
		const string Ended = """{"ok":true,"session":{"state":"Closed","released":true},"lastRelease":{"kind":"RefusedTargetChanged","requiresManualRecovery":true}}""";
		const string ReleasedOnB = """{"ok":true,"release":{"kind":"RefusedTargetChanged","hostEffect":"NotStarted"},"lastRelease":{"kind":"RefusedTargetChanged","requiresManualRecovery":true}}""";
		const string FreedOnB = """{"ok":true,"release":{"kind":"Released","hostEffect":"NotStarted"},"lastRelease":{"kind":"RefusedTargetChanged","requiresManualRecovery":true}}""";
		const string AllocationReleasedOnB = """{"ok":true,"releasedBefore":true,"release":{"kind":"RefusedTargetChanged","hostEffect":"NotStarted"},"requiresManualRecovery":true}""";
		const string AllocationFreedOnB = """{"ok":true,"releasedBefore":false,"release":{"kind":"Released","hostEffect":"Completed"},"requiresManualRecovery":false}""";

		Assert.Equal(ReceiptStatus.Passed, Check("Q26", "S3", "refused-after-target-change")
			.Evaluate(Evidence(("value-scan-state-on-b", Ended))).Status);
		Assert.Equal(ReceiptStatus.Failed, Check("Q26", "S3", "refused-after-target-change")
			.Evaluate(Evidence(("value-scan-state-on-b", Ended.Replace("RefusedTargetChanged", "Released", StringComparison.Ordinal)))).Status);
		Assert.Equal(ReceiptStatus.Passed, Check("Q26", "S3", "nothing-released-on-b")
			.Evaluate(Evidence(("value-scan-release-on-b", ReleasedOnB))).Status);
		Assert.Equal(ReceiptStatus.Failed, Check("Q26", "S3", "nothing-released-on-b")
			.Evaluate(Evidence(("value-scan-release-on-b", FreedOnB))).Status);
		Assert.Equal(ReceiptStatus.Passed, Check("Q35", "S3", "nothing-disabled-on-b")
			.Evaluate(Evidence(("aa-release-on-b", ReleasedOnB))).Status);
		Assert.Equal(ReceiptStatus.Failed, Check("Q35", "S3", "nothing-disabled-on-b")
			.Evaluate(Evidence(("aa-release-on-b", ReleasedOnB.Replace("NotStarted", "Completed", StringComparison.Ordinal)))).Status);
		Assert.Equal(ReceiptStatus.Passed, Check("Q30.a", "S3", "nothing-freed-on-b")
			.Evaluate(Evidence(("allocation-release-on-b", AllocationReleasedOnB))).Status);
		Assert.Equal(ReceiptStatus.Failed, Check("Q30.a", "S3", "nothing-freed-on-b")
			.Evaluate(Evidence(("allocation-release-on-b", AllocationFreedOnB))).Status);
		Assert.Equal(ReceiptStatus.Passed, Check("Q26", "S3", "file-as-process-refused").Evaluate(Evidence(("value-scan-unidentified",
			"""{"ok":true,"created":false,"failure":{"kind":"TargetIdentityUnavailable","hostEffect":"NotStarted"}}"""))).Status);
	}

	[Fact]
	public void AMarshallingRefusalIsARaisedError()
	{
		QualificationCheck check = Check("Q21", "S1", "integer-float-2p53-refused");

		Assert.Equal(ReceiptStatus.Passed, check.Evaluate(Evidence(("integer-float-2p53", "number has no integer representation"),
			errors: ["integer-float-2p53"])).Status);
		Assert.Equal(ReceiptStatus.Failed, check.Evaluate(Evidence(("integer-float-2p53", """{"value":"9007199254740992"}"""))).Status);
	}

	[Fact]
	public void MissingStepsAreNotExecutedAndErrorsFail()
	{
		QualificationCheck check = Check("Q33", "S1", "partial-effect");

		CheckResult missing = check.Evaluate(Evidence());
		CheckResult error = check.Evaluate(Evidence(("batch-partial", "attempt to call a nil value"), errors: ["batch-partial"]));
		CheckResult notJson = check.Evaluate(Evidence(("batch-partial", "not json")));

		Assert.Equal(ReceiptStatus.NotExecuted, missing.Status);
		Assert.Contains("not reached", missing.Observation, StringComparison.Ordinal);
		Assert.Equal(ReceiptStatus.Failed, error.Status);
		Assert.Equal(ReceiptStatus.Failed, notJson.Status);
	}

	[Fact]
	public void AToggleMustRecordTheObservedTransitionAndErrorsFail()
	{
		QualificationCheck check = Check("Q16", "S2", "kept-function-dies");

		CheckResult skipped = check.Evaluate(Evidence(("toggle-disable", "skipped by the operator: Operator: untick it"),
			("kept-function-after-disable", """{"ok":true}"""), notExecuted: ["toggle-disable"]));
		CheckResult failedToggle = check.Evaluate(Evidence(("toggle-disable", "attempt to call a nil value"),
			("kept-function-after-disable", """{"ok":true}"""), errors: ["toggle-disable"]));
		CheckResult wrongError = check.Evaluate(Evidence([("toggle-disable", "disabled"), ("keep-function", "kept"),
			("kept-function-after-disable", "attempt to call a nil value")], ["kept-function-after-disable"], [], [], null));
		CheckResult ran = check.Evaluate(Evidence([("toggle-disable", "disabled"), ("keep-function", "kept"),
			("kept-function-after-disable", "Lua function registration has expired")],
			["kept-function-after-disable"], [], [], null));

		Assert.Equal(ReceiptStatus.NotExecuted, skipped.Status);
		Assert.Contains("toggle-disable: skipped by the operator", skipped.Observation,
			StringComparison.Ordinal);
		Assert.Equal(ReceiptStatus.Failed, failedToggle.Status);
		Assert.Contains("toggle-disable: error", failedToggle.Observation, StringComparison.Ordinal);
		Assert.Equal(ReceiptStatus.Failed, wrongError.Status);
		Assert.Equal(ReceiptStatus.Passed, ran.Status);
	}

	[Fact]
	public void AFailedEnableIsReadOnlyAfterEveryToggleOfItsProtocol()
	{
		QualificationCheck check = Check("Q06", "S2", "failed-enable-reported");
		const string Reported = """{"plugin":{"active":true,"enableAttempts":4,"activations":3},"ledger":["#3 configure fault=Configure reason=Selected","#3 configure.threw InvalidOperationException","#4 configure fault=ModuleOnDisabling reason=Selected","#4 activated"]}""";
		(string Step, string Value)[] steps =
		[
			("toggle-disable-for-fault", "disabled"), ("toggle-enable-faulted", "enable-failed"),
			("toggle-enable-after-fault", "enabled"), ("status-after-fault", Reported)
		];

		Assert.Equal(ReceiptStatus.Passed, check.Evaluate(Evidence(steps)).Status);
		Assert.Equal(ReceiptStatus.NotExecuted, check.Evaluate(Evidence([.. steps.Skip(1)])).Status);
		Assert.Equal(ReceiptStatus.Failed, check.Evaluate(Evidence([steps[0], ("toggle-enable-faulted", "enabled"), .. steps[2..]])).Status);
		Assert.Equal(ReceiptStatus.NotExecuted,
			check.Evaluate(Evidence(steps, [], ["toggle-enable-after-fault"], [], null)).Status);
		AssertRejected(Reported.Replace("#3 configure.threw", "#1 configure.threw", StringComparison.Ordinal));
		AssertRejected(Reported.Replace("configure.threw", "configure.threw.unrelated", StringComparison.Ordinal));
		AssertRejected(Reported.Replace("#4 activated", "#3 activated", StringComparison.Ordinal));
		AssertRejected(Reported.Replace("#4 activated", "#3 activated\",\"#4 activated", StringComparison.Ordinal));
		AssertRejected(Reported.Replace("\"activations\":3", "\"activations\":4", StringComparison.Ordinal));
		AssertRejected("""{"plugin":{"active":true,"enableAttempts":4,"activations":3},"ledger":"configure.threw"}""");

		void AssertRejected(string status)
		{
			Assert.Equal(ReceiptStatus.Failed, check.Evaluate(Evidence([.. steps[..3], ("status-after-fault", status)])).Status);
		}
	}

	[Fact]
	public void FileSelectionRequiresBothIndependentObservationsAndAnExactHeaderFallback()
	{
		QualificationCheck backend = Check("Q32", "S3", "file-as-process-backend");
		const string File = """{"failure":{"kind":"TargetIdentityUnavailable","hostEffect":"Completed"},"runtime":{"backend":"FileAsProcess"}}""";
		Assert.Equal(ReceiptStatus.Passed, backend.Evaluate(Evidence(("runtime-file-as-process", File))).Status);
		Assert.Equal(ReceiptStatus.Failed, backend.Evaluate(Evidence(("runtime-file-as-process",
			File.Replace("Completed", "NotStarted", StringComparison.Ordinal)))).Status);
		Assert.Equal(ReceiptStatus.Failed, backend.Evaluate(Evidence(("runtime-file-as-process",
			File.Replace("FileAsProcess", "Unknown", StringComparison.Ordinal)))).Status);

		QualificationCheck fallback = Check("Q28", "S3", "file-as-process-fallback");
		const string Result = """
			{"request":{"fileHeader":true},"checks":{"onlyFileHeader":true},"route":{"scope":"GlobalHostScanWithManagedFilter","reason":"TargetIdentityNotQualified","targetIdentityVerified":false}}
			""";
		Assert.Equal(ReceiptStatus.Passed, fallback.Evaluate(Evidence(("aob-range-unidentified", Result))).Status);
		Assert.Equal(ReceiptStatus.Failed, fallback.Evaluate(Evidence(("aob-range-unidentified",
			Result.Replace("onlyFileHeader", "missing", StringComparison.Ordinal)))).Status);
	}

	[Fact]
	public void TheReuseOfAProcessIdIsNeverPassed()
	{
		Assert.Equal(ReceiptStatus.NotExecuted, Check("Q30.b", "S3", "process-id-reuse").Evaluate(Evidence()).Status);
	}

	[Fact]
	public void CleanupOrderIsReadFromTheLastDisabledEnableAndNeverGuessed()
	{
		QualificationCheck order = Check("Q43", "S2", "cleanup-continues-past-fault");
		QualificationCheck aggregated = Check("Q43", "S2", "failures-aggregated");
		string[] faulted = Disabled(1, "ModuleOnDisabling", "fault.disabling.threw InvalidOperationException", true);
		string[] clean = Disabled(2, "None", "fault.disabling", false);

		Assert.Equal(ReceiptStatus.Passed, order.Evaluate(Evidence(lifecycle: faulted)).Status);
		Assert.Equal(ReceiptStatus.Passed, aggregated.Evaluate(Evidence(lifecycle: faulted)).Status);
		Assert.Equal(ReceiptStatus.Failed, order.Evaluate(Evidence(lifecycle: [.. faulted.Where(static line => !line.Contains("first.", StringComparison.Ordinal))])).Status);

		// An earlier faulty disable never stands in for the last one, and only a whole stage counts.
		Assert.Equal(ReceiptStatus.Failed, order.Evaluate(Evidence(lifecycle: [.. faulted, .. clean])).Status);
		Assert.Equal(ReceiptStatus.Failed, aggregated.Evaluate(Evidence(lifecycle: [.. faulted, .. clean])).Status);
		Assert.Equal(ReceiptStatus.Failed, order.Evaluate(Evidence(lifecycle: [.. faulted.Select(static line =>
			line.Replace("resource.disposed", "resource.disposed.unused", StringComparison.Ordinal))])).Status);

		// An enable that was never disabled (the one that must fail, or the last one when closeCE disables nothing).
		string[] enabledOnly = ["ledger\t#3 configure fault=Configure reason=Selected", "ledger\t#3 configure.threw InvalidOperationException"];
		Assert.Equal(ReceiptStatus.Passed, order.Evaluate(Evidence(lifecycle: [.. faulted, .. enabledOnly])).Status);
		Assert.Equal(ReceiptStatus.NotExecuted, order.Evaluate(Evidence(lifecycle: ["ledger\t#1 configure fault=None reason=Absent", "ledger\t#1 first.enabled"])).Status);
		Assert.Equal(ReceiptStatus.NotExecuted, aggregated.Evaluate(Evidence()).Status);
	}

	[Fact]
	public void OnlyTheSdkIdentificationLineNamingTheHarnessIdentifiesIt()
	{
		QualificationCheck check = Check("Q05", "S1", "identification-line");
		const string Line = ScenarioEvaluators.IdentificationPrefix + "sdk.version=2.0.0+325c47b573f8bd39a247f1d0101f110fa36c1696; " +
							"sdk.commit=325c47b573f8bd39a247f1d0101f110fa36c1696; sdk.consistent=true; plugin.id=3; " +
							"plugin.assembly=CheatEngine.Client.LivePlugin.Qualification 1.0.0.0; host.argument=0";

		CheckResult identified = check.Evaluate(DebugOutput("[CheatEngine.SDK.Hosting] Information: other\r\n" + Line + "\r\n"));
		CheckResult mentioned = check.Evaluate(DebugOutput(
			"[CheatEngine.SDK.Hosting] Error: CheatEngine.Client.LivePlugin.Qualification failed to load\n"));
		CheckResult otherPlugin = check.Evaluate(DebugOutput(Line.Replace("plugin.assembly=CheatEngine.Client.LivePlugin.Qualification",
			"plugin.assembly=CheatEngine.Client.LivePlugin.QualificationX", StringComparison.Ordinal)));

		Assert.Equal(ReceiptStatus.Passed, identified.Status);
		Assert.Contains("plugin.assembly=CheatEngine.Client.LivePlugin.Qualification 1.0.0.0", identified.Observation, StringComparison.Ordinal);
		Assert.Equal(ReceiptStatus.Failed, mentioned.Status);
		Assert.Equal(ReceiptStatus.Failed, otherPlugin.Status);
		Assert.Equal(ReceiptStatus.NotExecuted, check.Evaluate(DebugOutput(string.Empty)).Status);
	}

	[Fact]
	public void TheLoadedClientVersionNeedsBothClientAssemblies()
	{
		QualificationCheck check = Check("Q40", "S1", "loaded-client-version");
		Dictionary<string, string> facts = new(StringComparer.Ordinal)
		{
			[SessionFacts.ClientPackageVersion] = "1.0.0"
		};
		static string Status(string assemblies)
		{
			return """{"ok":true,"plugin":{"active":true},"assemblies":[""" + assemblies + "]}";
		}

		const string Hosting = """{"role":"clientHosting","informationalVersion":"1.0.0+0123abc"}""";
		const string Core = """{"role":"clientCore","informationalVersion":"1.0.0"}""";

		Assert.Equal(ReceiptStatus.Passed, check.Evaluate(Evidence([("status", Status(Hosting + "," + Core))], [], [], [], facts)).Status);
		Assert.Equal(ReceiptStatus.Failed, check.Evaluate(Evidence([("status", Status(string.Empty))], [], [], [], facts)).Status);
		Assert.Equal(ReceiptStatus.Failed, check.Evaluate(Evidence([("status", Status(Hosting))], [], [], [], facts)).Status);
		Assert.Equal(ReceiptStatus.Failed, check.Evaluate(Evidence([("status", Status(Hosting + "," +
			Core.Replace("1.0.0", "1.0.0-rc.1", StringComparison.Ordinal)))], [], [], [], facts)).Status);
		Assert.Equal(ReceiptStatus.NotExecuted, check.Evaluate(Evidence(("status", Status(Hosting + "," + Core)))).Status);
	}

	[Theory]
	[InlineData("true", "true", "true", true)]
	[InlineData("false", "true", "true", false)]
	[InlineData("true", "false", "true", false)]
	[InlineData("true", "true", "false", false)]
	public void TrustedLoadMustReplaceTheUnsavedRecordChange(string marked, string loaded, string restored, bool passes)
	{
		QualificationCheck check = Check("Q34", "S1", "table-file-round-trip");
		SessionEvidence evidence = Evidence(
			("table-save", """{"saved":true,"fileExists":true}"""),
			("table-mark-unsaved", marked),
			("table-load", "{\"loaded\":" + loaded + "}"),
			("table-verify-restored", restored));

		Assert.Equal(passes ? ReceiptStatus.Passed : ReceiptStatus.Failed, check.Evaluate(evidence).Status);
	}

	[Fact]
	public void RunnerFactsDecideTheBundleAndHygieneChecks()
	{
		Dictionary<string, string> facts = new(StringComparer.Ordinal)
		{
			[SessionFacts.BundleClientAssembliesMatch] = "true",
			[SessionFacts.ExpectedBridgeSha256] = "b008",
			[SessionFacts.BundleBridgeSha256] = "b008",
			[SessionFacts.DebugOutputSensitiveHits] = "1"
		};

		Assert.Equal(ReceiptStatus.Passed, Check("Q40", "S1", "client-assemblies-packed").Evaluate(Evidence(facts: facts)).Status);
		Assert.Equal(ReceiptStatus.Passed, Check("Q40", "S1", "bridge-reviewed").Evaluate(Evidence(facts: facts)).Status);
		Assert.Equal(ReceiptStatus.Failed, Check("Q46", "S1", "debug-output-clean").Evaluate(Evidence(facts: facts)).Status);
		Assert.Equal(ReceiptStatus.NotExecuted, Check("Q45", "S1", "no-module-injected").Evaluate(Evidence(facts: facts)).Status);
	}

	[Fact]
	public void TheTemplateMustRestoreTheSelectedPackage()
	{
		QualificationCheck check = Check("Q40", "S6", "template-sdk-content-hash");
		Dictionary<string, string> facts = new(StringComparer.Ordinal)
		{
			[SessionFacts.TemplateSdkContentHash] = "candidate"
		};

		Assert.Equal(ReceiptStatus.NotExecuted, check.Evaluate(Evidence(facts)).Status);
		facts[SessionFacts.ExpectedSdkContentHash] = "different";
		Assert.Equal(ReceiptStatus.Failed, check.Evaluate(Evidence(facts)).Status);
		facts[SessionFacts.ExpectedSdkContentHash] = "candidate";
		Assert.Equal(ReceiptStatus.Passed, check.Evaluate(Evidence(facts)).Status);
	}

	[Fact]
	public void TheNeighbourIdentityMustHoldEveryBoolean()
	{
		QualificationCheck check = Check("Q10", "S5a", "neighbour-identity");
		const string Answer = "Sdk1Neighbour=Answering; SdkHostingMajorIs1=True; BridgeMatchesPackage=True; " +
							  "OwnLoadContextIsNotDefault=True; SdkHostingMajor3LoadedElsewhere=True";

		Assert.Equal(ReceiptStatus.Passed, check.Evaluate(Evidence(("neighbour-identity", Answer))).Status);
		Assert.Equal(ReceiptStatus.Failed, check.Evaluate(Evidence(("neighbour-identity",
			Answer.Replace("BridgeMatchesPackage=True", "BridgeMatchesPackage=False", StringComparison.Ordinal)))).Status);
		Assert.Equal(ReceiptStatus.Failed, check.Evaluate(Evidence(("neighbour-identity",
			Answer.Replace("SdkHostingMajor3", "SdkHostingMajor2", StringComparison.Ordinal)))).Status);
	}

	[Theory]
	[InlineData("S5a")]
	[InlineData("S5b")]
	public void BothClientPluginsMustLoadHostingThree(string session)
	{
		QualificationCheck check = Check("Q10", session, "client-sdk-hosting-3");
		const string Current = "CheatEngine.SDK.Hosting, Version=3.0.0.0";
		const string Old = "CheatEngine.SDK.Hosting, Version=2.0.0.0";

		Assert.Equal(ReceiptStatus.Passed, check.Evaluate(Evidence(("a-identity", Current), ("b-identity", Current))).Status);
		Assert.Equal(ReceiptStatus.Failed, check.Evaluate(Evidence(("a-identity", Current), ("b-identity", Old))).Status);
		Assert.Equal(ReceiptStatus.Failed, check.Evaluate(Evidence(("a-identity", Old), ("b-identity", Current))).Status);
	}

	[Fact]
	public void AReceiptCarriesTheLevelOfItsScenario()
	{
		QualificationReceipt receipt = Check("Q09", "S5b", "both-enabled").ToReceipt("20260925T101530Z-a1b2", Evidence(
			("a-identity", "Plugin=A; PluginAssembly=A"), ("b-identity", "Plugin=B; PluginAssembly=B")));

		Assert.Equal(("S5b", "Q09", "both-enabled", "C4", ReceiptStatus.Passed),
			(receipt.Session, receipt.Scenario, receipt.Check, receipt.Level, receipt.Status));
	}

	private static QualificationCheck Check(string scenario, string session, string name)
	{
		return Assert.Single(ScenarioEvaluators.Checks,
			check => check.Scenario == scenario && check.Session == session && check.Name == name);
	}

	private static SessionEvidence Evidence(params (string Step, string Value)[] records)
	{
		return Evidence(records, [], [], [], null);
	}

	private static SessionEvidence Evidence((string Step, string Value) first, string[] errors)
	{
		return Evidence([first], errors, [], [], null);
	}

	private static SessionEvidence Evidence((string Step, string Value) first, (string Step, string Value) second,
		string[]? errors = null, string[]? notExecuted = null)
	{
		return Evidence([first, second], errors ?? [], notExecuted ?? [], [], null);
	}

	private static SessionEvidence Evidence(string[] lifecycle)
	{
		return Evidence([], [], [], lifecycle, null);
	}

	private static SessionEvidence Evidence(Dictionary<string, string> facts)
	{
		return Evidence([], [], [], [], facts);
	}

	/// <summary>The ledger of one disabled enable: its configured fault, the disable stages and the cleanup log line.</summary>
	private static string[] Disabled(int enable, string fault, string faultStage, bool aggregated)
	{
		string prefix = "ledger\t#" + enable.ToString(CultureInfo.InvariantCulture) + " ";
		string[] ledger =
		[
			prefix + "configure fault=" + fault + " reason=Selected", prefix + "activated", prefix + "plugin.disabling",
			prefix + "last.disabling", prefix + "scenario.disabling", prefix + faultStage, prefix + "first.disabling",
			prefix + "resource.disposed"
		];
		return aggregated
			? [.. ledger, "log\tWarning\tCheatEngine.Client.Hosting.CheatEngineClientPlugin\t5\tCheat Engine Client activation {Epoch} completed cleanup with {FailureCount} failure(s)."]
			: ledger;
	}

	private static SessionEvidence DebugOutput(string debugOutput)
	{
		return new SessionEvidence(TranscriptParser.Parse(Encoding.UTF8.GetBytes("DONE\n")), debugOutput, [],
			new Dictionary<string, string>(StringComparer.Ordinal));
	}

	private static SessionEvidence Evidence((string Step, string Value)[] records, string[] errors, string[] notExecuted,
		string[] lifecycle, Dictionary<string, string>? facts)
	{
		StringBuilder transcript = new();
		foreach ((string step, string value) in records)
		{
			string status = errors.Contains(step) ? "error" : notExecuted.Contains(step) ? "notexecuted" : "ok";
			transcript.Append("R\t").Append(step).Append('\t').Append(status).Append('\t')
				.Append('"').Append(value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal))
				.Append("\"\n");
		}

		return new SessionEvidence(TranscriptParser.Parse(Encoding.UTF8.GetBytes(transcript.Append("DONE\n").ToString())),
			string.Empty, lifecycle, facts ?? new Dictionary<string, string>(StringComparer.Ordinal));
	}
}
