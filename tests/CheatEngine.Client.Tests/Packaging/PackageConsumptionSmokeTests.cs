using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

using CheatEngine.Client.Tests.Infrastructure;

namespace CheatEngine.Client.Tests.Packaging;

/// <summary>
/// Proves the packages plugin authors consume, not the workspace (audit Q40 at C0-C2, A21-10, A04-09, A04-10): the exact
/// package directory of the CI Release leg, consumed from a clean folder with an isolated NuGet cache and package source
/// mapping, restored, built, deployed, and instantiated as a template. These are fixture-level (C2) results; a Cheat
/// Engine host run of Q40 is a separate qualification.
/// </summary>
[Collection(PackageConsumptionSmokeSerialGroup.Name)]
[Trait("Category", "PackageConsumption")]
[Trait("Qualification", "Q40")]
public sealed partial class PackageConsumptionSmokeTests(PackagedClientFeedFixture fixture)
{
	private const string RepositoryUrl = "https://github.com/CheatEngineNet/CheatEngine.Client";
	private const string SbomEntry = "_manifest/spdx_2.2/manifest.spdx.json";
	private const string TemplateProjectEntry = "content/CheatEngine.Plugin/CheatEngine.Plugin.csproj";
	private const string GeneratorEntry = "analyzers/dotnet/cs/CheatEngine.Client.SourceGenerators.Lua.dll";
	private const int RegexTimeoutMilliseconds = 1000;
	private static readonly Guid SourceLinkKind = new("CC110556-A091-4D38-9FEC-25AB9A351A6A");

	/// <summary>The observed <c>exclude</c> attribute of each direct CheatEngine.SDK dependency, frozen.</summary>
	private static readonly Dictionary<string, string> SdkDependencyExclude = new(StringComparer.Ordinal)
	{
		["CheatEngine.Client.Abstractions"] = "Build,Native,Analyzers,BuildTransitive",
		["CheatEngine.Client.Core"] = "Build,Analyzers",
		["CheatEngine.Client.Hosting"] = "Build,Native,Analyzers,BuildTransitive"
	};

	/// <summary>The Client packages each package depends on, in ordinal order, frozen: the edges of the delivery graph.</summary>
	private static readonly Dictionary<string, string[]> InterClientDependencies = new(StringComparer.Ordinal)
	{
		["CheatEngine.Client"] = ["CheatEngine.Client.Fluent", "CheatEngine.Client.Hosting"],
		["CheatEngine.Client.Abstractions"] = [],
		["CheatEngine.Client.Core"] = ["CheatEngine.Client.Abstractions"],
		["CheatEngine.Client.Extensions.DependencyInjection"] = ["CheatEngine.Client.Abstractions", "CheatEngine.Client.Core"],
		["CheatEngine.Client.Fluent"] = ["CheatEngine.Client.Abstractions"],
		["CheatEngine.Client.Hosting"] = ["CheatEngine.Client.Extensions.DependencyInjection"],
		["CheatEngine.Client.Templates"] = []
	};

	[Fact]
	public void SevenPackagesAndFiveSymbolPackagesAreProduced()
	{
		fixture.RequirePackages();
		string[] packages = fixture.Archives.Where(static archive => !archive.IsSymbolPackage).Select(static archive => archive.Id).Order(StringComparer.Ordinal).ToArray();
		string[] symbols = fixture.Archives.Where(static archive => archive.IsSymbolPackage).Select(static archive => archive.Id).Order(StringComparer.Ordinal).ToArray();
		string[] others = Directory.GetFiles(fixture.PackageSource)
			.Where(static file => !file.EndsWith(".nupkg", StringComparison.OrdinalIgnoreCase) && !file.EndsWith(".snupkg", StringComparison.OrdinalIgnoreCase))
			.ToArray();

		Assert.Equal(PackagedClientFeedFixture.PackageIds.Order(StringComparer.Ordinal), packages);
		Assert.Equal(PackagedClientFeedFixture.SymbolPackageIds.Order(StringComparer.Ordinal), symbols);
		Assert.Empty(others);
		foreach (PackageArchive symbol in fixture.Archives.Where(static archive => archive.IsSymbolPackage))
		{
			Assert.Contains(symbol.EntryNames, static entry => entry.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase));
		}

		foreach (PackageArchive archive in fixture.Archives)
		{
			PackagedClientFeedFixture.Evidence(nameof(SevenPackagesAndFiveSymbolPackagesAreProduced), $"file={archive.FileName} sha256={archive.Sha256}");
		}
	}

	[Fact]
	public void EveryClientPackageSharesOneVersion()
	{
		fixture.RequirePackages();
		foreach (PackageArchive archive in fixture.Archives)
		{
			Assert.Equal(fixture.ClientVersion, archive.Version);
			string extension = archive.IsSymbolPackage ? "snupkg" : "nupkg";
			Assert.Equal($"{archive.Id}.{archive.Version}.{extension}", archive.FileName, ignoreCase: true);
		}

		PackagedClientFeedFixture.Evidence(nameof(EveryClientPackageSharesOneVersion), $"version={fixture.ClientVersion}");
	}

	[Fact]
	public void SdkFacingPackagesDeclareThePinnedSdkRange()
	{
		fixture.RequirePackages();
		string range = $"[{SdkPin.Version},{SdkPin.UpperBound})";
		foreach (string id in PackagedClientFeedFixture.PackageIds)
		{
			PackageDependency[] sdk = fixture.Package(id).Dependencies.Where(static dependency => dependency.Id == PackagedClientFeedFixture.SdkPackageId).ToArray();
			if (!SdkDependencyExclude.TryGetValue(id, out string? exclude))
			{
				Assert.True(sdk.Length == 0, $"{id} must not depend on {PackagedClientFeedFixture.SdkPackageId} directly.");
				continue;
			}

			Assert.Equal(PackageFrameworks(), sdk.Select(static dependency => dependency.Framework).Order(StringComparer.Ordinal));
			foreach (PackageDependency dependency in sdk)
			{
				Assert.Equal(range, dependency.Version.Replace(" ", string.Empty, StringComparison.Ordinal));
				Assert.Equal(exclude, dependency.Exclude);
				PackagedClientFeedFixture.Evidence(nameof(SdkFacingPackagesDeclareThePinnedSdkRange), $"package={id} framework={dependency.Framework} sdk={dependency.Version} exclude={dependency.Exclude}");
			}
		}
	}

	[Fact]
	public void InterClientDependenciesRequireTheExactCoPackedVersion()
	{
		// A bare version in a nuspec is a minimum; DI and Hosting use Core and DI internals, so every edge is exact.
		fixture.RequirePackages();
		string exact = $"[{fixture.ClientVersion}]";
		foreach (string id in PackagedClientFeedFixture.PackageIds)
		{
			PackageDependency[] client = fixture.Package(id).Dependencies
				.Where(static dependency => dependency.Id.StartsWith(PackagedClientFeedFixture.ClientPackageId, StringComparison.Ordinal))
				.ToArray();

			string[] frameworks = PackageFrameworks();
			Assert.Equal(InterClientDependencies[id].Length * frameworks.Length, client.Length);
			foreach (string framework in frameworks)
			{
				Assert.Equal(InterClientDependencies[id], client.Where(dependency => dependency.Framework == framework)
					.Select(static dependency => dependency.Id).Order(StringComparer.Ordinal));
			}
			foreach (PackageDependency dependency in client)
			{
				Assert.True(dependency.Version == exact,
					$"{id} depends on {dependency.Id} '{dependency.Version}', expected exactly the co-packed '{exact}'.");
				PackagedClientFeedFixture.Evidence(nameof(InterClientDependenciesRequireTheExactCoPackedVersion), $"package={id} dependency={dependency.Id} version={dependency.Version}");
			}
		}
	}

	[Fact]
	public void HostingPackageShipsOnlyTheGeneratorAssemblyAsAnalyzer()
	{
		fixture.RequirePackages();
		string[] analyzers = fixture.Package(PackagedClientFeedFixture.HostingPackageId).EntryNames
			.Where(static entry => entry.StartsWith("analyzers/", StringComparison.Ordinal)).ToArray();

		string[] expected = [GeneratorEntry];

		Assert.Equal(expected, analyzers);
		foreach (PackageArchive archive in fixture.Archives)
		{
			Assert.DoesNotContain(archive.EntryNames, static entry => Path.GetFileName(entry).StartsWith("Microsoft.CodeAnalysis", StringComparison.OrdinalIgnoreCase));
		}
	}

	[Fact]
	public void EachRuntimeAssemblyShipsMatchingXmlDocumentation()
	{
		fixture.RequirePackages();
		foreach (string id in PackagedClientFeedFixture.SymbolPackageIds)
		{
			PackageArchive package = fixture.Package(id);
			foreach (string framework in PackageFrameworks())
			{
				string path = $"lib/{framework}/{id}";
				Assert.Contains($"{path}.dll", package.EntryNames, StringComparer.Ordinal);
				XDocument docs = XDocument.Parse(package.EntryText($"{path}.xml"));
				Assert.Equal(id, docs.Root?.Element("assembly")?.Element("name")?.Value);
				Assert.NotEmpty(docs.Descendants("member"));
				Assert.DoesNotContain(docs.Descendants().Attributes("cref"),
					static reference => reference.Value.StartsWith("!:", StringComparison.Ordinal));
			}
		}
	}

	[Fact]
	public void PackedAssembliesCarryTheMajorMinorAssemblyVersion()
	{
		fixture.RequirePackages();
		string[] parts = fixture.ClientVersion.Split('-')[0].Split('.');
		Version expected = parts[0] == "0" ? new Version(0, int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture), 0, 0) : new Version(int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture), 0, 0, 0);
		int assemblies = 0;
		foreach (PackageArchive archive in fixture.Archives.Where(static archive => !archive.IsSymbolPackage))
		{
			foreach (string entry in archive.EntryNames.Where(static entry => entry.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)))
			{
				assemblies++;
				using PEReader reader = new(new MemoryStream(archive.Entry(entry)));
				Version version = reader.GetMetadataReader().GetAssemblyDefinition().Version;
				Assert.True(version == expected, $"{archive.Id}/{entry} has AssemblyVersion {version}, expected {expected}.");
			}
		}

		// Five runtime assemblies per target and one shared Lua generator.
		Assert.Equal((5 * PackageFrameworks().Length) + 1, assemblies);
	}

	private static string[] PackageFrameworks()
	{
		using JsonDocument pin = JsonDocument.Parse(File.ReadAllText(RepositoryLayout.Combine("global.json")));
		return pin.RootElement.GetProperty("sdk").GetProperty("version").GetString() == "10.0.405"
			? ["net10.0"]
			: ["net10.0", "net11.0"];
	}

	[Fact]
	public void PackedReadmesContainNoRelativeLinks()
	{
		fixture.RequirePackages();
		List<string> offenders = [];
		foreach (PackageArchive archive in fixture.Archives.Where(static archive => !archive.IsSymbolPackage))
		{
			Assert.Equal("README.md", archive.MetadataValue("readme"));
			string readme = archive.EntryText("README.md");
			foreach (Match link in LinkTarget().Matches(StripCode(readme)))
			{
				string target = link.Groups["target"].Value;
				if (!target.StartsWith("https://", StringComparison.Ordinal))
				{
					offenders.Add($"{archive.Id}: {target}");
				}
			}
		}

		Assert.True(offenders.Count == 0,
			$"nuget.org cannot resolve relative links in a packed README:{System.Environment.NewLine}{string.Join(System.Environment.NewLine, offenders)}");
	}

	[Fact]
	public void EveryPackageNamesTheRepositoryCommitAndLicense()
	{
		fixture.RequirePackages();
		HashSet<string> commits = new(StringComparer.Ordinal);
		HashSet<string> descriptions = new(StringComparer.Ordinal);
		foreach (PackageArchive archive in fixture.Archives.Where(static archive => !archive.IsSymbolPackage))
		{
			XElement repository = Assert.IsType<XElement>(archive.MetadataElement("repository"));
			XElement license = Assert.IsType<XElement>(archive.MetadataElement("license"));
			string commit = (string?) repository.Attribute("commit") ?? string.Empty;

			Assert.Equal("git", (string?) repository.Attribute("type"));
			Assert.Equal(RepositoryUrl, (string?) repository.Attribute("url"));
			Assert.Matches("^[0-9a-f]{40}$", commit);
			Assert.Equal("expression", (string?) license.Attribute("type"));
			Assert.Equal("MIT", license.Value);
			Assert.Equal(RepositoryUrl, archive.MetadataValue("projectUrl"));
			Assert.Equal($"{RepositoryUrl}/blob/main/CHANGELOG.md", archive.MetadataValue("releaseNotes"));
			Assert.StartsWith("Copyright (c) ", archive.MetadataValue("copyright"), StringComparison.Ordinal);
			Assert.True(descriptions.Add(archive.MetadataValue("description") ?? string.Empty), $"{archive.Id} repeats another package's description.");
			Assert.True(archive.Contains("README.md"), $"{archive.Id} has no README.md at the package root.");
			commits.Add(commit);
		}

		string single = Assert.Single(commits);
		PackagedClientFeedFixture.Evidence(nameof(EveryPackageNamesTheRepositoryCommitAndLicense), $"commit={single}");
	}

	[Fact]
	public void SymbolPackagesCarrySourceLinkToTheRepositoryCommit()
	{
		fixture.RequirePackages();
		string commit = (string) fixture.Package(PackagedClientFeedFixture.ClientPackageId).MetadataElement("repository")!.Attribute("commit")!;
		string expectedPrefix = $"https://raw.githubusercontent.com/CheatEngineNet/CheatEngine.Client/{commit}/";
		foreach (PackageArchive symbol in fixture.Archives.Where(static archive => archive.IsSymbolPackage))
		{
			foreach (string pdb in symbol.EntryNames.Where(static entry => entry.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)))
			{
				using MetadataReaderProvider provider = MetadataReaderProvider.FromPortablePdbStream(new MemoryStream(symbol.Entry(pdb)));
				MetadataReader reader = provider.GetMetadataReader();
				string? sourceLink = null;
				foreach (CustomDebugInformationHandle handle in reader.GetCustomDebugInformation(EntityHandle.ModuleDefinition))
				{
					CustomDebugInformation information = reader.GetCustomDebugInformation(handle);
					if (reader.GetGuid(information.Kind) == SourceLinkKind)
					{
						sourceLink = Encoding.UTF8.GetString(reader.GetBlobBytes(information.Value));
					}
				}

				Assert.True(sourceLink is not null, $"{symbol.Id}/{pdb} has no Source Link information.");
				using JsonDocument documents = JsonDocument.Parse(sourceLink!);
				// A checked-out SDK submodule adds a Source Link mapping even in package mode. The packaged PDB must
				// still contain Client documents only; the extra mapping describes no source shipped by this package.
				foreach (DocumentHandle documentHandle in reader.Documents)
				{
					string document = reader.GetString(reader.GetDocument(documentHandle).Name);
					Assert.DoesNotContain("/externals/CheatEngine.SDK/", document.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);
				}
				foreach (JsonProperty mapping in documents.RootElement.GetProperty("documents").EnumerateObject())
				{
					if (mapping.Name.Replace('\\', '/').Contains("/externals/CheatEngine.SDK/", StringComparison.OrdinalIgnoreCase))
					{
						Assert.StartsWith("https://raw.githubusercontent.com/CheatEngineNet/CheatEngine.SDK/", mapping.Value.GetString(), StringComparison.Ordinal);
					}
					else
					{
						Assert.StartsWith(expectedPrefix, mapping.Value.GetString(), StringComparison.Ordinal);
					}
				}
			}
		}
	}

	[Fact]
	public void EveryPackageEmbedsAnSpdxSbomDescribingItsOwnIdentity()
	{
		fixture.RequirePackages();
		foreach (PackageArchive archive in fixture.Archives.Where(static archive => !archive.IsSymbolPackage))
		{
			using JsonDocument sbom = JsonDocument.Parse(archive.Entry(SbomEntry));
			JsonElement root = sbom.RootElement;
			Assert.Equal("SPDX-2.2", root.GetProperty("spdxVersion").GetString());
			JsonElement described = Assert.Single(root.GetProperty("packages").EnumerateArray(),
				static package => package.GetProperty("SPDXID").GetString() == "SPDXRef-RootPackage");
			Assert.Equal(archive.Id, described.GetProperty("name").GetString());
			Assert.Equal(archive.Version, described.GetProperty("versionInfo").GetString());
			Assert.StartsWith($"{RepositoryUrl}/{archive.Id}/{archive.Version}/", root.GetProperty("documentNamespace").GetString(), StringComparison.Ordinal);

			Dictionary<string, string> files = new(StringComparer.Ordinal);
			foreach (JsonElement file in root.GetProperty("files").EnumerateArray())
			{
				string sha256 = file.GetProperty("checksums").EnumerateArray()
					.Single(static checksum => checksum.GetProperty("algorithm").GetString() == "SHA256").GetProperty("checksumValue").GetString()!;
				files[file.GetProperty("fileName").GetString()!.TrimStart('.', '/')] = sha256;
			}

			foreach (string entry in archive.EntryNames.Where(static entry => entry.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)))
			{
				Assert.True(files.TryGetValue(entry, out string? recorded), $"The SBOM of {archive.Id} does not list {entry}.");
				Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(archive.Entry(entry))), recorded, ignoreCase: true);
			}

			PackagedClientFeedFixture.Evidence(nameof(EveryPackageEmbedsAnSpdxSbomDescribingItsOwnIdentity),
				$"package={archive.Id} sbomSha256={Convert.ToHexStringLower(SHA256.HashData(archive.Entry(SbomEntry)))} files={files.Count}");
		}
	}

	[Fact]
	public void PackedTemplateReferencesTheCoPackedClientAndThePinnedSdk()
	{
		fixture.RequirePackages();
		XDocument project = XDocument.Parse(fixture.Package(PackagedClientFeedFixture.TemplatePackageId).EntryText(TemplateProjectEntry));

		Assert.Equal(fixture.ClientVersion, PackageReferenceVersion(project, PackagedClientFeedFixture.ClientPackageId));
		Assert.Equal(SdkPin.Version, PackageReferenceVersion(project, PackagedClientFeedFixture.SdkPackageId));
		Assert.Single(fixture.Package(PackagedClientFeedFixture.TemplatePackageId).EntryNames, static entry => entry.EndsWith(".csproj", StringComparison.Ordinal));
	}

	[Fact]
	public void PackedTemplateProjectDiffersFromTheRepositoryTemplateOnlyByStampedVersions()
	{
		fixture.RequirePackages();
		string packed = fixture.Package(PackagedClientFeedFixture.TemplatePackageId).EntryText(TemplateProjectEntry);
		string repository = File.ReadAllText(RepositoryLayout.Combine($"src/CheatEngine.Client.Templates/{TemplateProjectEntry}"));

		Assert.Equal(4, PackageReferenceVersionAttribute().Count(packed));
		Assert.Equal(PackageReferenceVersionAttribute().Replace(repository, "${prefix}*${suffix}"),
			PackageReferenceVersionAttribute().Replace(packed, "${prefix}*${suffix}"));
	}

	[Fact]
	public async Task TemplatePackageInstallsListsAndUninstallsAsync()
	{
		fixture.RequirePackages();
		string home = fixture.CreateDirectory("template-lifecycle");
		Dictionary<string, string> isolatedHome = new(StringComparer.Ordinal)
		{
			["DOTNET_CLI_HOME"] = Path.Combine(home, "cli-home"),
			["DOTNET_NEW_HOME"] = Path.Combine(home, "template-engine")
		};
		string package = fixture.Package(PackagedClientFeedFixture.TemplatePackageId).Path;

		DotNetProcessResult install = await fixture.RunAsync(home, isolatedHome, "new", "install", package);
		DotNetProcessResult list = await fixture.RunAsync(home, isolatedHome, "new", "list", "ceplugin");
		DotNetProcessResult installed = await fixture.RunAsync(home, isolatedHome, "new", "uninstall");
		DotNetProcessResult uninstall = await fixture.RunAsync(home, isolatedHome, "new", "uninstall", PackagedClientFeedFixture.TemplatePackageId);
		DotNetProcessResult remaining = await fixture.RunAsync(home, isolatedHome, "new", "uninstall");

		Assert.True(install.ExitCode == 0, install.ToString());
		Assert.True(list.ExitCode == 0 && list.StandardOutput.Contains("ceplugin", StringComparison.Ordinal), list.ToString());
		Assert.Contains(PackagedClientFeedFixture.TemplatePackageId, installed.StandardOutput, StringComparison.Ordinal);
		Assert.Contains(fixture.ClientVersion, installed.StandardOutput, StringComparison.Ordinal);
		Assert.True(uninstall.ExitCode == 0, uninstall.ToString());
		Assert.DoesNotContain(PackagedClientFeedFixture.TemplatePackageId, remaining.StandardOutput, StringComparison.Ordinal);
	}

	[Fact]
	public void IsolatedConsumerResolvesClientPackagesOnlyFromTheLocalFeed()
	{
		fixture.RequireConsumer();
		string feed = Path.TrimEndingDirectorySeparator(Path.GetFullPath(fixture.PackageSource));
		string[] clientFolders = Directory.GetDirectories(fixture.PackageCache, "cheatengine.client*");
		Assert.Equal(6, clientFolders.Length);
		foreach (string folder in clientFolders)
		{
			string version = Assert.Single(Directory.GetDirectories(folder));
			Assert.Equal(fixture.ClientVersion, Path.GetFileName(version), ignoreCase: true);
			using JsonDocument metadata = JsonDocument.Parse(File.ReadAllText(Path.Combine(version, ".nupkg.metadata")));
			string source = Path.TrimEndingDirectorySeparator(metadata.RootElement.GetProperty("source").GetString()!);
			Assert.True(string.Equals(source, feed, StringComparison.OrdinalIgnoreCase),
				$"{Path.GetFileName(folder)} was restored from '{source}', not from the local package directory '{feed}'.");
		}

		string sdkFolder = Path.Combine(fixture.PackageCache, "cheatengine.sdk", fixture.SdkVersion.ToLowerInvariant());
		using JsonDocument sdkMetadata = JsonDocument.Parse(File.ReadAllText(Path.Combine(sdkFolder, ".nupkg.metadata")));
		string contentHash = sdkMetadata.RootElement.GetProperty("contentHash").GetString()!;
		if (fixture.UsesPinnedSdk)
		{
			Assert.Equal("https://api.nuget.org/v3/index.json", sdkMetadata.RootElement.GetProperty("source").GetString());
			Assert.Equal(fixture.ConsumedSdk.GetProperty("contentHashSha512").GetString(), contentHash);
		}
		else
		{
			string candidate = Assert.IsType<string>(fixture.CandidateDirectory);
			Assert.Equal(Path.TrimEndingDirectorySeparator(candidate),
				Path.TrimEndingDirectorySeparator(sdkMetadata.RootElement.GetProperty("source").GetString()!),
				ignoreCase: true);
			using FileStream package = File.OpenRead(Assert.Single(Directory.GetFiles(candidate, "*.nupkg")));
			Assert.Equal(Convert.ToBase64String(SHA512.HashData(package)), contentHash);
		}

		PackagedClientFeedFixture.Evidence(nameof(IsolatedConsumerResolvesClientPackagesOnlyFromTheLocalFeed),
			$"sdk={fixture.SdkVersion} sdkSource={sdkMetadata.RootElement.GetProperty("source").GetString()} sdkContentHashSha512={contentHash}");
	}

	[Fact]
	public void IsolatedConsumerDeploysTheCompleteClosureWithThePackagedBridge()
	{
		fixture.RequireConsumer();
		string bridge = PackagedBridgeSha256();
		string[] required =
		[
			$"{PackagedClientFeedFixture.ConsumerName}.dll", $"{PackagedClientFeedFixture.ConsumerName}.deps.json",
			$"{PackagedClientFeedFixture.ConsumerName}.runtimeconfig.json", PackagedClientFeedFixture.BridgeFileName,
			.. PackagedClientFeedFixture.ClientAssemblies
		];
		foreach (string directory in (string[]) [fixture.ConsumerOutput, fixture.DeploymentDirectory])
		{
			foreach (string asset in required)
			{
				Assert.True(File.Exists(Path.Combine(directory, asset)), $"'{directory}' is missing '{asset}'.");
			}

			Assert.Equal(bridge, FileSha256(Path.Combine(directory, PackagedClientFeedFixture.BridgeFileName)));
		}

		if (fixture.UsesPinnedSdk)
		{
			Assert.Equal(fixture.ConsumedSdk.GetProperty("nativeBridge").GetProperty("sha256").GetString(), bridge);
		}

		PackagedClientFeedFixture.Evidence(nameof(IsolatedConsumerDeploysTheCompleteClosureWithThePackagedBridge), $"bridgeSha256={bridge}");
	}

	[Fact]
	public void IsolatedConsumerDepsJsonRecordsPackagesWithoutWorkspacePaths()
	{
		fixture.RequireConsumer();
		string depsPath = Path.Combine(fixture.ConsumerOutput, $"{PackagedClientFeedFixture.ConsumerName}.deps.json");
		string runtimeConfigPath = Path.Combine(fixture.ConsumerOutput, $"{PackagedClientFeedFixture.ConsumerName}.runtimeconfig.json");
		string depsText = File.ReadAllText(depsPath);
		using JsonDocument deps = JsonDocument.Parse(depsText);
		JsonElement libraries = deps.RootElement.GetProperty("libraries");

		JsonElement sdk = libraries.GetProperty($"{PackagedClientFeedFixture.SdkPackageId}/{fixture.SdkVersion}");
		Assert.Equal("package", sdk.GetProperty("type").GetString());
		foreach (string id in PackagedClientFeedFixture.PackageIds.Where(static id => id != PackagedClientFeedFixture.TemplatePackageId))
		{
			Assert.Equal("package", libraries.GetProperty($"{id}/{fixture.ClientVersion}").GetProperty("type").GetString());
		}

		// Measured, not assumed (audit A21-02): the deps.json library entry carries the NuGet content hash NuGet recorded
		// in .nupkg.metadata, the value a lock file holds, not the SHA-512 of the repository-signed file
		// (<id>.<version>.nupkg.sha512). A deployed plugin can therefore be tied to the Client tuple's consumedSdk.
		string versionFolder = Path.Combine(fixture.PackageCache, "cheatengine.sdk", fixture.SdkVersion.ToLowerInvariant());
		using JsonDocument metadata = JsonDocument.Parse(File.ReadAllText(Path.Combine(versionFolder, ".nupkg.metadata")));
		string contentHash = metadata.RootElement.GetProperty("contentHash").GetString()!;
		string signedSha512 = File.ReadAllText(Path.Combine(versionFolder, $"cheatengine.sdk.{fixture.SdkVersion.ToLowerInvariant()}.nupkg.sha512")).Trim();
		Assert.Equal($"sha512-{contentHash}", sdk.GetProperty("sha512").GetString());
		if (fixture.UsesPinnedSdk)
		{
			Assert.Equal(fixture.ConsumedSdk.GetProperty("contentHashSha512").GetString(), contentHash);
			Assert.Equal(fixture.ConsumedSdk.GetProperty("nugetOrgSignedSha512").GetString(), signedSha512);
			Assert.NotEqual(contentHash, signedSha512);
		}

		foreach (string text in (string[]) [depsText, File.ReadAllText(runtimeConfigPath)])
		{
			foreach (string workspace in WorkspaceSpellings())
			{
				Assert.DoesNotContain(workspace, text, StringComparison.OrdinalIgnoreCase);
			}
		}

		PackagedClientFeedFixture.Evidence(nameof(IsolatedConsumerDepsJsonRecordsPackagesWithoutWorkspacePaths),
			$"depsSha256={FileSha256(depsPath)} sdkLibrarySha512=sha512-{contentHash} (the NuGet content hash of the lock, not the signed-file SHA-512 {signedSha512})");
	}

	[Fact]
	public void InstantiatedTemplateReferencesTheSdkDirectly()
	{
		fixture.RequireTemplate();
		XDocument project = XDocument.Load(Path.Combine(fixture.TemplateDirectory, $"{PackagedClientFeedFixture.ConsumerName}.csproj"));

		Assert.Equal(fixture.ClientVersion, PackageReferenceVersion(project, PackagedClientFeedFixture.ClientPackageId));
		Assert.Equal(SdkPin.Version, PackageReferenceVersion(project, PackagedClientFeedFixture.SdkPackageId));
		Assert.Equal("true", project.Descendants("CheatEngineClientPluginProject").Single().Value);
	}

	[Fact]
	public void InstantiatedTemplateBuildsTheCompleteDeploymentClosure()
	{
		fixture.RequireTemplate();
		string[] required =
		[
			$"{PackagedClientFeedFixture.ConsumerName}.dll", $"{PackagedClientFeedFixture.ConsumerName}.deps.json",
			$"{PackagedClientFeedFixture.ConsumerName}.runtimeconfig.json", PackagedClientFeedFixture.BridgeFileName,
			.. PackagedClientFeedFixture.ClientAssemblies
		];
		foreach (string asset in required)
		{
			Assert.True(File.Exists(Path.Combine(fixture.TemplateOutput, asset)), $"The instantiated template output is missing '{asset}'.");
		}

		Assert.Equal(PackagedBridgeSha256(), FileSha256(Path.Combine(fixture.TemplateOutput, PackagedClientFeedFixture.BridgeFileName)));
	}

	[Fact]
	public async Task InstantiatedTemplateDoctorChecksBuiltOutputWithoutDeployingAsync()
	{
		fixture.RequireTemplate();
		string project = Path.Combine(fixture.TemplateDirectory, $"{PackagedClientFeedFixture.ConsumerName}.csproj");
		string deployment = Path.Combine(fixture.CreateDirectory("doctor-isolation"), "should-not-be-created");
		Dictionary<string, string> before = Directory.GetFiles(fixture.TemplateOutput)
			.ToDictionary(static file => file, static file => FileSha256(file), StringComparer.Ordinal);

		DotNetProcessResult result = await fixture.RunAsync(fixture.TemplateDirectory, "msbuild", project,
			"-t:CheatEngineClientDoctor", "-p:Configuration=Release",
			$"-p:CheatEnginePluginOutputPath={deployment}", "-nologo", "-nodeReuse:false");

		Assert.True(result.ExitCode == 0, result.ToString());
		Assert.Contains("required deployment files and Client plugin metadata are present", result.StandardOutput, StringComparison.Ordinal);
		Assert.Contains("No Cheat Engine installation or host runtime was inspected", result.StandardOutput, StringComparison.Ordinal);

		string host = fixture.CreateDirectory("doctor x64 host");
		HostDoctorTests.CreateHost(host, "net10.0", "10.0.0");
		Dictionary<string, string> hostBefore = Directory.GetFiles(host)
			.ToDictionary(static file => file, static file => FileSha256(file), StringComparer.Ordinal);
		DotNetProcessResult inspected = await fixture.RunAsync(fixture.TemplateDirectory, "msbuild", project,
			"-t:CheatEngineClientDoctor", "-p:Configuration=Release", $"-p:CheatEngineClientHostDirectory={host}",
			$"-p:CheatEnginePluginOutputPath={deployment}", "-nologo", "-nodeReuse:false");

		Assert.True(inspected.ExitCode == 0, inspected.ToString());
		Assert.Contains("match the net10.0 profile", inspected.StandardOutput, StringComparison.Ordinal);
		Assert.Equal(hostBefore.Keys.Order(StringComparer.Ordinal),
			Directory.GetFiles(host).Order(StringComparer.Ordinal));
		foreach ((string file, string sha256) in hostBefore)
		{
			Assert.Equal(sha256, FileSha256(file));
		}

		string missing = Path.Combine(fixture.TemplateOutput, "missing-plugin.dll");
		DotNetProcessResult failure = await fixture.RunAsync(fixture.TemplateDirectory, "msbuild", project,
			"-t:CheatEngineClientDoctor", "-p:Configuration=Release", $"-p:TargetPath={missing}",
			$"-p:CheatEnginePluginOutputPath={deployment}", "-nologo", "-nodeReuse:false");

		Assert.True(failure.ExitCode != 0, failure.ToString());
		Assert.Contains("error CECLIENT010", failure.StandardOutput, StringComparison.Ordinal);
		Assert.False(File.Exists(missing), "The doctor must not build the missing file.");
		Assert.False(Directory.Exists(deployment), "The doctor must not prepare a deployment.");
		Assert.Equal(before.Keys.Order(StringComparer.Ordinal),
			Directory.GetFiles(fixture.TemplateOutput).Order(StringComparer.Ordinal));
		foreach ((string file, string sha256) in before)
		{
			Assert.Equal(sha256, FileSha256(file));
		}
	}

	[Fact]
	public async Task PackagedClientAndTemplateCanBeInstalledInstantiatedAndBuiltInIsolatedDirectoriesAsync()
	{
		fixture.RequireConsumer();
		fixture.RequireTemplate();
		PackagedClientFeedFixture.AssertOutsideAnyRepository(fixture.ConsumerDirectory);
		PackagedClientFeedFixture.AssertOutsideAnyRepository(fixture.TemplateDirectory);

		string generatedEntryPoint = Assert.Single(Directory.GetFiles(Path.Combine(fixture.ConsumerDirectory, "obj"),
			"CheatEngine.SDK.EntryPoint.g.cs", SearchOption.AllDirectories));
		string text = await File.ReadAllTextAsync(generatedEntryPoint, TestContext.Current.CancellationToken);
		Assert.Contains("namespace CESDK", text, StringComparison.Ordinal);
		Assert.Contains("CEPluginInitialize", text, StringComparison.Ordinal);
		PackagedClientFeedFixture.Evidence(nameof(PackagedClientAndTemplateCanBeInstalledInstantiatedAndBuiltInIsolatedDirectoriesAsync),
			$"source={fixture.SourceKind} client={fixture.ClientVersion} sdk={fixture.SdkVersion}");
	}

	[Fact]
	public async Task PackagedClientPluginWithoutDirectSdkReferenceReportsCECLIENT001Async()
	{
		fixture.RequirePackages();
		string consumer = fixture.CreateDirectory("missing-sdk-package-consumer");
		string project = Path.Combine(consumer, "MissingSdk.Plugin.csproj");
		await File.WriteAllTextAsync(project, PackagedClientFeedFixture.CreateConsumerProject(fixture.ClientVersion, null),
			new UTF8Encoding(false), TestContext.Current.CancellationToken);

		DotNetProcessResult restore = await fixture.RunAsync(consumer, "restore", project, "--configfile", fixture.NuGetConfiguration,
			"--packages", fixture.PackageCache);
		DotNetProcessResult build = await fixture.RunAsync(consumer, "build", project, "--configuration", "Release", "--no-restore",
			"-p:UseSharedCompilation=false");

		Assert.True(restore.ExitCode == 0, restore.ToString());
		Assert.True(build.ExitCode != 0, build.ToString());
		Assert.Contains("CECLIENT001", build.StandardOutput + build.StandardError, StringComparison.Ordinal);
	}

	[Fact]
	public async Task PluginReferencingTheNextSdkMajorReportsCECLIENT017Async()
	{
		fixture.RequireConsumer();
		string feed = fixture.CreateDirectory("next-major-sdk-feed");
		string nextMajor = $"{SdkPin.UpperMajor}.0.0";

		// The exclusive upper bound of the declared range is the first unsupported major. A prerelease of it sorts below
		// it, so it satisfies [pin, upper bound) and NuGet resolves it without any warning; the stable release only
		// triggers the NU1608 warning. Both must fail the plugin build.
		foreach ((string version, bool nuGetWarns) in (ValueTuple<string, bool>[]) [($"{nextMajor}-cecanary.1", false), (nextMajor, true)])
		{
			fixture.CreateReversionedSdkPackage(feed, version);
			string consumer = fixture.CreateDirectory($"next-major-sdk-consumer-{version}");
			string project = Path.Combine(consumer, "NextMajorSdk.Plugin.csproj");
			await File.WriteAllTextAsync(project, PackagedClientFeedFixture.CreateConsumerProject(fixture.ClientVersion, version),
				new UTF8Encoding(false), TestContext.Current.CancellationToken);
			await File.WriteAllTextAsync(Path.Combine(consumer, "Plugin.cs"), PackagedClientFeedFixture.ConsumerSource,
				new UTF8Encoding(false), TestContext.Current.CancellationToken);
			string configuration = PackagedClientFeedFixture.WriteNuGetConfiguration(Path.Combine(consumer, "NuGet.Config"),
				fixture.PackageCache, fixture.PackageSource, feed);

			DotNetProcessResult restore = await fixture.RunAsync(consumer, "restore", project, "--configfile", configuration,
				"--packages", fixture.PackageCache);
			DotNetProcessResult refused = await fixture.RunAsync(consumer, "build", project, "--configuration", "Release",
				"--no-restore", "-p:UseSharedCompilation=false");
			DotNetProcessResult allowed = await fixture.RunAsync(consumer, "build", project, "--configuration", "Release",
				"--no-restore", "-p:UseSharedCompilation=false", "-p:CheatEngineClientAllowUnsupportedSdk=true");

			Assert.True(restore.ExitCode == 0, restore.ToString());
			Assert.Equal(nuGetWarns, restore.StandardOutput.Contains("NU1608", StringComparison.Ordinal));
			Assert.True(refused.ExitCode != 0, refused.ToString());
			Assert.Contains("error CECLIENT017", refused.StandardOutput, StringComparison.Ordinal);
			Assert.True(allowed.ExitCode == 0, allowed.ToString());
			Assert.Contains("warning CECLIENT017", allowed.StandardOutput, StringComparison.Ordinal);
			PackagedClientFeedFixture.Evidence(nameof(PluginReferencingTheNextSdkMajorReportsCECLIENT017Async),
				$"sdk={version} nu1608={nuGetWarns} build=CECLIENT017 error; opt-out=CECLIENT017 warning");
		}
	}

	[Fact]
	public async Task PluginReferencingAnSdkBelowTheDeclaredRangeFailsRestoreAsync()
	{
		fixture.RequireConsumer();
		string feed = fixture.CreateDirectory("below-range-sdk-feed");
		string range = $"[{SdkPin.Version}, {SdkPin.UpperBound})";
		// A late release of the previous major: below the lower bound of the declared range.
		string version = $"{Math.Max(SdkPin.Major - 1, 0)}.99.0";
		fixture.CreateReversionedSdkPackage(feed, version);
		string consumer = fixture.CreateDirectory("below-range-sdk-consumer");
		string project = Path.Combine(consumer, "BelowRangeSdk.Plugin.csproj");
		await File.WriteAllTextAsync(project, PackagedClientFeedFixture.CreateConsumerProject(fixture.ClientVersion, version),
			new UTF8Encoding(false), TestContext.Current.CancellationToken);
		await File.WriteAllTextAsync(Path.Combine(consumer, "Plugin.cs"), PackagedClientFeedFixture.ConsumerSource,
			new UTF8Encoding(false), TestContext.Current.CancellationToken);
		string configuration = PackagedClientFeedFixture.WriteNuGetConfiguration(Path.Combine(consumer, "NuGet.Config"),
			fixture.PackageCache, fixture.PackageSource, feed);

		DotNetProcessResult restore = await fixture.RunAsync(consumer, "restore", project, "--configfile", configuration,
			"--packages", fixture.PackageCache);

		// The direct reference wins over the SDK-facing Client packages' dependency on the declared range, which NuGet
		// reports as a package downgrade; the .NET SDK treats NU1605 as an error, so the restore fails before any build.
		Assert.True(restore.ExitCode != 0, restore.ToString());
		Assert.Contains("error NU1605", restore.StandardOutput, StringComparison.Ordinal);
		PackagedClientFeedFixture.Evidence(nameof(PluginReferencingAnSdkBelowTheDeclaredRangeFailsRestoreAsync),
			$"sdk={version} declared={range} restore=NU1605 error");
	}

	private string PackagedBridgeSha256()
	{
		string version = fixture.SdkVersion.ToLowerInvariant();
		PackageArchive sdk = PackageArchive.Read(Path.Combine(fixture.PackageCache, "cheatengine.sdk", version, $"cheatengine.sdk.{version}.nupkg"));
		return Convert.ToHexStringLower(SHA256.HashData(sdk.Entry($"build/native/{PackagedClientFeedFixture.BridgeFileName}")));
	}

	private static string? PackageReferenceVersion(XDocument project, string id)
	{
		return (string?) project.Descendants("PackageReference").Single(reference => (string?) reference.Attribute("Include") == id).Attribute("Version");
	}

	private static string FileSha256(string path)
	{
		return Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
	}

	private static IEnumerable<string> WorkspaceSpellings()
	{
		string root = Path.TrimEndingDirectorySeparator(RepositoryLayout.Root);
		yield return root.Replace("\\", "\\\\", StringComparison.Ordinal);
		yield return root.Replace('\\', '/');
	}

	private static string StripCode(string markdown)
	{
		return InlineCode().Replace(FencedCode().Replace(markdown, string.Empty), string.Empty);
	}

	[GeneratedRegex(@"(?:\]\(\s*<?(?<target>[^)\s>]+)|(?:href|src)\s*=\s*[""'](?<target>[^""']+))", RegexOptions.CultureInvariant, RegexTimeoutMilliseconds)]
	private static partial Regex LinkTarget();

	[GeneratedRegex(@"^[ \t]*(`{3,}|~{3,})[^\n]*\n.*?^[ \t]*\1[ \t]*$", RegexOptions.CultureInvariant | RegexOptions.Multiline | RegexOptions.Singleline, RegexTimeoutMilliseconds)]
	private static partial Regex FencedCode();

	[GeneratedRegex(@"`[^`\n]*`", RegexOptions.CultureInvariant, RegexTimeoutMilliseconds)]
	private static partial Regex InlineCode();

	[GeneratedRegex(@"(?<prefix><PackageReference\s+(?:Include|Update)=""[^""]+""\s+Version="")[^""]*(?<suffix>"")", RegexOptions.CultureInvariant, RegexTimeoutMilliseconds)]
	private static partial Regex PackageReferenceVersionAttribute();
}
