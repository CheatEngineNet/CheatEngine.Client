using System.Text.Json;
using System.Text.RegularExpressions;

using CheatEngine.Client.Repository.Tests.Infrastructure;

namespace CheatEngine.Client.Repository.Tests.Packaging;

/// <summary>Versions that ship inside or alongside the packages come from one declaration each.</summary>
public sealed partial class PackageVersioningTests
{
	private const string GeneratorProject =
		"src/CheatEngine.Client.SourceGenerators.Lua/CheatEngine.Client.SourceGenerators.Lua.csproj";

	private const string TemplateManifest =
		"src/CheatEngine.Client.Templates/content/CheatEngine.Plugin/.template.config/template.json";

	private const string TemplateProject = "src/CheatEngine.Client.Templates/content/CheatEngine.Plugin/CheatEngine.Plugin.csproj";
	private const string Net10Condition = "'$(TargetFramework)' == 'net10.0'";

	private static readonly string[] RoslynPackages = ["Microsoft.CodeAnalysis.CSharp", "Microsoft.CodeAnalysis.Analyzers"];

	[Fact]
	public void RoslynPinsEqualTheDeclaredComponentFloor()
	{
		string floor = BuildProperty("CheatEngineClientRoslynComponentFloor");
		XDocument generator = LoadXml(GeneratorProject);
		List<string> offenders = [];
		foreach (string package in RoslynPackages)
		{
			string? pinned = CentralVersion(package);
			if (pinned != floor)
			{
				offenders.Add($"Directory.Packages.props pins {package} '{pinned}', expected the floor '{floor}'");
			}

			if (!generator.Descendants("PackageReference").Any(reference => (string?) reference.Attribute("Include") == package
																		  && (string?) reference.Attribute("PrivateAssets") == "all"))
			{
				offenders.Add($"{GeneratorProject} must reference {package} with PrivateAssets=\"all\"");
			}
		}

		Assert.True(offenders.Count == 0,
			$"The Lua generator packed in CheatEngine.Client.Hosting must be compiled against the declared Roslyn floor (CHEATENGINECLIENT9020):{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
	}

	[Fact]
	public void TemplateSdkConstraintDoesNotExceedTheRepositorySdk()
	{
		using JsonDocument globalJson = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot.Path, "global.json")));
		using JsonDocument template = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot.Path, TemplateManifest)));
		Version repositorySdk = Version.Parse(globalJson.RootElement.GetProperty("sdk").GetProperty("version").GetString()!);

		List<Version> lowerBounds = [];
		foreach (JsonProperty constraint in template.RootElement.GetProperty("constraints").EnumerateObject())
		{
			if (constraint.Value.GetProperty("type").GetString() == "sdk-version")
			{
				Match range = LowerBound().Match(constraint.Value.GetProperty("args").GetString()!);
				Assert.True(range.Success, $"The sdk-version constraint '{constraint.Name}' must have an inclusive lower bound.");
				lowerBounds.Add(Version.Parse(range.Groups["version"].Value));
			}
		}

		Version lowerBound = Assert.Single(lowerBounds);
		Assert.True(lowerBound <= repositorySdk,
			$"The template requires .NET SDK {lowerBound}, above the SDK the repository builds and tests with ({repositorySdk}).");
	}

	[Fact]
	public void MinVerIsConfiguredOnceForEveryPackage()
	{
		string[] versionProperties = ["Version", "VersionPrefix", "VersionSuffix", "PackageVersion", "AssemblyVersion", "FileVersion"];
		List<string> offenders = [];
		foreach (string pattern in (string[]) ["*.csproj", "*.props", "*.targets"])
		{
			foreach (string file in RepositoryRoot.EnumerateSourceFiles(pattern))
			{
				if (file is "Directory.Build.props" or "Directory.Build.targets" or "Directory.Packages.props")
				{
					continue;
				}

				foreach (XElement property in LoadXml(file).Descendants().Where(static element => element.Parent?.Name.LocalName == "PropertyGroup"))
				{
					string name = property.Name.LocalName;
					if (Array.IndexOf(versionProperties, name) >= 0 || name.StartsWith("MinVer", StringComparison.Ordinal))
					{
						offenders.Add($"{file} sets {name}");
					}
				}
			}
		}

		XElement[] minVer = LoadXml("Directory.Packages.props").Descendants("GlobalPackageReference")
			.Where(static reference => (string?) reference.Attribute("Include") == "MinVer").ToArray();

		Assert.True(offenders.Count == 0,
			$"The seven packages share the MinVer version configured in Directory.Build.props (CHEATENGINECLIENT9019):{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
		Assert.True(minVer.Length == 1, "Directory.Packages.props must declare MinVer once, as a GlobalPackageReference.");
		Assert.Equal("v", BuildProperty("MinVerTagPrefix"));
		Assert.Matches(@"^\d+\.\d+$", BuildProperty("MinVerMinimumMajorMinor"));
		Assert.Equal("$(MinVerMinimumMajorMinor).0", BuildProperty("VersionPrefix"));
	}

	[Fact]
	public void TemplateProjectDefaultsMatchTheCentralVersions()
	{
		const string configurationJson = "Microsoft.Extensions.Configuration.Json";
		XDocument template = LoadXml(TemplateProject);
		XDocument central = LoadXml("Directory.Packages.props");
		Dictionary<string, string?> expected = new(StringComparer.Ordinal)
		{
			["CheatEngine.Client"] = BuildProperty("MinVerMinimumMajorMinor") + ".0",
			["CheatEngine.SDK"] = SdkPin.Version,
			[configurationJson] = Assert.Single(central.Descendants("ClientExtensions11Version")).Value.Trim()
		};

		List<string> offenders = [];
		foreach ((string package, string? version) in expected)
		{
			XElement[] references = template.Descendants("PackageReference")
				.Where(reference => (string?) reference.Attribute("Include") == package).ToArray();
			string? declared = references.Length == 1 ? (string?) references[0].Attribute("Version") : null;
			if (declared != version)
			{
				offenders.Add($"{package}: {references.Length} reference(s), version '{declared}', expected one reference with '{version}'");
			}
		}

		Assert.True(offenders.Count == 0,
			$"{TemplateProject} keeps readable defaults equal to the MinVer floor, the SDK pin and the central versions; the pack stamps the exact versions (CHEATENGINECLIENT9018):{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");

		// MSBuild applies Update only to items already included. The template must work outside the repository.
		XElement[] allReferences = template.Descendants("PackageReference").ToArray();
		Assert.Equal(4, allReferences.Length);
		XElement include = Assert.Single(allReferences, reference => (string?) reference.Attribute("Include") == configurationJson);
		Assert.Null(include.Attribute("Condition"));
		XElement update = Assert.Single(include.ElementsAfterSelf("PackageReference"),
			reference => (string?) reference.Attribute("Update") == configurationJson);
		Assert.Equal(Net10Condition, (string?) update.Attribute("Condition"));
		Assert.Equal(Assert.Single(central.Descendants("ClientExtensions10Version")).Value.Trim(), (string?) update.Attribute("Version"));
	}

	[Fact]
	public void TemplateDefaultsToCSharp15AndUsesCSharp14ForNet10()
	{
		XDocument template = LoadXml(TemplateProject);
		Assert.Equal("net11.0", Assert.Single(template.Descendants("TargetFramework")).Value);
		Assert.Collection(template.Descendants("LangVersion"),
			version =>
			{
				Assert.Null(version.Attribute("Condition"));
				Assert.Equal("15.0", version.Value);
			},
			version =>
			{
				Assert.Equal(Net10Condition, (string?) version.Attribute("Condition"));
				Assert.Equal("14.0", version.Value);
			});
	}

	internal static XDocument LoadXml(string repositoryRelativePath)
	{
		return XDocument.Load(Path.Combine(RepositoryRoot.Path, repositoryRelativePath));
	}

	internal static string BuildProperty(string name)
	{
		XElement element = Assert.Single(LoadXml("Directory.Build.props").Descendants(name));
		return element.Value.Trim();
	}

	/// <summary>
	/// A property of <c>Directory.Build.props</c> as MSBuild evaluates it when nothing else defines it: every
	/// <c>$(Name)</c> reference to an unconditional property defined earlier in the same file is expanded at definition
	/// time, as MSBuild does. Fails when a reference stays unexpanded, so a caller never compares against expression text.
	/// </summary>
	internal static string EvaluatedBuildProperty(string name)
	{
		Dictionary<string, string> values = new(StringComparer.OrdinalIgnoreCase);
		IEnumerable<XElement> properties = LoadXml("Directory.Build.props").Root!.Elements("PropertyGroup")
			.Where(static group => group.Attribute("Condition") is null)
			.SelectMany(static group => group.Elements())
			.Where(static property => property.Attribute("Condition") is null);
		foreach (XElement property in properties)
		{
			values[property.Name.LocalName] = PropertyReference().Replace(property.Value.Trim(),
				reference => values.TryGetValue(reference.Groups["name"].Value, out string? value) ? value : reference.Value);
		}

		Assert.True(values.TryGetValue(name, out string? evaluated), $"Directory.Build.props defines no unconditional {name}.");
		Assert.False(evaluated.Contains("$(", StringComparison.Ordinal),
			$"Directory.Build.props defines {name} as '{evaluated}', which references a property the file does not define unconditionally before it.");
		return evaluated;
	}

	internal static string? CentralVersion(string packageId)
	{
		XElement? element = LoadXml("Directory.Packages.props").Descendants("PackageVersion")
			.SingleOrDefault(version => (string?) version.Attribute("Include") == packageId);
		return (string?) element?.Attribute("Version");
	}

	[GeneratedRegex(@"^\[(?<version>\d+\.\d+\.\d+),", RegexOptions.CultureInvariant, 1000)]
	private static partial Regex LowerBound();

	[GeneratedRegex(@"\$\((?<name>[A-Za-z_][A-Za-z0-9_.-]*)\)", RegexOptions.CultureInvariant, 1000)]
	private static partial Regex PropertyReference();
}
