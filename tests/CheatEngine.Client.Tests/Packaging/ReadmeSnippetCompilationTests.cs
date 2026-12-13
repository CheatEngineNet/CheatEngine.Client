using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

using CheatEngine.Client.Tests.Infrastructure;

namespace CheatEngine.Client.Tests.Packaging;

/// <summary>
///     Every <c>csharp</c> block of the README that each packed package publishes on nuget.org, and of the repository
///     README, compiles against the packed Client. The blocks of one README form one plugin project, as a plugin author
///     would copy them: the documented references (CheatEngine.Client, CheatEngine.SDK and
///     Microsoft.Extensions.Configuration.Json), the template's <c>Nullable</c> and <c>ImplicitUsings</c> settings,
///     and warnings as errors. A README that declares a <c>[CheatEnginePlugin]</c> type also runs the Hosting plugin
///     profile checks. A <c>csharp nocompile</c> block is skipped only with its written reason
///     (<see cref="ReadmeCodeBlocks" />). Every <c>PackageReference</c> a README writes names the version this
///     project compiles against: the SDK pin, the framework-specific Microsoft.Extensions.Configuration.Json version
///     from the packed template, and the <c>X.Y.Z</c> placeholder for CheatEngine.Client, which the reader replaces.
/// </summary>
[Collection(PackageConsumptionSmokeSerialGroup.Name)]
[Trait("Category", "PackageConsumption")]
public sealed partial class ReadmeSnippetCompilationTests(PackagedClientFeedFixture fixture)
{
	/// <summary>The theory value that names the repository README instead of a package.</summary>
	private const string RepositoryReadme = "README.md";
	private const string DeveloperGuide = "CLIENT-GUIDE.md";

	private const string TemplateProjectEntry = "content/CheatEngine.Plugin/CheatEngine.Plugin.csproj";
	private const string ConfigurationJsonPackageId = "Microsoft.Extensions.Configuration.Json";
	private const string Net10Condition = "'$(TargetFramework)' == 'net10.0'";
	private const string PluginAttribute = "[CheatEnginePlugin(";

	/// <summary>The placeholder a README writes for the CheatEngine.Client version the reader installs.</summary>
	private const string ClientVersionPlaceholder = "X.Y.Z";

	private const int RegexTimeoutMilliseconds = 1000;

	/// <summary>Every packed package and both repository guides.</summary>
	public static TheoryData<string> Readmes => [.. PackagedClientFeedFixture.PackageIds, RepositoryReadme, DeveloperGuide];

	[Theory]
	[MemberData(nameof(Readmes))]
	public async Task EveryCSharpBlockCompilesAgainstThePackedClientAsync(string readme)
	{
		fixture.RequirePackages();
		ReadmeCodeBlockSet parsed = ReadmeCodeBlocks.Parse(ReadReadme(readme));
		Assert.True(parsed.Problems.Count == 0,
			$"The {readme} README breaks the code block rules:{Environment.NewLine}" +
			string.Join(Environment.NewLine, parsed.Problems));

		ReadmeCodeBlock[] compiled = [.. parsed.Blocks.Where(static block => !block.NoCompile)];
		int[] skipped = [.. parsed.Blocks.Where(static block => block.NoCompile).Select(static block => block.Line)];
		// The test runner targets .NET 10 on both SDKs. Use the SDK pin that selected the package build.
		using JsonDocument pin = JsonDocument.Parse(File.ReadAllText(RepositoryLayout.Combine("global.json")));
		Version sdk = Version.Parse(pin.RootElement.GetProperty("sdk").GetProperty("version").GetString()!);
		string framework = sdk.Major == 10 ? "net10.0" : "net11.0";
		PackagedClientFeedFixture.Evidence(nameof(EveryCSharpBlockCompilesAgainstThePackedClientAsync),
			$"readme={readme} framework={framework} compiled={string.Join(',', compiled.Select(static block => block.Line))} " +
			$"nocompile={string.Join(',', skipped)}");
		if (compiled.Length == 0)
		{
			return;
		}

		string directory = fixture.CreateDirectory($"readme-snippets-{readme.Replace('.', '-')}");
		string project = Path.Combine(directory, "Readme.Snippets.csproj");
		bool declaresPlugin =
			compiled.Any(static block => block.Code.Contains(PluginAttribute, StringComparison.Ordinal));
		await File.WriteAllTextAsync(project, CreateProject(declaresPlugin, framework), new UTF8Encoding(false),
			TestContext.Current.CancellationToken);
		foreach (ReadmeCodeBlock block in compiled)
		{
			// The file name carries the README line of the block, so a compiler error points to the snippet.
			string file = Path.Combine(directory, $"README.L{block.Line:0000}.cs");
			await File.WriteAllTextAsync(file, block.Code, new UTF8Encoding(false),
				TestContext.Current.CancellationToken);
		}

		DotNetProcessResult restore = await fixture.RunAsync(directory, "restore", project, "--configfile",
			fixture.NuGetConfiguration, "--packages", fixture.PackageCache);
		Assert.True(restore.ExitCode == 0, restore.ToString());
		DotNetProcessResult build = await fixture.RunAsync(directory, "build", project, "--configuration", "Release",
			"--no-restore", "-p:UseSharedCompilation=false");

		Assert.True(build.ExitCode == 0,
			$"A C# block of the {readme} README does not compile for {framework}:{Environment.NewLine}{build}");
	}

	[Fact]
	public void TheUmbrellaReadmeShowsACompiledPlugin()
	{
		fixture.RequirePackages();
		ReadmeCodeBlockSet parsed = ReadmeCodeBlocks.Parse(ReadReadme(PackagedClientFeedFixture.ClientPackageId));

		Assert.Contains(parsed.Blocks,
			static block => !block.NoCompile && block.Code.Contains(PluginAttribute, StringComparison.Ordinal));
	}

	[Theory]
	[MemberData(nameof(Readmes))]
	public void EveryDocumentedPackageReferenceNamesTheCompiledVersion(string readme)
	{
		fixture.RequirePackages();
		Dictionary<string, string> expected = ExpectedReferenceVersions();
		List<DocumentedReference> references = DocumentedReferences(ReadReadme(readme));
		PackagedClientFeedFixture.Evidence(nameof(EveryDocumentedPackageReferenceNamesTheCompiledVersion),
			$"readme={readme} references=" +
			string.Join(',', references.Select(static reference => $"{reference.Id}@{reference.Version}")));
		List<string> offenders = [];
		bool hasConfigurationJson = false;
		foreach (DocumentedReference reference in references)
		{
			if (!expected.TryGetValue(reference.Id, out string? version))
			{
				offenders.Add($"line {reference.Line}: {reference.Id} is not a reference of the documented plugin " +
							  $"project ({string.Join(", ", expected.Keys)})");
				continue;
			}

			if (reference.IsUpdate)
			{
				if (!hasConfigurationJson || reference.Id != ConfigurationJsonPackageId || reference.Condition != Net10Condition)
				{
					offenders.Add($"line {reference.Line}: only the .NET 10 configuration override may update a prior reference.");
					continue;
				}

				version = PackedTemplateVersion("Update");
			}
			else if (reference.Id == ConfigurationJsonPackageId)
			{
				hasConfigurationJson = true;
			}

			if (!string.Equals(reference.Version, version, StringComparison.Ordinal))
			{
				offenders.Add($"line {reference.Line}: {reference.Id} Version=\"{reference.Version ?? "<none>"}\", " +
							  $"expected \"{version}\"");
			}
		}

		Assert.True(offenders.Count == 0,
			$"A PackageReference of the {readme} README does not name the version its snippets compile against:" +
			Environment.NewLine + string.Join(Environment.NewLine, offenders));
	}

	[Fact]
	public void TheUmbrellaReadmeDocumentsEveryPluginProjectReference()
	{
		fixture.RequirePackages();
		string[] documented =
		[
			.. DocumentedReferences(ReadReadme(PackagedClientFeedFixture.ClientPackageId))
				.Select(static reference => reference.Id).Distinct(StringComparer.OrdinalIgnoreCase)
				.Order(StringComparer.Ordinal)
		];

		Assert.Equal(ExpectedReferenceVersions().Keys.Order(StringComparer.Ordinal), documented);
	}

	/// <summary>The <c>PackageReference</c> elements that a README writes, with their 1-based lines.</summary>
	private static List<DocumentedReference> DocumentedReferences(string markdown)
	{
		List<DocumentedReference> references = [];
		foreach (Match element in PackageReferenceElement().Matches(markdown))
		{
			Dictionary<string, string> attributes = new(StringComparer.Ordinal);
			foreach (Match attribute in XmlAttribute().Matches(element.Groups["attributes"].Value))
			{
				attributes[attribute.Groups["name"].Value] = attribute.Groups["value"].Value;
			}

			int line = markdown.AsSpan(0, element.Index).Count('\n') + 1;
			bool isUpdate = attributes.TryGetValue("Update", out string? update);
			references.Add(new DocumentedReference(update ?? attributes.GetValueOrDefault("Include", string.Empty),
				attributes.GetValueOrDefault("Version"), line, isUpdate, attributes.GetValueOrDefault("Condition")));
		}

		return references;
	}

	/// <summary>The version each reference of the documented plugin project must name, by package id.</summary>
	private Dictionary<string, string> ExpectedReferenceVersions()
	{
		return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
		{
			[PackagedClientFeedFixture.ClientPackageId] = ClientVersionPlaceholder,
			[PackagedClientFeedFixture.SdkPackageId] = fixture.SdkVersion,
			[ConfigurationJsonPackageId] = PackedTemplateVersion("Include")
		};
	}

	/// <summary>The packed template's default configuration package version or its .NET 10 override.</summary>
	private string PackedTemplateVersion(string operation)
	{
		XElement reference = Assert.Single(PackedTemplate().Descendants("PackageReference"),
			item => (string?) item.Attribute(operation) == ConfigurationJsonPackageId);
		Assert.Equal(operation == "Update" ? Net10Condition : null, (string?) reference.Attribute("Condition"));
		return (string?) reference.Attribute("Version")
			   ?? throw new InvalidOperationException($"The packed template does not version {ConfigurationJsonPackageId}.");
	}

	private XDocument PackedTemplate()
	{
		return XDocument.Parse(fixture.Package(PackagedClientFeedFixture.TemplatePackageId).EntryText(TemplateProjectEntry));
	}

	private string ReadReadme(string readme)
	{
		return readme is RepositoryReadme or DeveloperGuide
			? File.ReadAllText(RepositoryLayout.Combine(readme))
			: fixture.Package(readme).EntryText("README.md");
	}

	/// <summary>The plugin project the READMEs document, with the packed versions.</summary>
	private string CreateProject(bool declaresPlugin, string framework)
	{
		// Use the template's actual MSBuild conditions for the language and dependency versions.
		XDocument template = PackedTemplate();
		string language = string.Join(Environment.NewLine, template.Descendants("LangVersion"));
		string configurationJson = string.Join(Environment.NewLine, template.Descendants("PackageReference")
			.Where(static reference => (string?) reference.Attribute("Include") == ConfigurationJsonPackageId ||
									   (string?) reference.Attribute("Update") == ConfigurationJsonPackageId));
		string pluginProject = declaresPlugin ? "true" : "false";
		const string clientId = PackagedClientFeedFixture.ClientPackageId;
		const string sdkId = PackagedClientFeedFixture.SdkPackageId;
		return $"""
		        <Project Sdk="Microsoft.NET.Sdk">
		          <PropertyGroup>
		            <TargetFramework>{framework}</TargetFramework>
		            {language}
		            <Nullable>enable</Nullable>
		            <ImplicitUsings>enable</ImplicitUsings>
		            <PlatformTarget>x64</PlatformTarget>
		            <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
		            <CheatEngineClientPluginProject>{pluginProject}</CheatEngineClientPluginProject>
		            <RestorePackagesWithLockFile>false</RestorePackagesWithLockFile>
		          </PropertyGroup>
		          <ItemGroup>
		            <PackageReference Include="{clientId}" Version="{fixture.ClientVersion}" />
		            <PackageReference Include="{sdkId}" Version="{fixture.SdkVersion}" />
		            {configurationJson}
		          </ItemGroup>
		        </Project>
		        """;
	}

	/// <summary>A <c>PackageReference</c> start or empty element, whatever the order of its attributes.</summary>
	[GeneratedRegex(@"<PackageReference\b(?<attributes>[^>]*)>", RegexOptions.CultureInvariant,
		RegexTimeoutMilliseconds)]
	private static partial Regex PackageReferenceElement();

	[GeneratedRegex(@"\b(?<name>[A-Za-z]+)\s*=\s*""(?<value>[^""]*)""", RegexOptions.CultureInvariant,
		RegexTimeoutMilliseconds)]
	private static partial Regex XmlAttribute();

	/// <summary>One <c>PackageReference</c> that a README writes.</summary>
	/// <param name="Id">Its <c>Include</c> or <c>Update</c> attribute.</param>
	/// <param name="Version">Its <c>Version</c> attribute, or <see langword="null" /> without one.</param>
	/// <param name="Line">The 1-based README line of the element.</param>
	/// <param name="IsUpdate">Whether this overrides a preceding reference.</param>
	/// <param name="Condition">The condition that scopes this reference to a framework, if any.</param>
	private sealed record DocumentedReference(string Id, string? Version, int Line, bool IsUpdate, string? Condition);
}
