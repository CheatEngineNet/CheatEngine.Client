using System.Globalization;
using System.Text.RegularExpressions;

using CheatEngine.Client.Repository.Tests.Infrastructure;

using YamlDotNet.RepresentationModel;

namespace CheatEngine.Client.Repository.Tests.Workflows;

/// <summary>
/// Freezes the CI contract shared with CheatEngine.SDK: the required check "CI / Gate" and how it is produced, the job
/// ids and names, the Sonda expectation, runner labels, timeouts, permissions, action pins, artifact names, the absence
/// of NuGet caches on release-reachable paths, locked restores, and the build-test order that tests the packages CI
/// publishes. The rules iterate the workflows that exist, so workflows added later are held to them too. They assert
/// structure, not long literal text, so the YAML can be reformatted safely.
/// </summary>
public sealed partial class WorkflowContractTests
{
	private const string CiWorkflow = ".github/workflows/ci.yml";
	private const string SondaWorkflow = ".github/workflows/sonda.yml";
	private const string MainCiWorkflow = ".github/workflows/main-ci.yml";
	private const string PullRequestCiWorkflow = ".github/workflows/pull-request-ci.yml";
	private const string PolicyWorkflow = ".github/workflows/pr-policy.yml";
	private const string ReleaseWorkflow = ".github/workflows/release.yml";
	private const string SetupAction = ".github/actions/setup-dotnet/action.yml";
	private const string SetupActionReference = "./.github/actions/setup-dotnet";
	private const string ZizmorConfig = ".github/zizmor.yml";

	private static readonly string[] PinnedRunners = ["windows-2025", "ubuntu-24.04"];

	/// <summary>The PowerShell workflows of the CI pipeline; other workflows (for example Scorecard) may omit defaults.</summary>
	private static readonly string[] PipelineWorkflows = [CiWorkflow, MainCiWorkflow, PullRequestCiWorkflow];

	/// <summary>Workflows every job of which a release run, Sonda or CodeQL can reach: none may use a NuGet package cache.</summary>
	private static readonly string[] ReleaseReachableWorkflows =
	[
		CiWorkflow, SondaWorkflow, ".github/workflows/codeql.yml", ReleaseWorkflow
	];

	/// <summary>The frozen job ids and names of ci.yml (a check is named "CI / &lt;name&gt;").</summary>
	private static readonly Dictionary<string, string> CiJobs = new(StringComparer.Ordinal)
	{
		["build-test"] = "Build and test (${{ matrix.configuration }})",
		["aot"] = "Native AOT publication probe",
		["sonda"] = "Sonda",
		["lint"] = "Lint",
		["format"] = "Format",
		["dependency-review"] = "Dependency review",
		["lock-files"] = "Lock files",
		["compatibility"] = ".NET 11 and .NET 10 compatibility",
		["gate"] = "Gate"
	};

	/// <summary>Advisory ci.yml jobs outside the Gate (continue-on-error). The Client has none; keep the mechanism.</summary>
	private static readonly HashSet<string> AdvisoryJobs = new(StringComparer.Ordinal);

	/// <summary>Job ids the Client pipeline retired; they must not come back.</summary>
	private static readonly string[] RetiredJobs = ["validate", "lint-workflows"];

	/// <summary>
	/// Every artifact name a workflow may upload. Names are reserved so producers and consumers cannot drift and an
	/// upload never collides; adding one is a reviewed change of this list.
	/// </summary>
	private static readonly HashSet<string> ReservedArtifacts = new(StringComparer.Ordinal)
	{
		"nuget-packages",
		"nuget-lockfiles",
		"coverage",
		"sonda-report",
		"test-results-Debug",
		"test-results-Release",
		"test-dumps-Debug",
		"test-dumps-Release",
		"release-notes",
		"release-staging",
		"attestation-bundles",
		// Advisory governance workflows.
		"dependency-snapshot",
		"scorecard-results"
	};

	/// <summary>Names the old pipeline used; reusing one would silently feed an obsolete consumer.</summary>
	private static readonly string[] RetiredArtifacts = ["test-results", "native-aot-probe"];

	/// <summary>The canonical pin of each action used by either repository (owner/repository, commit SHA, release tag).</summary>
	private static readonly Dictionary<string, (string Sha, string Version)> CanonicalPins = new(StringComparer.Ordinal)
	{
		["actions/checkout"] = ("3d3c42e5aac5ba805825da76410c181273ba90b1", "v7.0.1"),
		["actions/upload-artifact"] = ("cf430e030ddbb5b0abf93d22962f4752f3646cd9", "v7.0.2"),
		["actions/download-artifact"] = ("9000827ccba6bdab643e8b6fd33ac0654aef8333", "v8.0.2"),
		["actions/setup-dotnet"] = ("0f4a354dd5547a28c70b7853dbd95d5b67886e73", "v6.1.0"),
		["actions/setup-java"] = ("d1374f8ac74474200d16ef8ecee22c7ae7a51880", "v6.3.0"),
		["actions/attest"] = ("1e69f48acb82d1966a394da916b4c1698aa569d6", "v4.2.2"),
		["NuGet/login"] = ("8d196754b4036150537f80ac539e15c2f1028841", "v1.2.0"),
		["xmake-io/github-action-setup-xmake"] = ("3a1a5dddfc7fa625d9a698738334bf55655a861a", "v1.2.5"),
		["actions/dependency-review-action"] = ("bbc44d14a204704ccc493733616cd1e93a0321ec", "v5.0.1"),
		["zizmorcore/zizmor-action"] = ("1b4550e929643b8b26a62303c6bd64814271a4f1", "v0.9.2"),
		["github/codeql-action"] = ("915412ff23e8b7659517e607487dbeae018f2934", "v4.39.5"),
		["ossf/scorecard-action"] = ("23f22cd43608bae7a1f1fa2603d7314dee9538a5", "v2.6.0"),
		["actions/cache"] = ("55cc8345863c7cc4c66a329aec7e433d2d1c52a9", "v6.1.0")
	};

	// ---- Callers, triggers and the required check -------------------------------------------------------------------

	[Fact]
	public void CallersInvokeCiThroughJobCiNamedCi()
	{
		List<string> callers = [];
		foreach (WorkflowFile workflow in WorkflowFile.Workflows())
		{
			foreach (WorkflowJob job in workflow.Jobs)
			{
				if (job.Uses == "./.github/workflows/ci.yml")
				{
					callers.Add(workflow.RelativePath);
					Assert.True(job.Id == "ci" && job.Name == "CI",
						$"{workflow.RelativePath} calls ci.yml from job '{job.Id}' named '{job.Name}'; the required check is 'CI / Gate', so the caller must be job 'ci' named 'CI'.");
				}
			}
		}

		Assert.Contains(PullRequestCiWorkflow, callers);
		Assert.Contains(MainCiWorkflow, callers);
		if (WorkflowFile.Exists(ReleaseWorkflow))
		{
			Assert.Contains(ReleaseWorkflow, callers);
		}
	}

	[Fact]
	public void NoWorkflowUsesPullRequestTargetOrAMergeGroupTrigger()
	{
		foreach (WorkflowFile workflow in WorkflowFile.Workflows())
		{
			string[] triggers = Triggers(workflow);
			Assert.False(triggers.Contains("pull_request_target"),
				$"{workflow.RelativePath} uses pull_request_target, which runs untrusted code with repository secrets.");
			Assert.False(triggers.Contains("merge_group"),
				$"{workflow.RelativePath} listens to merge_group; there is no merge queue, and an untested event path must not produce the required check.");
		}
	}

	[Fact]
	public void PullRequestAndPolicyWorkflowsHaveNoPathFilters()
	{
		foreach (string path in new[] { PullRequestCiWorkflow, PolicyWorkflow })
		{
			if (!WorkflowFile.Exists(path))
			{
				continue;
			}

			WorkflowFile workflow = WorkflowFile.Load(path);
			if (Yaml.Get(workflow.Root, "on") is YamlMappingNode on)
			{
				foreach (KeyValuePair<YamlNode, YamlNode> trigger in on.Children)
				{
					YamlMappingNode? filters = trigger.Value as YamlMappingNode;
					Assert.True(Yaml.Get(filters, "paths") is null && Yaml.Get(filters, "paths-ignore") is null,
						$"{path} filters its '{((YamlScalarNode) trigger.Key).Value}' trigger by path; a required check that does not run on some pull requests never reports and blocks them, or lets them through unchecked.");
				}
			}
		}
	}

	[Fact]
	public void MainCiHasNoConcurrencyGroup()
	{
		WorkflowFile workflow = WorkflowFile.Load(MainCiWorkflow);
		Assert.Null(Yaml.Get(workflow.Root, "concurrency"));
		Assert.Null(Yaml.Get(workflow.Job("ci").Node, "concurrency"));
		string[] expectedTriggers = ["push", "workflow_dispatch"];
		Assert.Equal(expectedTriggers, Triggers(workflow).Order(StringComparer.Ordinal).ToArray());
		Assert.Equal("true", Yaml.Scalar(Yaml.Mapping(workflow.Job("ci").Node, "with"), "sonda"));
	}

	[Fact]
	public void PullRequestCiCancelsSupersededRunsByPullRequestNumber()
	{
		WorkflowFile workflow = WorkflowFile.Load(PullRequestCiWorkflow);
		YamlMappingNode concurrency = Assert.IsType<YamlMappingNode>(Yaml.Get(workflow.Root, "concurrency"));
		Assert.Contains("github.event.pull_request.number", Yaml.Scalar(concurrency, "group") ?? string.Empty, StringComparison.Ordinal);
		Assert.Equal("true", Yaml.Scalar(concurrency, "cancel-in-progress"));

		YamlMappingNode pullRequest = Assert.IsType<YamlMappingNode>(Yaml.Get(Yaml.Mapping(workflow.Root, "on"), "pull_request"));
		string[] types = Yaml.Sequence(pullRequest, "types")!.Children.Select(static type => ((YamlScalarNode) type).Value!).ToArray();
		string[] expectedTypes = ["opened", "synchronize", "reopened", "ready_for_review"];
		Assert.Equal(expectedTypes, types);

		WorkflowJob ci = workflow.Job("ci");
		Assert.Equal("!github.event.pull_request.draft", Yaml.NormalizeExpression(ci.Condition));
		Assert.Equal("true", Yaml.Scalar(Yaml.Mapping(ci.Node, "with"), "sonda"));
	}

	// ---- ci.yml jobs and the Gate -------------------------------------------------------------------------------------

	[Fact]
	public void CiJobsMatchTheFrozenContractIdsAndNames()
	{
		WorkflowFile ci = WorkflowFile.Load(CiWorkflow);
		Dictionary<string, string?> jobs = ci.Jobs.ToDictionary(static job => job.Id, static job => job.Name, StringComparer.Ordinal);

		Assert.Equal(CiJobs.Keys.Order(StringComparer.Ordinal), jobs.Keys.Order(StringComparer.Ordinal));
		foreach ((string id, string name) in CiJobs)
		{
			Assert.True(jobs[id] == name, $"ci.yml job '{id}' is named '{jobs[id]}'; the contract name is '{name}'.");
		}

		foreach (string retired in RetiredJobs)
		{
			Assert.False(jobs.ContainsKey(retired), $"ci.yml brings back the retired job '{retired}'.");
		}

		Assert.Equal("CI", Yaml.Scalar(ci.Root, "name"));
		string[] expectedTriggers = ["workflow_call"];
		Assert.Equal(expectedTriggers, Triggers(ci));
	}

	[Fact]
	public void GateJobIsNamedGateRunsAlwaysAndHasNoPermissions()
	{
		WorkflowJob gate = WorkflowFile.Load(CiWorkflow).Job("gate");

		Assert.Equal("Gate", gate.Name);
		Assert.Equal("always()", Yaml.NormalizeExpression(gate.Condition));
		YamlMappingNode permissions = Assert.IsType<YamlMappingNode>(Yaml.Get(gate.Node, "permissions"));
		Assert.Empty(permissions.Children);
		Assert.Equal("ubuntu-24.04", gate.RunsOn);
		Assert.DoesNotContain(gate.Steps, static step => step.UsesAction("actions/checkout"));

		WorkflowStep check = Assert.Single(gate.Steps);
		Assert.Equal("toJSON(needs)", Yaml.NormalizeExpression(check.Env("NEEDS")));
		Assert.Contains("ConvertFrom-Json", check.Run, StringComparison.Ordinal);
		Assert.Contains("exit 1", check.Run, StringComparison.Ordinal);
	}

	[Fact]
	public void GateNeedsEveryOtherCiJobExceptTheAdvisoryAllowlist()
	{
		WorkflowFile ci = WorkflowFile.Load(CiWorkflow);
		string[] expected = ci.Jobs.Select(static job => job.Id)
			.Where(static id => id != "gate" && !AdvisoryJobs.Contains(id))
			.Order(StringComparer.Ordinal)
			.ToArray();
		string[] needs = ci.Job("gate").Needs.Order(StringComparer.Ordinal).ToArray();

		Assert.True(expected.SequenceEqual(needs),
			$"gate.needs = [{string.Join(", ", needs)}] but must list every other ci.yml job: [{string.Join(", ", expected)}]. A job missing from the Gate can fail without failing 'CI / Gate'.");

		foreach (string advisory in AdvisoryJobs)
		{
			Assert.Equal("true", Yaml.Scalar(ci.Job(advisory).Node, "continue-on-error"));
		}
	}

	[Fact]
	public void OnlySondaAndGateHaveJobLevelConditions()
	{
		foreach (WorkflowJob job in WorkflowFile.Load(CiWorkflow).Jobs)
		{
			if (job.Id is "sonda" or "gate")
			{
				Assert.False(string.IsNullOrWhiteSpace(job.Condition), $"ci.yml job '{job.Id}' must keep its condition.");
				continue;
			}

			Assert.True(job.Condition is null,
				$"ci.yml job '{job.Id}' has a job-level condition; the Gate accepts no skip except sonda, so decide per event at step level.");
		}
	}

	[Fact]
	public void SondaConditionEqualsTheGateSondaExpectedExpression()
	{
		WorkflowFile ci = WorkflowFile.Load(CiWorkflow);
		string condition = Yaml.NormalizeExpression(ci.Job("sonda").Condition);
		string expected = Yaml.NormalizeExpression(Assert.Single(ci.Job("gate").Steps).Env("SONDA_EXPECTED"));

		Assert.Equal(expected, condition);
		Assert.Equal("inputs.sonda", condition);
	}

	[Fact]
	public void SondaConsumesCoverageAndEnforcesTheQualityGateWithoutSecrets()
	{
		WorkflowJob sonda = WorkflowFile.Load(CiWorkflow).Job("sonda");
		Assert.Equal("./.github/workflows/sonda.yml", sonda.Uses);
		Assert.Equal("build-test", Assert.Single(sonda.Needs));
		Assert.False(sonda.Node.Children.ContainsKey(new YamlScalarNode("secrets")));

		WorkflowFile workflow = WorkflowFile.Load(SondaWorkflow);
		YamlMappingNode? call = Yaml.Mapping(Yaml.Mapping(workflow.Root, "on"), "workflow_call");
		Assert.Null(Yaml.Mapping(call, "secrets"));

		IReadOnlyList<WorkflowStep> steps = workflow.Job("analyze").Steps;
		WorkflowStep checkout = Assert.Single(steps, static step => step.UsesAction("actions/checkout"));
		Assert.Equal("0", checkout.With("fetch-depth"));
		Assert.Equal("false", checkout.With("persist-credentials"));
		Assert.Contains(steps, static step => step.UsesAction("actions/download-artifact") && step.With("name") == "coverage");
		WorkflowStep install = Assert.Single(steps, static step => step.Name == "Install verified Sonda");
		Assert.Contains("sha256sum --check", install.Run, StringComparison.Ordinal);
		Assert.Contains("gh attestation verify", install.Run, StringComparison.Ordinal);
		WorkflowStep prepare = Assert.Single(steps, static step => step.Name == "Prepare the comparison");
		Assert.Contains("git show", prepare.Run, StringComparison.Ordinal);
		Assert.Contains("git worktree add", prepare.Run, StringComparison.Ordinal);
		Assert.Contains("git merge-base HEAD", prepare.Run, StringComparison.Ordinal);
		Assert.Contains("git diff --exit-code --name-only --find-renames=100% --diff-filter=r", prepare.Run, StringComparison.Ordinal);
		Assert.Contains("git diff --quiet HEAD \"$scan_commit\"", prepare.Run, StringComparison.Ordinal);
		WorkflowStep scan = Assert.Single(steps, static step => step.Name == "Scan and enforce the quality gate");
		Assert.Contains("--sandbox require", scan.Run, StringComparison.Ordinal);
		Assert.Contains("--new-code", scan.Run, StringComparison.Ordinal);
		Assert.Contains("--coverage", scan.Run, StringComparison.Ordinal);
		Assert.DoesNotContain("--no-gate", scan.Run, StringComparison.Ordinal);
		Assert.Contains(steps, static step => step.UsesAction("actions/upload-artifact") && step.With("name") == "sonda-report");
	}

	// ---- build-test ---------------------------------------------------------------------------------------------------

	[Fact]
	public void CompatibilityBuildUsesLocalSdkOnlyOutsideProduction()
	{
		WorkflowJob compatibility = WorkflowFile.Load(CiWorkflow).Job("compatibility");
		WorkflowStep verify = Assert.Single(compatibility.Steps, static step =>
			step.Run.Contains("eng/dotnet11/Verify.ps1", StringComparison.Ordinal));
		Assert.Equal("inputs.production-packages", Yaml.NormalizeExpression(verify.Env("PRODUCTION_PACKAGES")));
		Assert.Contains("-SdkCandidate:($env:PRODUCTION_PACKAGES -ne 'true')", verify.Run, StringComparison.Ordinal);
	}

	[Fact]
	public void ProductionReleasePacksBeforeTestingAndExportsThePackageSource()
	{
		WorkflowJob buildTest = WorkflowFile.Load(CiWorkflow).Job("build-test");
		IReadOnlyList<WorkflowStep> steps = buildTest.Steps;
		WorkflowStep build = Assert.Single(steps, static step => DotnetBuild().IsMatch(step.Run));
		WorkflowStep pack = Assert.Single(steps, static step => DotnetPack().IsMatch(step.Run));
		WorkflowStep test = Assert.Single(steps, static step => DotnetTest().IsMatch(step.Run));

		Assert.True(build.Index < pack.Index && pack.Index < test.Index, "build-test must run Build, then Pack, then Test.");
		Assert.Equal("pack", pack.Id);
		Assert.Contains("'Release'", pack.Condition ?? string.Empty, StringComparison.Ordinal);
		Assert.Contains("inputs.production-packages", pack.Condition ?? string.Empty, StringComparison.Ordinal);
		Assert.Equal("inputs.production-packages && 'false' || 'true'",
			Yaml.NormalizeExpression(Yaml.Scalar(Yaml.Mapping(buildTest.Node, "env"), "CheatEngineSdkSourceMode")));
		Assert.Contains("--no-build", pack.Run, StringComparison.Ordinal);
		Assert.Contains("manifest.spdx.json", pack.Run, StringComparison.Ordinal);

		Assert.Equal("steps.pack.outputs.package-source", Yaml.NormalizeExpression(test.Env("PACKAGE_SOURCE")));
		Assert.Contains("CHEATENGINE_CLIENT_PACKAGE_SOURCE", test.Run, StringComparison.Ordinal);
		Assert.DoesNotContain("CHEATENGINE_CLIENT_PACKAGE_SOURCE", Yaml.Keys(Yaml.Mapping(buildTest.Node, "env")));
		foreach (WorkflowStep step in steps)
		{
			Assert.Null(step.Env("CHEATENGINE_CLIENT_PACKAGE_SOURCE"));
		}
	}

	[Fact]
	public void SourceAndDebugLegsExcludePackageConsumptionTestsByTraitNeverBySkip()
	{
		WorkflowStep test = TestStep();
		IReadOnlyList<string> tokens = Yaml.Tokens(test.Run);

		Assert.Contains("Category=PackageConsumption", TraitExclusions(tokens));
		Assert.Contains("$env:PRODUCTION_PACKAGES -ne 'true' -or $env:CONFIGURATION -eq 'Debug'", test.Run, StringComparison.Ordinal);
		Assert.DoesNotContain("Category=PackageConsumption", TraitExclusions(Yaml.Tokens(SharedTestOptions(test.Run))));
		Assert.Equal("on", TokenAfter(tokens, "--fail-skips"));
		Assert.Equal("CheatEngine.Client.slnx", TokenAfter(tokens, "--solution"));
		Assert.Contains("--no-build", tokens);
		Assert.DoesNotContain("--", tokens);
		Assert.DoesNotContain("--filter-class", tokens);
		Assert.DoesNotContain("--filter-not-class", tokens);
	}

	/// <summary>
	/// The live qualification tests start a sandboxed Cheat Engine: they run only on a maintainer workstation that sets the
	/// opt-in, and fail rather than skip anywhere else. CI therefore excludes them by trait in the option array both legs
	/// share, never through a branch, a positive filter or a skip, and no workflow ever sets the opt-in variables.
	/// </summary>
	[Fact]
	public void LiveQualificationTestsNeverRunInCi()
	{
		WorkflowStep test = TestStep();
		IReadOnlyList<string> shared = Yaml.Tokens(SharedTestOptions(test.Run));
		Assert.Contains("Category=LiveQualification", TraitExclusions(shared));
		Assert.Equal("on", TokenAfter(shared, "--fail-skips"));

		foreach (WorkflowFile workflow in WorkflowFile.WorkflowsAndActions())
		{
			Assert.DoesNotContain("CHEATENGINE_CLIENT_LIVE_QUALIFICATION", workflow.Text, StringComparison.Ordinal);
			foreach (WorkflowStep step in workflow.Jobs.SelectMany(static job => job.Steps).Concat(workflow.CompositeSteps)
						 .Where(static step => DotnetTest().IsMatch(step.Run)))
			{
				IReadOnlyList<string> tokens = Yaml.Tokens(step.Run);
				Assert.True(TraitExclusions(tokens).Contains("Category=LiveQualification"),
					$"{workflow.RelativePath} step '{step.Name}' runs dotnet test without --filter-not-trait Category=LiveQualification.");
				Assert.DoesNotContain("--filter-trait", tokens);
				Assert.DoesNotContain("--filter-query", tokens);
				Assert.DoesNotContain("--filter-uid", tokens);
			}
		}
	}

	[Fact]
	public void HangDumpTimeoutIsWellBelowTheBuildTestJobTimeout()
	{
		WorkflowJob buildTest = WorkflowFile.Load(CiWorkflow).Job("build-test");
		IReadOnlyList<string> tokens = Yaml.Tokens(TestStep().Run);
		Assert.Contains("--hangdump", tokens);
		Assert.Contains("--crashdump", tokens);

		string timeout = TokenAfter(tokens, "--hangdump-timeout");
		Match duration = HangDumpDuration().Match(timeout);
		Assert.True(duration.Success, $"--hangdump-timeout '{timeout}' must use m, min, s or h.");
		double minutes = double.Parse(duration.Groups["value"].Value, CultureInfo.InvariantCulture) *
						 duration.Groups["unit"].Value switch
						 {
							 "s" => 1.0 / 60.0,
							 "h" => 60.0,
							 _ => 1.0
						 };
		int jobTimeout = int.Parse(buildTest.TimeoutMinutes!, CultureInfo.InvariantCulture);
		Assert.True(minutes <= jobTimeout / 2.0,
			$"The hang dump fires after {minutes} minutes without test activity; keep it at most half of build-test's {jobTimeout}-minute timeout so the dump is written and uploaded.");
	}

	[Fact]
	public void BuildTestNeverPromotesEveryWarningToAnError()
	{
		foreach (WorkflowFile workflow in WorkflowFile.WorkflowsAndActions())
		{
			foreach (WorkflowStep step in workflow.Jobs.SelectMany(static job => job.Steps).Concat(workflow.CompositeSteps))
			{
				Assert.False(WarnAsErrorSwitch().IsMatch(step.Run),
					$"{workflow.RelativePath} step '{step.Name}' passes -warnaserror, which also promotes the NU1901/NU1902 audit warnings and overrides the NuGet audit policy; TreatWarningsAsErrors already covers compiler and analyzer warnings.");
			}
		}
	}

	[Fact]
	public void BenchmarksAreCompiledByTheSolutionBuild()
	{
		XDocument solution = XDocument.Load(RepositoryRoot.SolutionPath);
		Assert.Contains(solution.Descendants("Project"),
			static project => (string?) project.Attribute("Path") == "tests/CheatEngine.Client.Benchmarks/CheatEngine.Client.Benchmarks.csproj");

		IReadOnlyList<WorkflowStep> steps = WorkflowFile.Load(CiWorkflow).Job("build-test").Steps;
		WorkflowStep build = Assert.Single(steps, static step => DotnetBuild().IsMatch(step.Run));
		Assert.Contains("CheatEngine.Client.slnx", build.Run, StringComparison.Ordinal);
		Assert.Contains(steps, static step => step.Run.Contains("CheatEngine.Client.Benchmarks.csproj", StringComparison.Ordinal) &&
											  step.Run.Contains("--list", StringComparison.Ordinal));
	}

	[Fact]
	public void AotJobPublishesAndRunsTheAotProbe()
	{
		WorkflowJob aot = WorkflowFile.Load(CiWorkflow).Job("aot");
		Assert.Equal("windows-2025", aot.RunsOn);
		Assert.Empty(aot.Needs);

		WorkflowStep setup = Assert.Single(aot.Steps, static step => step.Uses == SetupActionReference);
		Assert.Contains("tests/CheatEngine.Client.AotProbe/CheatEngine.Client.AotProbe.csproj", setup.With("restore") ?? string.Empty, StringComparison.Ordinal);

		WorkflowStep publish = Assert.Single(aot.Steps, static step => DotnetPublish().IsMatch(step.Run));
		Assert.Contains("tests/CheatEngine.Client.AotProbe/CheatEngine.Client.AotProbe.csproj", publish.Run, StringComparison.Ordinal);
		Assert.Contains("--no-restore", publish.Run, StringComparison.Ordinal);
		Assert.DoesNotContain("--runtime", publish.Run, StringComparison.Ordinal);
		Assert.Contains("CheatEngine.Client.AotProbe.exe", publish.Run, StringComparison.Ordinal);
		Assert.Contains("$LASTEXITCODE", publish.Run, StringComparison.Ordinal);

		foreach (WorkflowStep upload in aot.Steps.Where(static step => step.UsesAction("actions/upload-artifact")))
		{
			Assert.DoesNotContain("aot-probe", upload.With("path") ?? string.Empty, StringComparison.Ordinal);
		}
	}

	// ---- lint, format, dependency review, lock files ------------------------------------------------------------------

	[Fact]
	public void LintJobRunsActionlintAndZizmorOnEveryEvent()
	{
		WorkflowJob lint = WorkflowFile.Load(CiWorkflow).Job("lint");
		Assert.Null(lint.Condition);
		Assert.Equal("ubuntu-24.04", lint.RunsOn);

		WorkflowStep checkout = Assert.Single(lint.Steps, static step => step.UsesAction("actions/checkout"));
		Assert.Null(checkout.With("sparse-checkout"));

		Assert.Contains(lint.Steps, static step => step.Run.Contains("actionlint", StringComparison.Ordinal) &&
												   step.Run.Contains("Get-FileHash", StringComparison.Ordinal));
		WorkflowStep zizmor = Assert.Single(lint.Steps, static step => step.UsesAction("zizmorcore/zizmor-action"));
		Assert.Equal("false", zizmor.With("online-audits"));
		Assert.Equal("false", zizmor.With("advanced-security"));
		Assert.Equal(ZizmorConfig, zizmor.With("config"));
		foreach (WorkflowStep step in lint.Steps)
		{
			Assert.Null(step.Condition);
		}
	}

	[Fact]
	public void ZizmorAndActionlintArePinnedByVersionAndChecksum()
	{
		WorkflowJob lint = WorkflowFile.Load(CiWorkflow).Job("lint");
		YamlMappingNode? env = Yaml.Mapping(lint.Node, "env");
		Assert.Matches(ThreePartVersion(), Yaml.Scalar(env, "ACTIONLINT_VERSION") ?? string.Empty);
		Assert.Matches(Sha256Hex(), Yaml.Scalar(env, "ACTIONLINT_SHA256") ?? string.Empty);

		WorkflowStep zizmor = Assert.Single(lint.Steps, static step => step.UsesAction("zizmorcore/zizmor-action"));
		Assert.Matches(ThreePartVersion(), zizmor.With("version") ?? "latest");
	}

	[Fact]
	public void EveryZizmorExceptionCarriesAJustificationComment()
	{
		string[] lines = File.ReadAllLines(Path.Combine(RepositoryRoot.Path, ZizmorConfig));
		int rules = 0;
		for (int index = 0; index < lines.Length; index++)
		{
			if (!RuleEntry().IsMatch(lines[index]))
			{
				continue;
			}

			rules++;
			int previous = index - 1;
			while (previous >= 0 && lines[previous].Trim().Length == 0)
			{
				previous--;
			}

			Assert.True(previous >= 0 && lines[previous].TrimStart().StartsWith('#'),
				$"{ZizmorConfig}:{index + 1} '{lines[index].Trim()}' has no justification comment above it.");
		}

		Assert.True(rules > 0, $"{ZizmorConfig} declares no rule.");

		WorkflowFile config = WorkflowFile.Load(ZizmorConfig);
		foreach (KeyValuePair<YamlNode, YamlNode> rule in Yaml.Mapping(config.Root, "rules")!.Children)
		{
			foreach (YamlNode entry in Yaml.Sequence((YamlMappingNode) rule.Value, "ignore")?.Children ?? [])
			{
				string[] parts = ((YamlScalarNode) entry).Value!.Split(':');
				string? file = WorkflowFile.WorkflowsAndActions().Select(static workflow => workflow.RelativePath)
					.Concat([".github/dependabot.yml"])
					.FirstOrDefault(path => Path.GetFileName(path) == parts[0]);
				Assert.True(file is not null && WorkflowFile.Exists(file),
					$"{ZizmorConfig} ignores '{parts[0]}', which is not a file under .github; remove the stale entry.");
				if (parts.Length > 1)
				{
					string[] target = File.ReadAllLines(Path.Combine(RepositoryRoot.Path, file!));
					int line = int.Parse(parts[1], CultureInfo.InvariantCulture);
					Assert.True(line <= target.Length, $"{ZizmorConfig} ignores {parts[0]}:{line}, past the end of the file.");
					if (((YamlScalarNode) rule.Key).Value == "github-env")
					{
						string window = string.Join('\n', target.Skip(line - 1).Take(4));
						Assert.True(window.Contains("run:", StringComparison.Ordinal) && window.Contains("GITHUB_ENV", StringComparison.Ordinal),
							$"{ZizmorConfig} ignores github-env at {parts[0]}:{line}, which is no longer the constant GITHUB_ENV write; update the line.");
					}
				}
			}
		}
	}

	[Fact]
	public void FormatJobVerifiesWhitespaceWithoutRestore()
	{
		WorkflowJob format = WorkflowFile.Load(CiWorkflow).Job("format");
		Assert.Null(format.Condition);
		Assert.Equal("ubuntu-24.04", format.RunsOn);

		WorkflowStep setup = Assert.Single(format.Steps, static step => step.Uses == SetupActionReference);
		Assert.Null(setup.With("restore"));

		WorkflowStep verify = Assert.Single(format.Steps, static step => step.Run.Contains("dotnet format", StringComparison.Ordinal));
		IReadOnlyList<string> tokens = Yaml.Tokens(verify.Run);
		Assert.Equal("whitespace", TokenAfter(tokens, "format"));
		Assert.Contains("--folder", tokens);
		Assert.Contains("--verify-no-changes", tokens);
		Assert.DoesNotContain(format.Steps, static step => DotnetRestore().IsMatch(step.Run));
	}

	[Fact]
	public void DependencySubmissionSeparatesRestoringProjectsFromWritingTheSnapshot()
	{
		WorkflowFile workflow = WorkflowFile.Load(".github/workflows/dependency-submission.yml");
		WorkflowJob detect = workflow.Job("detect");
		Assert.Null(Yaml.Get(detect.Node, "permissions"));
		WorkflowStep setup = Assert.Single(detect.Steps, static step => step.Uses == SetupActionReference);
		Assert.Equal("CheatEngine.Client.slnx", setup.With("restore"));
		Assert.Contains(detect.Steps, static step => step.Run.Contains("New-DependencySnapshot.ps1", StringComparison.Ordinal));
		WorkflowStep upload = Assert.Single(detect.Steps, static step => step.UsesAction("actions/upload-artifact"));

		WorkflowJob submit = workflow.Job("submit");
		Assert.Equal("detect", Assert.Single(submit.Needs));
		Assert.DoesNotContain(submit.Steps, static step => step.UsesAction("actions/checkout"));
		WorkflowStep download = Assert.Single(submit.Steps, static step => step.UsesAction("actions/download-artifact"));
		Assert.Equal("dependency-snapshot", upload.With("name"));
		Assert.Equal(upload.With("name"), download.With("name"));
	}

	[Fact]
	public void DependencyReviewJobAlwaysRunsAndReviewsOnlyPullRequests()
	{
		WorkflowJob review = WorkflowFile.Load(CiWorkflow).Job("dependency-review");
		Assert.Null(review.Condition);
		Assert.Null(Yaml.Get(review.Node, "permissions"));

		WorkflowStep action = Assert.Single(review.Steps, static step => step.UsesAction("actions/dependency-review-action"));
		Assert.Equal("github.event_name == 'pull_request'", Yaml.NormalizeExpression(action.Condition));
		Assert.Equal("./.github/dependency-review-config.yml", action.With("config-file"));
		Assert.Equal("never", action.With("comment-summary-in-pr"));
		Assert.True(WorkflowFile.Exists(".github/dependency-review-config.yml"));

		Assert.Contains(review.Steps, static step => Yaml.NormalizeExpression(step.Condition) == "github.event_name != 'pull_request'" &&
													 step.Run.Contains("::notice", StringComparison.Ordinal));
	}

	[Fact]
	public void LockFileJobRunsTheVerificationScriptOnWindows()
	{
		WorkflowJob lockFiles = WorkflowFile.Load(CiWorkflow).Job("lock-files");
		Assert.Equal("windows-2025", lockFiles.RunsOn);
		Assert.Null(lockFiles.Condition);

		WorkflowStep setup = Assert.Single(lockFiles.Steps, static step => step.Uses == SetupActionReference);
		Assert.Null(setup.With("restore"));
		Assert.Contains(lockFiles.Steps, static step => LockedSolutionRestore().IsMatch(step.Run));
	}

	// ---- Setup, caches and restores ------------------------------------------------------------------------------------

	[Fact]
	public void CompositeSetupRestoresInLockedModeAndDefaultsCacheToFalse()
	{
		WorkflowFile action = WorkflowFile.Load(SetupAction);
		YamlMappingNode inputs = Yaml.Mapping(action.Root, "inputs")!;
		Assert.Equal("false", Yaml.Scalar(Yaml.Mapping(inputs, "cache"), "default"));
		Assert.Equal(string.Empty, Yaml.Scalar(Yaml.Mapping(inputs, "restore"), "default"));

		IReadOnlyList<WorkflowStep> steps = action.CompositeSteps;
		WorkflowStep install = Assert.Single(steps, static step => step.UsesAction("actions/setup-dotnet"));
		Assert.Equal("global.json", install.With("global-json-file"));
		Assert.Equal("10.0.405", install.With("dotnet-version"));
		Assert.Equal("inputs.cache", Yaml.NormalizeExpression(install.With("cache")));

		WorkflowStep restore = Assert.Single(steps, static step => DotnetRestore().IsMatch(step.Run));
		Assert.Contains("--locked-mode", restore.Run, StringComparison.Ordinal);
		string restoreLine = Assert.Single(restore.Run.Split('\n'), static line => TargetRestore().IsMatch(line));
		Assert.DoesNotContain("--force-evaluate", restoreLine, StringComparison.Ordinal);
		Assert.Contains("$LASTEXITCODE", restore.Run, StringComparison.Ordinal);
		Assert.Contains("dotnet restore <project> --force-evaluate", restore.Run, StringComparison.Ordinal);
		Assert.Equal("inputs.restore", Yaml.NormalizeExpression(restore.Env("RESTORE_TARGETS")));
		Assert.DoesNotContain("${{", restore.Run, StringComparison.Ordinal);
	}

	[Fact]
	public void EveryDotnetJobUsesTheCompositeSetupAction()
	{
		foreach (WorkflowFile workflow in WorkflowFile.Workflows())
		{
			foreach (WorkflowJob job in workflow.Jobs)
			{
				WorkflowStep? firstDotnet = job.Steps.FirstOrDefault(static step => RunsDotnet(step.Run));
				if (firstDotnet is null)
				{
					continue;
				}

				WorkflowStep? setup = job.Steps.FirstOrDefault(static step => step.Uses == SetupActionReference);
				Assert.True(setup is not null && setup.Index < firstDotnet.Index,
					$"{workflow.RelativePath} job '{job.Id}' runs dotnet without {SetupActionReference} first; global.json requires an exact SDK that runner images do not ship.");
				Assert.DoesNotContain(job.Steps, static step => step.UsesAction("actions/setup-dotnet"));
			}
		}
	}

	[Fact]
	public void ReleaseReachableWorkflowsNeverEnableAPackageCache()
	{
		foreach (string path in ReleaseReachableWorkflows.Where(WorkflowFile.Exists))
		{
			WorkflowFile workflow = WorkflowFile.Load(path);
			foreach (WorkflowJob job in workflow.Jobs)
			{
				foreach (WorkflowStep step in job.Steps)
				{
					if (step.Uses == SetupActionReference || step.UsesAction("actions/setup-dotnet"))
					{
						string cache = step.With("cache") ?? "false";
						Assert.True(cache == "false",
							$"{path} job '{job.Id}' enables a NuGet cache (cache: {cache}); a release, Sonda or CodeQL run must never restore packages another run could have written.");
					}

					Assert.False(step.UsesAction("actions/cache"), $"{path} job '{job.Id}' uses actions/cache.");
				}
			}
		}
	}

	[Fact]
	public void NoWorkflowReferencesTheLocalQualificationRunner()
	{
		foreach (WorkflowFile workflow in WorkflowFile.WorkflowsAndActions())
		{
			Assert.DoesNotContain("eng/qualification", workflow.Text, StringComparison.Ordinal);
		}
	}

	[Fact]
	public void NoWorkflowReadsRepositoryVariables()
	{
		foreach (WorkflowFile workflow in WorkflowFile.WorkflowsAndActions())
		{
			Assert.False(RepositoryVariable().IsMatch(workflow.Text),
				$"{workflow.RelativePath} reads a repository variable (vars.*); a setting that is not in the commit cannot be reviewed or reproduced.");
		}
	}

	// ---- Hygiene: runners, timeouts, permissions, pins, checkout, history ---------------------------------------------

	[Fact]
	public void EveryJobHasATimeoutAndAPinnedRunnerLabel()
	{
		foreach (WorkflowFile workflow in WorkflowFile.Workflows())
		{
			foreach (WorkflowJob job in workflow.Jobs)
			{
				if (job.Uses is not null)
				{
					// GitHub rejects runs-on and timeout-minutes on a reusable-workflow call; the callee's jobs are checked.
					Assert.Null(job.RunsOn);
					Assert.Null(job.TimeoutMinutes);
					continue;
				}

				Assert.True(job.RunsOn is not null && PinnedRunners.Contains(job.RunsOn),
					$"{workflow.RelativePath} job '{job.Id}' runs on '{job.RunsOn}'; use one of {string.Join(", ", PinnedRunners)} (never -latest, which moves without a commit).");
				Assert.True(int.TryParse(job.TimeoutMinutes, out int minutes) && minutes > 0,
					$"{workflow.RelativePath} job '{job.Id}' has no timeout-minutes.");
			}
		}
	}

	[Fact]
	public void WorkflowsGrantOnlyReadPermissionsAtTheTopLevel()
	{
		foreach (WorkflowFile workflow in WorkflowFile.Workflows())
		{
			YamlNode? permissions = Yaml.Get(workflow.Root, "permissions");
			Assert.True(permissions is not null,
				$"{workflow.RelativePath} has no top-level permissions; the default token would be broader than needed.");
			if (permissions is YamlMappingNode mapping)
			{
				foreach (KeyValuePair<YamlNode, YamlNode> permission in mapping.Children)
				{
					string level = ((YamlScalarNode) permission.Value).Value!;
					Assert.True(level is "read" or "none",
						$"{workflow.RelativePath} grants '{((YamlScalarNode) permission.Key).Value}: {level}' at the top level; elevate per job only.");
				}
			}
			else
			{
				Assert.Equal("read-all", ((YamlScalarNode) permissions!).Value);
			}
		}

		foreach (string path in PipelineWorkflows)
		{
			YamlMappingNode permissions = Assert.IsType<YamlMappingNode>(Yaml.Get(WorkflowFile.Load(path).Root, "permissions"));
			Assert.Equal("read", Yaml.Scalar(permissions, "contents"));
			Assert.Single(permissions.Children);
		}

		foreach (WorkflowJob job in WorkflowFile.Load(CiWorkflow).Jobs)
		{
			if (job.Id != "gate")
			{
				Assert.True(Yaml.Get(job.Node, "permissions") is null, $"ci.yml job '{job.Id}' changes permissions; no ci.yml job elevates.");
			}
		}
	}

	[Fact]
	public void DefaultShellIsPwshInTheCiWorkflows()
	{
		foreach (string path in PipelineWorkflows)
		{
			YamlMappingNode? run = Yaml.Mapping(Yaml.Mapping(WorkflowFile.Load(path).Root, "defaults"), "run");
			Assert.True(Yaml.Scalar(run, "shell") == "pwsh", $"{path} must set defaults.run.shell: pwsh.");
		}
	}

	[Fact]
	public void EveryRemoteActionIsPinnedToAFullShaWithAVersionComment()
	{
		foreach (WorkflowFile workflow in WorkflowFile.WorkflowsAndActions())
		{
			foreach ((int line, string reference, string? version) in UsesLines(workflow))
			{
				if (reference.StartsWith("./", StringComparison.Ordinal))
				{
					continue;
				}

				Assert.True(PinnedReference().IsMatch(reference) && version is not null && Version().IsMatch(version),
					$"{workflow.RelativePath}:{line} uses '{reference}'; pin every action to a full commit SHA followed by '# vX.Y.Z'.");
			}
		}
	}

	[Fact]
	public void ActionsUseOnePinEverywhereAndMatchTheCanonicalTable()
	{
		Dictionary<string, (string Sha, string Version, string Where)> seen = new(StringComparer.Ordinal);
		foreach (WorkflowFile workflow in WorkflowFile.WorkflowsAndActions())
		{
			foreach ((int line, string reference, string? version) in UsesLines(workflow))
			{
				Match pinned = PinnedReference().Match(reference);
				if (!pinned.Success)
				{
					continue;
				}

				string action = pinned.Groups["action"].Value;
				string sha = pinned.Groups["sha"].Value;
				string where = $"{workflow.RelativePath}:{line}";
				if (CanonicalPins.TryGetValue(action, out (string Sha, string Version) canonical))
				{
					Assert.True(sha == canonical.Sha && version == canonical.Version,
						$"{where} pins {action} to {sha} {version}; the canonical pin shared with CheatEngine.SDK is {canonical.Sha} # {canonical.Version}.");
				}

				if (seen.TryGetValue(action, out (string Sha, string Version, string Where) first))
				{
					Assert.True(first.Sha == sha && first.Version == version,
						$"{where} pins {action} to {sha}, but {first.Where} pins it to {first.Sha}; use one pin everywhere.");
				}
				else
				{
					seen[action] = (sha, version ?? string.Empty, where);
				}
			}
		}
	}

	[Fact]
	public void EveryCheckoutDisablesCredentialPersistence()
	{
		foreach (WorkflowFile workflow in WorkflowFile.WorkflowsAndActions())
		{
			foreach (WorkflowStep step in workflow.Jobs.SelectMany(static job => job.Steps).Concat(workflow.CompositeSteps))
			{
				if (step.UsesAction("actions/checkout"))
				{
					Assert.True(step.With("persist-credentials") == "false",
						$"{workflow.RelativePath} step '{step.Name}' checks out without persist-credentials: false; the token must not stay in .git/config for later steps.");
				}
			}
		}
	}

	[Fact]
	public void JobsThatPackTestOrPublishFetchFullHistory()
	{
		foreach (WorkflowFile workflow in WorkflowFile.Workflows())
		{
			foreach (WorkflowJob job in workflow.Jobs)
			{
				WorkflowStep[] versioned = job.Steps.Where(static step =>
					VersionedDotnetCommand().IsMatch(step.Run)).ToArray();
				// A job that never needs the package version may opt out explicitly with MinVerSkip instead.
				if (versioned.Length == 0 || versioned.All(static step => step.Run.Contains("MinVerSkip=true", StringComparison.Ordinal)))
				{
					continue;
				}

				WorkflowStep checkout = Assert.Single(job.Steps, static step => step.UsesAction("actions/checkout"));
				Assert.True(checkout.With("fetch-depth") == "0",
					$"{workflow.RelativePath} job '{job.Id}' builds or packs without fetch-depth: 0; a shallow clone makes the package version fall back silently.");
			}
		}
	}

	// ---- Artifacts --------------------------------------------------------------------------------------------------------

	[Fact]
	public void EveryUploadedArtifactNameIsReserved()
	{
		foreach (WorkflowFile workflow in WorkflowFile.Workflows())
		{
			HashSet<string> names = new(StringComparer.Ordinal);
			foreach (WorkflowJob job in workflow.Jobs)
			{
				foreach (WorkflowStep step in job.Steps.Where(static step => step.UsesAction("actions/upload-artifact")))
				{
					string? name = step.With("name");
					Assert.True(name is not null, $"{workflow.RelativePath} job '{job.Id}' uploads an artifact without a name.");
					foreach (string expanded in job.ExpandMatrix(name!))
					{
						Assert.DoesNotContain(expanded, RetiredArtifacts);
						Assert.True(ReservedArtifacts.Contains(expanded) || BinlogArtifact().IsMatch(expanded),
							$"{workflow.RelativePath} job '{job.Id}' uploads '{expanded}', which is not a reserved artifact name.");
						Assert.True(names.Add(expanded), $"{workflow.RelativePath} uploads '{expanded}' twice in one run.");
					}
				}
			}
		}
	}

	[Fact]
	public void BinlogsAreUploadedOnlyOnFailureAndNeverFromSondaOrRelease()
	{
		foreach (WorkflowFile workflow in WorkflowFile.Workflows())
		{
			foreach (WorkflowJob job in workflow.Jobs)
			{
				foreach (WorkflowStep step in job.Steps.Where(static step => step.UsesAction("actions/upload-artifact")))
				{
					bool binlogs = (step.With("name") ?? string.Empty).StartsWith("binlogs-", StringComparison.Ordinal) ||
								   (step.With("path") ?? string.Empty).Contains(".binlog", StringComparison.Ordinal);
					if (binlogs)
					{
						Assert.True(Yaml.NormalizeExpression(step.Condition) == "failure()",
							$"{workflow.RelativePath} job '{job.Id}' uploads binary logs without if: failure(); they capture environment variables.");
					}
				}
			}
		}

		foreach (string path in new[] { SondaWorkflow, ReleaseWorkflow }.Where(WorkflowFile.Exists))
		{
			string text = WorkflowFile.Load(path).Text;
			Assert.False(BinaryLog().IsMatch(text),
				$"{path} must not write or upload binary logs: they capture the environment of a credentialed job.");
		}
	}

	private static WorkflowStep TestStep()
	{
		return Assert.Single(WorkflowFile.Load(CiWorkflow).Job("build-test").Steps,
			static step => DotnetTest().IsMatch(step.Run));
	}

	/// <summary>Every value passed to <c>--filter-not-trait</c>, in order; the option may be repeated.</summary>
	private static List<string> TraitExclusions(IReadOnlyList<string> tokens)
	{
		List<string> values = [];
		for (int index = 0; index < tokens.Count - 1; index++)
		{
			if (tokens[index] == "--filter-not-trait")
			{
				values.Add(tokens[index + 1]);
			}
		}

		return values;
	}

	/// <summary>The literal of the <c>$options = @( ... )</c> array the Debug and Release legs both pass to dotnet test.</summary>
	private static string SharedTestOptions(string run)
	{
		Match options = SharedOptionArray().Match(run);
		Assert.True(options.Success, "The Test step no longer declares its shared option array as $options = @( ... ).");
		return options.Groups["body"].Value;
	}

	private static string TokenAfter(IReadOnlyList<string> tokens, string option)
	{
		for (int index = 0; index < tokens.Count - 1; index++)
		{
			if (tokens[index] == option)
			{
				return tokens[index + 1];
			}
		}

		throw new Xunit.Sdk.XunitException($"The command does not pass {option} with a value.");
	}

	private static string[] Triggers(WorkflowFile workflow)
	{
		return Yaml.Get(workflow.Root, "on") switch
		{
			YamlScalarNode scalar => [scalar.Value!],
			YamlSequenceNode sequence => sequence.Children.Select(static item => ((YamlScalarNode) item).Value!).ToArray(),
			YamlMappingNode mapping => Yaml.Keys(mapping).ToArray(),
			_ => []
		};
	}

	/// <summary>True when a script runs dotnet directly or through a repository script that does.</summary>
	private static bool RunsDotnet(string run)
	{
		if (DotnetInvocation().IsMatch(run))
		{
			return true;
		}

		foreach (Match script in EngScript().Matches(run))
		{
			string path = Path.Combine(RepositoryRoot.Path, script.Value);
			if (File.Exists(path) && ScriptDotnetInvocation().IsMatch(File.ReadAllText(path)))
			{
				return true;
			}
		}

		return false;
	}

	private static IEnumerable<(int Line, string Reference, string? Version)> UsesLines(WorkflowFile workflow)
	{
		string[] lines = workflow.Text.Split('\n');
		for (int index = 0; index < lines.Length; index++)
		{
			Match uses = UsesLine().Match(lines[index].TrimEnd('\r'));
			if (uses.Success)
			{
				string? version = uses.Groups["comment"].Success ? uses.Groups["comment"].Value.Trim() : null;
				yield return (index + 1, uses.Groups["reference"].Value, version);
			}
		}
	}

	[GeneratedRegex(@"^\s*(-\s+)?uses:\s*(?<reference>[^\s#]+)\s*(#\s*(?<comment>.*))?$")]
	private static partial Regex UsesLine();

	[GeneratedRegex(@"^(?<action>[A-Za-z0-9-]+/[A-Za-z0-9._-]+)(/[A-Za-z0-9._/-]+)?@(?<sha>[0-9a-f]{40})$")]
	private static partial Regex PinnedReference();

	[GeneratedRegex(@"^v\d+\.\d+\.\d+$")]
	private static partial Regex Version();

	[GeneratedRegex(@"^  [a-z][a-z0-9-]*:\s*$")]
	private static partial Regex RuleEntry();

	/// <summary>Binary logs: binlogs-&lt;job&gt; or binlogs-&lt;job&gt;-&lt;configuration&gt;.</summary>
	[GeneratedRegex("^binlogs-[a-z0-9-]+?(-(Debug|Release))?$")]
	private static partial Regex BinlogArtifact();

	[GeneratedRegex(@"\bdotnet restore\b")]
	private static partial Regex DotnetRestore();

	[GeneratedRegex(@"\bdotnet build\b")]
	private static partial Regex DotnetBuild();

	[GeneratedRegex(@"\bdotnet pack\b")]
	private static partial Regex DotnetPack();

	[GeneratedRegex(@"\bdotnet test\b")]
	private static partial Regex DotnetTest();

	[GeneratedRegex(@"\bdotnet publish\b")]
	private static partial Regex DotnetPublish();

	[GeneratedRegex(@"\bdotnet (build|pack|test|publish)\b")]
	private static partial Regex VersionedDotnetCommand();

	[GeneratedRegex(@"\bdotnet restore CheatEngine\.Client\.slnx --locked-mode\b")]
	private static partial Regex LockedSolutionRestore();

	[GeneratedRegex(@"\bdotnet restore \$target\b")]
	private static partial Regex TargetRestore();

	[GeneratedRegex(@"^(?<value>\d+(\.\d+)?)(?<unit>m|min|s|h)$")]
	private static partial Regex HangDumpDuration();

	[GeneratedRegex(@"(--|-|/)warnaserror\b", RegexOptions.IgnoreCase)]
	private static partial Regex WarnAsErrorSwitch();

	[GeneratedRegex(@"^\d+\.\d+\.\d+$")]
	private static partial Regex ThreePartVersion();

	[GeneratedRegex("^[0-9a-f]{64}$")]
	private static partial Regex Sha256Hex();

	[GeneratedRegex(@"\bvars\.")]
	private static partial Regex RepositoryVariable();

	[GeneratedRegex(@"(-bl\b|-bl:|/bl\b|\.binlog|binlogs-)")]
	private static partial Regex BinaryLog();

	[GeneratedRegex(@"^\s*\$options\s*=\s*@\((?<body>.*?)^\s*\)\s*$", RegexOptions.Multiline | RegexOptions.Singleline,
		1000)]
	private static partial Regex SharedOptionArray();

	[GeneratedRegex(@"(^|[\s;&(])dotnet\s", RegexOptions.Multiline)]
	private static partial Regex DotnetInvocation();

	[GeneratedRegex(@"eng/[\w./-]+\.ps1")]
	private static partial Regex EngScript();

	[GeneratedRegex(@"&\s*dotnet\b|^\s*dotnet\s", RegexOptions.Multiline)]
	private static partial Regex ScriptDotnetInvocation();
}
