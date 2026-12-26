using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text.Json.Nodes;
using System.Xml.Linq;

using CheatEngine.Client.Tests.Infrastructure;

namespace CheatEngine.Client.Tests.Packaging;

/// <summary>Exercises the opt-in doctor with synthetic PE images and configuration, without a host installation.</summary>
public sealed class HostDoctorTests
{
	private const string HostingTargets = "src/CheatEngine.Client.Hosting/buildTransitive/CheatEngine.Client.Hosting.targets";
	private const string HostImage = "cheatengine-x86_64.exe";
	private const string HostConfiguration = "ce.runtimeconfig.json";

	[Theory]
	[InlineData("net11.0", "11.0.0")]
	[InlineData("net10.0", "10.0.0")]
	public async Task ExplicitHostWithJsonCommentsCanBeCheckedWithoutInspectingAnInstalledRuntimeAsync(string target, string version)
	{
		using TemporaryDirectory directory = new("doctor host only");
		string host = directory.CreateDirectory("Host Folder");
		CreateHost(host, target, version);
		string config = Path.Combine(host, HostConfiguration);
		string content = File.ReadAllText(config).Replace("\"runtimeOptions\":", "// host\n\"runtimeOptions\":",
			StringComparison.Ordinal);
		File.WriteAllText(config, "/* profile */" + content);

		DotNetProcessResult result = await RunAsync(directory.Path, target, host);

		Assert.True(result.ExitCode == 0, result.ToString());
		Assert.Contains($"match the {target} profile", result.StandardOutput, StringComparison.Ordinal);
		Assert.Contains("No installed runtimes inspected", result.StandardOutput, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("missing", "CECLIENT019", "cheatengine-x86_64.exe")]
	[InlineData("corrupt", "CECLIENT019", "x64")]
	[InlineData("x86", "CECLIENT019", "x64")]
	[InlineData("no-config", "CECLIENT020", "ce.runtimeconfig.json")]
	[InlineData("malformed", "CECLIENT020", "ce.runtimeconfig.json")]
	[InlineData("net10", "CECLIENT020", "Host selects net10.0")]
	[InlineData("invalid-policy", "CECLIENT020", "rollForward")]
	[InlineData("ambiguous", "CECLIENT020", "runtimeOptions.frameworks")]
	[InlineData("mixed", "CECLIENT020", "Microsoft.NETCore.App")]
	[InlineData("duplicate", "CECLIENT020", "Microsoft.NETCore.App")]
	[InlineData("incomplete", "CECLIENT020", "Microsoft.AspNetCore.App")]
	public async Task HostProblemsReportAnActionableErrorAsync(string failure, string code, string expected)
	{
		using TemporaryDirectory directory = new("doctor-invalid-host");
		string host = directory.CreateDirectory("host");
		CreateHost(host, "net11.0", "11.0.0");
		string config = Path.Combine(host, HostConfiguration);
		string image = Path.Combine(host, HostImage);
		string original = File.ReadAllText(config);
		switch (failure)
		{
			case "missing":
				File.Delete(image);
				break;
			case "corrupt":
				File.WriteAllText(image, "invalid image");
				break;
			case "x86":
				WriteExecutable(image, Machine.I386);
				break;
			case "no-config":
				File.Delete(config);
				break;
			case "malformed":
				File.WriteAllText(config, "{");
				break;
			case "invalid-policy":
				CreateHost(host, "net11.0", "11.0.0", "unknown");
				break;
			case "ambiguous":
				File.WriteAllText(config, original.Replace("\"tfm\":", "\"framework\": {}, \"tfm\":", StringComparison.Ordinal));
				break;
			case "net10":
				CreateHost(host, "net10.0", "10.0.0");
				break;
			case "mixed":
				CreateHost(host, "net11.0", "10.0.0");
				break;
			case "duplicate":
			case "incomplete":
				string replacement = failure == "duplicate" ? "Microsoft.NETCore.App" : "Unrelated.App";
				File.WriteAllText(config, original.Replace("Microsoft.AspNetCore.App", replacement, StringComparison.Ordinal));
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(failure));
		}

		DotNetProcessResult result = await RunAsync(directory.Path, "net11.0", host);

		Assert.True(result.ExitCode != 0, result.ToString());
		Assert.Contains("error " + code, result.StandardOutput, StringComparison.Ordinal);
		Assert.Contains(expected, result.StandardOutput, StringComparison.Ordinal);
		Assert.DoesNotContain("match the net11.0 profile", result.StandardOutput, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("""{"name":"Extra.App"}""", "version")]
	[InlineData("""{"name":"","version":"8.0.0"}""", "name")]
	[InlineData("""{"name":"Extra.App","version":"broken"}""", "version")]
	[InlineData("""{"name":"Extra.App","version":"8.0.0","rollForward":"unknown"}""", "rollForward")]
	public async Task ExtraFrameworksCannotHideMalformedRequirementsAsync(string entry, string expected)
	{
		using TemporaryDirectory directory = new("doctor-extra-framework");
		string host = directory.CreateDirectory("host");
		CreateHost(host, "net11.0", "11.0.0");
		EditOptions(host, options => options["frameworks"]!.AsArray().Add(JsonNode.Parse(entry)));

		DotNetProcessResult result = await RunAsync(directory.Path, "net11.0", host);

		Assert.True(result.ExitCode != 0, result.ToString());
		Assert.Contains("error CECLIENT020", result.StandardOutput, StringComparison.Ordinal);
		Assert.Contains(expected, result.StandardOutput, StringComparison.Ordinal);
		Assert.DoesNotContain("match the net11.0 profile", result.StandardOutput, StringComparison.Ordinal);
	}

	[Fact]
	public async Task ExtraFrameworksAreReportedSeparatelyFromTheThreeSupportedChecksAsync()
	{
		using TemporaryDirectory directory = new("doctor-additional-framework");
		string host = directory.CreateDirectory("host");
		CreateHost(host, "net10.0", "10.0.0");
		EditOptions(host, options => options["frameworks"]!.AsArray().Add(new JsonObject
		{
			["name"] = "Extra.App",
			["version"] = "8.0.0"
		}));

		DotNetProcessResult result = await RunAsync(directory.Path, "net10.0", host);

		Assert.True(result.ExitCode == 0, result.ToString());
		Assert.Contains("Additional shared frameworks", result.StandardOutput, StringComparison.Ordinal);
		Assert.Contains("availability was not checked", result.StandardOutput, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(false, """{"rollForward":"Minor","applyPatches":false}""", "applyPatches")]
	[InlineData(false, """{"rollForward":"Minor","rollForwardOnNoCandidateFx":1}""", "rollForwardOnNoCandidateFx")]
	[InlineData(true, """{"rollForward":"Disable","applyPatches":"no"}""", "applyPatches")]
	[InlineData(true, """{"rollForward":"Minor","rollForwardOnNoCandidateFx":0}""", "rollForwardOnNoCandidateFx")]
	[InlineData(false, """{"applyPatches":"no"}""", "applyPatches")]
	[InlineData(true, """{"rollForwardOnNoCandidateFx":3}""", "rollForwardOnNoCandidateFx")]
	[InlineData(false, """{"rollForwardOnNoCandidateFx":"1"}""", "rollForwardOnNoCandidateFx")]
	public async Task InvalidPolicyValuesAreRejectedAsync(bool perFramework, string policy,
		string expected)
	{
		using TemporaryDirectory directory = new("doctor-policy");
		string host = directory.CreateDirectory("host");
		CreateHost(host, "net11.0", "11.0.0");
		EditOptions(host, options =>
		{
			options.Remove("rollForward");
			JsonObject scope = perFramework ? options["frameworks"]![0]!.AsObject() : options;
			foreach ((string key, JsonNode? value) in JsonNode.Parse(policy)!.AsObject())
			{
				scope[key] = value?.DeepClone();
			}
		});

		DotNetProcessResult result = await RunAsync(directory.Path, "net11.0", host);

		Assert.True(result.ExitCode != 0, result.ToString());
		Assert.Contains("error CECLIENT020", result.StandardOutput, StringComparison.Ordinal);
		Assert.Contains(expected, result.StandardOutput, StringComparison.Ordinal);
		Assert.DoesNotContain("match the net11.0 profile", result.StandardOutput, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(-1, 0, "applyPatches")]
	[InlineData(0, -1, "rollForwardOnNoCandidateFx")]
	[InlineData(0, 1, "applyPatches")]
	[InlineData(1, 0, "rollForwardOnNoCandidateFx")]
	public async Task RollForwardCannotBeMixedWithLegacySettingsAnywhereInTheFileAsync(int modernScope, int legacyScope,
		string legacyKey)
	{
		using TemporaryDirectory directory = new("doctor-mixed-policy");
		string host = directory.CreateDirectory("host");
		CreateHost(host, "net11.0", "11.0.0");
		EditOptions(host, options =>
		{
			JsonObject Scope(int index) => index < 0 ? options : options["frameworks"]![index]!.AsObject();

			options.Remove("rollForward");
			Scope(modernScope)["rollForward"] = "Minor";
			Scope(legacyScope)[legacyKey] = legacyKey == "applyPatches" ? JsonValue.Create(false) : JsonValue.Create(1);
		});

		DotNetProcessResult result = await RunAsync(directory.Path, "net11.0", host);

		Assert.True(result.ExitCode != 0, result.ToString());
		Assert.Contains("error CECLIENT020", result.StandardOutput, StringComparison.Ordinal);
		Assert.Contains(legacyKey, result.StandardOutput, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(true, 0, true)]
	[InlineData(false, 0, false)]
	[InlineData(false, 1, true)]
	[InlineData(false, null, true)]
	public async Task LegacyPatchSettingsStillSelectAnExactOrLaterPatchAsync(bool applyPatches, int? legacyRoll,
		bool matches)
	{
		using TemporaryDirectory directory = new("doctor-legacy-policy");
		string host = directory.CreateDirectory("host");
		CreateHost(host, "net10.0", "10.0.1");
		EditOptions(host, options =>
		{
			options.Remove("rollForward");
			options["applyPatches"] = applyPatches;
			if (legacyRoll.HasValue)
			{
				options["rollForwardOnNoCandidateFx"] = legacyRoll.Value;
			}
			options["frameworks"]![0]!["applyPatches"] = true;
		});
		string runtime = directory.CreateDirectory("dotnet");
		WriteExecutable(Path.Combine(runtime, "dotnet.exe"), Machine.Amd64);
		WriteManifest(runtime, "Microsoft.NETCore.App", "10.0.2");
		WriteManifest(runtime, "Microsoft.WindowsDesktop.App", "10.0.2");
		WriteManifest(runtime, "Microsoft.AspNetCore.App", "10.0.2");

		DotNetProcessResult result = await RunAsync(directory.Path, "net10.0", host, runtime);

		Assert.True(matches ? result.ExitCode == 0 : result.ExitCode != 0, result.ToString());
		if (!matches)
		{
			Assert.Contains("error CECLIENT021", result.StandardOutput, StringComparison.Ordinal);
			Assert.Contains("Microsoft.WindowsDesktop.App", result.StandardOutput, StringComparison.Ordinal);
		}
	}

	[Theory]
	[InlineData("11.0.1", "LatestMinor", true)]
	[InlineData("11.0.2", "LatestMinor", true)]
	[InlineData("11.0.1", "Disable", true)]
	[InlineData("11.0.2", "Disable", false)]
	[InlineData("11.0.2", "DisableForAspNet", false)]
	[InlineData("10.0.1", "LatestMinor", false)]
	[InlineData("11.0.0", "LatestMinor", false)]
	[InlineData("11.0.2-preview", "LatestMinor", false)]
	[InlineData("absent", "LatestMinor", false)]
	[InlineData("x86", "LatestMinor", false)]
	public async Task ExplicitRuntimeRootChecksArchitectureAndAllThreeFrameworksAsync(string installed, string rollForward,
		bool matches)
	{
		using TemporaryDirectory directory = new("doctor-runtime");
		string host = directory.CreateDirectory("host");
		if (rollForward == "DisableForAspNet")
		{
			CreateHost(host, "net11.0", "11.0.1");
			string config = Path.Combine(host, HostConfiguration);
			File.WriteAllText(config, File.ReadAllText(config).Replace("\"Microsoft.AspNetCore.App\",",
				"\"Microsoft.AspNetCore.App\", \"rollForward\": \"Disable\",", StringComparison.Ordinal));
		}
		else
		{
			CreateHost(host, "net11.0", "11.0.1", rollForward);
		}
		string runtime = directory.CreateDirectory("dotnet");
		WriteExecutable(Path.Combine(runtime, "dotnet.exe"), installed == "x86" ? Machine.I386 : Machine.Amd64);
		WriteManifest(runtime, "Microsoft.NETCore.App", "11.0.1");
		WriteManifest(runtime, "Microsoft.WindowsDesktop.App", "11.0.1");
		if (installed != "absent")
		{
			WriteManifest(runtime, "Microsoft.AspNetCore.App", installed == "x86" ? "11.0.1" : installed);
		}

		DotNetProcessResult result = await RunAsync(directory.Path, "net11.0", host, runtime);

		Assert.True(matches ? result.ExitCode == 0 : result.ExitCode != 0, result.ToString());
		if (matches)
		{
			Assert.Contains("all three matching shared framework manifests found", result.StandardOutput, StringComparison.Ordinal);
		}
		else
		{
			Assert.Contains("error CECLIENT021", result.StandardOutput, StringComparison.Ordinal);
			Assert.Contains(installed == "x86" ? "dotnet.exe" : "Microsoft.AspNetCore.App", result.StandardOutput,
				StringComparison.Ordinal);
		}
	}

	[Fact]
	public async Task RuntimeRootAloneCannotSelectAnImplicitHostAsync()
	{
		using TemporaryDirectory directory = new("doctor-no-host");
		DotNetProcessResult result = await RunAsync(directory.Path, "net11.0", "", directory.Path);

		Assert.True(result.ExitCode != 0, result.ToString());
		Assert.Contains("error CECLIENT019", result.StandardOutput, StringComparison.Ordinal);
		Assert.Contains("CheatEngineClientHostDirectory", result.StandardOutput, StringComparison.Ordinal);
	}

	internal static void CreateHost(string folder, string target, string version, string rollForward = "LatestMinor")
	{
		WriteExecutable(Path.Combine(folder, HostImage), Machine.Amd64);
		File.WriteAllText(Path.Combine(folder, HostConfiguration), $$"""
			{
			  "runtimeOptions": {
			    "tfm": "{{target}}",
			    "rollForward": "{{rollForward}}",
			    "frameworks": [
			      { "name": "Microsoft.NETCore.App", "version": "{{version}}" },
			      { "name": "Microsoft.WindowsDesktop.App", "version": "{{version}}" },
			      { "name": "Microsoft.AspNetCore.App", "version": "{{version}}" }
			    ]
			  }
			}
			""");
	}

	private static void EditOptions(string host, Action<JsonObject> edit)
	{
		string path = Path.Combine(host, HostConfiguration);
		JsonNode config = JsonNode.Parse(File.ReadAllText(path))!;
		edit(config["runtimeOptions"]!.AsObject());
		File.WriteAllText(path, config.ToJsonString());
	}

	private static void WriteManifest(string root, string name, string version)
	{
		string folder = Path.Combine(root, "shared", name, version);
		Directory.CreateDirectory(folder);
		File.WriteAllText(Path.Combine(folder, name + ".deps.json"), "{}");
	}

	private static void WriteExecutable(string path, Machine machine)
	{
		MetadataBuilder metadata = new();
		metadata.AddModule(0, metadata.GetOrAddString("Fixture.exe"), metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
		metadata.AddAssembly(metadata.GetOrAddString("Fixture"), new Version(1, 0), default, default,
			(AssemblyFlags) 0, AssemblyHashAlgorithm.None);
		metadata.AddTypeDefinition(TypeAttributes.NotPublic, default, metadata.GetOrAddString("<Module>"),
			default, MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
		ManagedPEBuilder pe = new(new PEHeaderBuilder(machine: machine, imageCharacteristics: Characteristics.ExecutableImage),
			new MetadataRootBuilder(metadata), new BlobBuilder());
		BlobBuilder image = new();
		pe.Serialize(image);
		File.WriteAllBytes(path, image.ToArray());
	}

	private static Task<DotNetProcessResult> RunAsync(string directory, string target, string host, string root = "")
	{
		string project = Path.Combine(directory, "Doctor.proj");
		new XDocument(new XElement("Project",
			new XElement("PropertyGroup",
				new XElement("TargetFramework", target),
				new XElement("CheatEngineClientHostDirectory", host),
				new XElement("CheatEngineClientDotNetRoot", root)),
			new XElement("Import", new XAttribute("Project", RepositoryLayout.Combine(HostingTargets))))).Save(project);
		return DotNetProcess.RunAsync(directory, "msbuild", project, "-t:_CheckCheatEngineClientHost",
			"-nologo", "-nodeReuse:false", "-verbosity:minimal");
	}
}
