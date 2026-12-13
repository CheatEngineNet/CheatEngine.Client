using System.Text.Json.Nodes;
using System.Xml.Linq;

using CheatEngine.Client.Tests.Infrastructure;

namespace CheatEngine.Client.Tests.Packaging;

/// <summary>
/// Verifies the evaluated build graph used by normal Client development. These checks do not restore or compile: they
/// prove the source-submodule and production-package modes remain intentionally separate.
/// </summary>
public sealed class SdkSourceBuildTests
{
	private const string HostingProject = "src/CheatEngine.Client.Hosting/CheatEngine.Client.Hosting.csproj";

	[Theory]
	[InlineData("Debug")]
	[InlineData("Release")]
	public async Task TransitiveSdkReferencesKeepTheSameBuildConfigurationAsync(string configuration)
	{
		using TemporaryDirectory directory = new("sdk-transitive-configuration");
		string project = Path.Combine(directory.Path, "Probe.proj");
		XDocument document = new(new XElement("Project",
			new XElement("PropertyGroup", new XElement("CheatEngineSdkSourceMode", "true"),
				new XElement("Configuration", configuration)),
			new XElement("Import", new XAttribute("Project", RepositoryLayout.Combine("Directory.Build.targets"))),
			new XElement("Target", new XAttribute("Name", "IncludeTransitiveProjectReferences"),
				new XElement("ItemGroup",
					new XElement("ProjectReference", new XAttribute("Include", "CheatEngine.SDK.Lua.Interop.csproj"),
						new XElement("AdditionalProperties", "Existing=preserved")),
					new XElement("ProjectReference", new XAttribute("Include", "Other.csproj"))))));
		document.Save(project);

		DotNetProcessResult result = await DotNetProcess.RunAsync(RepositoryLayout.Root,
			"msbuild", project, "-target:IncludeTransitiveProjectReferences", "-getItem:ProjectReference",
			"-nologo", "-nodeReuse:false", "-verbosity:quiet");

		Assert.True(result.ExitCode == 0, result.ToString());
		JsonArray references = JsonNode.Parse(result.StandardOutput)!["Items"]!["ProjectReference"]!.AsArray();
		Assert.Equal(2, references.Count);
		JsonNode sdk = references[0]!;
		Assert.Equal("Platform=AnyCPU", sdk["SetPlatform"]!.GetValue<string>());
		Assert.Equal($"Configuration={configuration}", sdk["SetConfiguration"]!.GetValue<string>());
		Assert.Equal("Existing=preserved;ShouldUnsetParentConfigurationAndPlatform=false",
			sdk["AdditionalProperties"]!.GetValue<string>());
		Assert.Null(references[1]!["AdditionalProperties"]);
	}

	[Fact]
	public async Task StandaloneBuildUsesPinnedSubmoduleAndSeparateSourceLockAsync()
	{
		JsonObject evaluation = await EvaluateHostingAsync("-p:CheatEngineImportSourceSettings=false");

		Assert.Equal("true", Property(evaluation, "CheatEngineSdkSourceMode"));
		Assert.Equal(RepositoryLayout.Combine("externals/CheatEngine.SDK"),
			Path.TrimEndingDirectorySeparator(Path.GetFullPath(Property(evaluation, "CheatEngineSdkSourceRoot"))));
		string directory = Property(evaluation, "NETCoreSdkVersion") == "11.0.101" ? "eng/locks/net11/source" : "eng/locks/source";
		Assert.Equal(RepositoryLayout.Combine($"{directory}/CheatEngine.Client.Hosting.lock.json"),
			Path.GetFullPath(Property(evaluation, "NuGetLockFilePath")));
		AssertHasProjectReference(evaluation, "CheatEngine.SDK.Engine");
		AssertHasProjectReference(evaluation, "CheatEngine.SDK.Hosting");
		Assert.DoesNotContain("CheatEngine.SDK", PackageReferences(evaluation), StringComparer.OrdinalIgnoreCase);
		// Equal effective defaults with different global properties schedule duplicate SDK nodes and race on outputs.
		Assert.All(evaluation["Items"]!["ProjectReference"]!.AsArray(), reference =>
			Assert.Equal("Platform=AnyCPU", reference!["SetPlatform"]!.GetValue<string>()));
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task SourcePackagingIsRefusedWhileProductionPackagingRemainsAvailableAsync(bool sourceMode)
	{
		DotNetProcessResult result = await DotNetProcess.RunAsync(RepositoryLayout.Root,
			"msbuild", RepositoryLayout.Combine(HostingProject), "-t:CheatEngineClientRefuseSourceDependencyPackage",
			"-nologo", "-nodeReuse:false", "-verbosity:minimal", "-p:CheatEngineImportSourceSettings=false",
			$"-p:CheatEngineSdkSourceMode={sourceMode.ToString().ToLowerInvariant()}");

		if (sourceMode)
		{
			Assert.NotEqual(0, result.ExitCode);
			Assert.Contains("error CHEATENGINECLIENT9051", result.StandardOutput, StringComparison.Ordinal);
		}
		else
		{
			Assert.True(result.ExitCode == 0, result.ToString());
		}
	}

	[Theory]
	[InlineData("libs")]
	[InlineData("src")]
	[InlineData("both")]
	public async Task SdkSourceRootResolvesBothRuntimeLayoutsAsync(string layout)
	{
		using TemporaryDirectory directory = new("sdk-source-layout");
		foreach (string name in (string[]) ["CheatEngine.SDK.Engine", "CheatEngine.SDK.Hosting"])
		{
			string folder = Path.Combine(directory.Path, layout == "both" ? "libs" : layout, name);
			Directory.CreateDirectory(folder);
			await File.WriteAllTextAsync(Path.Combine(folder, $"{name}.csproj"), "<Project />", TestContext.Current.CancellationToken);
		}

		if (layout == "both")
		{
			foreach (string name in (string[]) ["CheatEngine.SDK.Engine", "CheatEngine.SDK.Hosting"])
			{
				string folder = Path.Combine(directory.Path, "src", name);
				Directory.CreateDirectory(folder);
				await File.WriteAllTextAsync(Path.Combine(folder, $"{name}.csproj"), "<Project />", TestContext.Current.CancellationToken);
			}
			layout = "src";
		}
		JsonObject evaluation = await EvaluateHostingAsync("-p:CheatEngineImportSourceSettings=false",
			$"-p:CheatEngineSdkSourceRoot={directory.Path}");
		foreach (string name in (string[]) ["CheatEngine.SDK.Engine", "CheatEngine.SDK.Hosting"])
		{
			Assert.Contains(Path.Combine(directory.Path, layout, name, $"{name}.csproj"), ProjectReferences(evaluation));
		}
	}

	[Fact]
	public async Task ExplicitSdkSourceRootOverridesThePinnedSubmoduleAsync()
	{
		using TemporaryDirectory directory = new("sdk-source-root-override");
		JsonObject evaluation = await EvaluateHostingAsync("-p:CheatEngineImportSourceSettings=false",
			$"-p:CheatEngineSdkSourceRoot={directory.Path}");

		Assert.Equal("true", Property(evaluation, "CheatEngineSdkSourceMode"));
		Assert.Equal(directory.Path, Path.TrimEndingDirectorySeparator(Property(evaluation, "CheatEngineSdkSourceRoot")));
		AssertHasProjectReference(evaluation, "CheatEngine.SDK.Engine");
		AssertHasProjectReference(evaluation, "CheatEngine.SDK.Hosting");
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task WorkspaceSourceLockOverrideIsPreservedUnlessTheSdkHasItsOwnDirectoryAsync(bool separate)
	{
		using TemporaryDirectory directory = new("workspace-locks");
		string sdk11 = Path.Combine(directory.Path, "net11");
		List<string> properties =
		[
			"-p:CheatEngineImportSourceSettings=false",
			$"-p:CheatEngineSourceLockFileDirectory={directory.Path}"
		];
		if (separate)
		{
			properties.Add($"-p:CheatEngineSdk11SourceLockFileDirectory={sdk11}");
		}

		JsonObject evaluation = await EvaluateHostingAsync([.. properties]);
		string expected = separate && Property(evaluation, "NETCoreSdkVersion") == "11.0.101" ? sdk11 : directory.Path;
		Assert.Equal(Path.Combine(expected, "CheatEngine.Client.Hosting.lock.json"),
			Path.GetFullPath(Property(evaluation, "NuGetLockFilePath")));
	}

	[Fact]
	public async Task ProductionPackageModeUsesSdkPackageAndCommittedLockLocationAsync()
	{
		JsonObject evaluation = await EvaluateHostingAsync("-p:CheatEngineImportSourceSettings=false",
			"-p:CheatEngineSdkSourceMode=false");

		Assert.Equal("false", Property(evaluation, "CheatEngineSdkSourceMode"));
		if (Property(evaluation, "NETCoreSdkVersion") == "11.0.101")
		{
			Assert.Equal(RepositoryLayout.Combine("eng/locks/net11/packages/CheatEngine.Client.Hosting.lock.json"),
				Path.GetFullPath(Property(evaluation, "NuGetLockFilePath")));
		}
		else
		{
			Assert.Equal(string.Empty, Property(evaluation, "NuGetLockFilePath"));
		}
		Assert.DoesNotContain(ProjectReferences(evaluation), reference =>
			Path.GetFileNameWithoutExtension(reference) is "CheatEngine.SDK.Engine" or "CheatEngine.SDK.Hosting");
		Assert.Contains("CheatEngine.SDK", PackageReferences(evaluation), StringComparer.OrdinalIgnoreCase);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task SdkCandidateLockAndConsumedIdentityStayOutOfProductionAsync(bool production)
	{
		using TemporaryDirectory directory = new("sdk-candidate-lock");
		JsonObject evaluation = await EvaluateProjectAsync("src/CheatEngine.Client.Core/CheatEngine.Client.Core.csproj",
			"-p:CheatEngineSdkSourceMode=false", $"-p:PRODUCTION_PACKAGES={production}",
			$"-p:CheatEngineClientCandidateLockDirectory={directory.Path}");
		string identityLock = Property(evaluation, "_CheatEngineClientSdkLockFile");
		string restoreLock = Property(evaluation, "NuGetLockFilePath");
		bool sdk11 = Property(evaluation, "NETCoreSdkVersion") == "11.0.101";
		if (!production && sdk11)
		{
			string expected = Path.Combine(directory.Path, "CheatEngine.Client.Core.lock.json");
			Assert.Equal(expected, Path.GetFullPath(identityLock));
			Assert.Equal(expected, Path.GetFullPath(restoreLock));
			return;
		}

		Assert.Equal(RepositoryLayout.Combine("src/CheatEngine.Client.Core/packages.lock.json"), Path.GetFullPath(identityLock));
		if (sdk11)
		{
			Assert.Equal(RepositoryLayout.Combine("eng/locks/net11/packages/CheatEngine.Client.Core.lock.json"),
				Path.GetFullPath(restoreLock));
		}
		else
		{
			Assert.Empty(restoreLock);
		}
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task CoexistenceCandidateKeepsItsLockSeparateFromThePinnedPackageAsync(bool candidate)
	{
		const string name = "CheatEngine.Client.LivePlugin.Coexistence.PluginA";
		string project = $"tests/CheatEngine.Client.LivePlugin.Coexistence/PluginA/{name}.csproj";
		List<string> properties = ["-p:CheatEngineImportSourceSettings=false", "-p:CheatEngineSdkSourceMode=false"];
		if (candidate)
		{
			properties.Add("-p:CoexistenceSdkPackageVersion=0.0.0-test");
		}
		JsonObject evaluation = await EvaluateProjectAsync(project, [.. properties]);

		string path = Property(evaluation, "NuGetLockFilePath");
		if (candidate)
		{
			string intermediate = Property(evaluation, "MSBuildProjectExtensionsPath");
			Assert.Equal(Path.Combine(intermediate, "coexistence-candidate.packages.lock.json"), Path.GetFullPath(path));
		}
		else if (Property(evaluation, "NETCoreSdkVersion") == "11.0.101")
		{
			Assert.Equal(RepositoryLayout.Combine($"eng/locks/net11/packages/{name}.lock.json"), Path.GetFullPath(path));
		}
		else
		{
			Assert.Empty(path);
		}
	}

	[Fact]
	public async Task MissingSdkSubmoduleReportsRecoveryCommandAsync()
	{
		using TemporaryDirectory directory = new("sdk-source-root-missing");
		DotNetProcessResult result = await DotNetProcess.RunAsync(RepositoryLayout.Root,
			"msbuild", RepositoryLayout.Combine(HostingProject), "-t:CheatEngineClientValidateSdkSourceRoot", "-nologo",
			"-nodeReuse:false", "-verbosity:minimal", "-p:CheatEngineImportSourceSettings=false", "-p:CheatEngineSdkSourceMode=true",
			$"-p:CheatEngineSdkSourceRoot={directory.Path}");

		Assert.True(result.ExitCode != 0, result.ToString());
		Assert.Contains("error CHEATENGINECLIENT9051", result.StandardOutput, StringComparison.Ordinal);
		Assert.Contains("git submodule update --init --recursive", result.StandardOutput, StringComparison.Ordinal);
	}

	[Fact]
	public void SourceLocksDoNotResolveCheatEngineSdkFromNuGet()
	{
		string sourceLockDirectory = RepositoryLayout.Combine("eng/locks/source");
		string[] lockFiles = Directory.GetFiles(sourceLockDirectory, "*.lock.json");

		Assert.NotEmpty(lockFiles);
		foreach (string lockFile in lockFiles)
		{
			JsonObject lockFileRoot = Assert.IsType<JsonObject>(JsonNode.Parse(File.ReadAllText(lockFile)));
			JsonObject frameworks = Assert.IsType<JsonObject>(lockFileRoot["dependencies"]);
			foreach (JsonNode? frameworkDependencies in frameworks.Select(entry => entry.Value))
			{
				JsonObject dependencies = Assert.IsType<JsonObject>(frameworkDependencies);
				Assert.DoesNotContain(dependencies, dependency =>
					string.Equals(dependency.Key, "CheatEngine.SDK", StringComparison.OrdinalIgnoreCase));
			}
		}
	}

	private static Task<JsonObject> EvaluateHostingAsync(params string[] properties)
	{
		return EvaluateProjectAsync(HostingProject, properties);
	}

	private static async Task<JsonObject> EvaluateProjectAsync(string project, params string[] properties)
	{
		List<string> arguments =
		[
			"msbuild", RepositoryLayout.Combine(project),
			"-getProperty:NETCoreSdkVersion,CheatEngineSdkSourceMode,CheatEngineSdkSourceRoot,NuGetLockFilePath,MSBuildProjectExtensionsPath,_CheatEngineClientSdkLockFile",
			"-getItem:ProjectReference,PackageReference", "-nologo", "-nodeReuse:false", "-verbosity:quiet"
		];
		arguments.AddRange(properties);
		// Exercise defaults independently of the production workflow's environment-level override.
		DotNetProcessResult result = await DotNetProcess.RunAsync(RepositoryLayout.Root,
			new Dictionary<string, string>(StringComparer.Ordinal) { ["CheatEngineSdkSourceMode"] = string.Empty }, [.. arguments]);
		Assert.True(result.ExitCode == 0, result.ToString());

		return Assert.IsType<JsonObject>(JsonNode.Parse(result.StandardOutput));
	}

	private static string Property(JsonObject evaluation, string name)
	{
		return evaluation["Properties"]?[name]?.GetValue<string>() ?? string.Empty;
	}

	private static string[] ProjectReferences(JsonObject evaluation)
	{
		return evaluation["Items"]?["ProjectReference"]?.AsArray()
			.Select(item => item?["FullPath"]?.GetValue<string>() ?? string.Empty)
			.ToArray() ?? [];
	}

	private static string[] PackageReferences(JsonObject evaluation)
	{
		return Items(evaluation, "PackageReference");
	}

	private static string[] Items(JsonObject evaluation, string name)
	{
		return evaluation["Items"]?[name]?.AsArray()
			.Select(item => item?["Identity"]?.GetValue<string>() ?? string.Empty)
			.ToArray() ?? [];
	}

	private static void AssertHasProjectReference(JsonObject evaluation, string expectedProjectName)
	{
		Assert.Contains(ProjectReferences(evaluation), reference =>
			string.Equals(Path.GetFileNameWithoutExtension(reference), expectedProjectName, StringComparison.Ordinal));
	}
}
