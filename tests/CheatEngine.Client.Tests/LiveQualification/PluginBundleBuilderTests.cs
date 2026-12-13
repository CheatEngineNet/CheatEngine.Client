using System.Runtime.Versioning;

using CheatEngine.Client.Tests.Packaging;

namespace CheatEngine.Client.Tests.LiveQualification;

[Collection(PackageConsumptionSmokeSerialGroup.Name)]
[Trait("Category", "PackageConsumption")]
[Trait("Qualification", "Q40")]
[SupportedOSPlatform("windows")]
public sealed class PluginBundleBuilderTests(PackagedClientFeedFixture feed)
{
	[Fact]
	public async Task RepeatedHarnessBuildsShareTheFeedButKeepSeparateDeploymentsAsync()
	{
		PluginBundle first = await new PluginBundleBuilder(feed, feed.CreateDirectory("first-session")).BuildHarnessAsync();
		string original = CheatEngineInstallation.Sha256(first.EntryAssemblyPath);

		PluginBundle second = await new PluginBundleBuilder(feed, feed.CreateDirectory("second-session")).BuildHarnessAsync();

		Assert.NotEqual(first.EntryAssemblyPath, second.EntryAssemblyPath);
		Assert.True(File.Exists(second.EntryAssemblyPath));
		Assert.Equal(original, CheatEngineInstallation.Sha256(first.EntryAssemblyPath));
		(string bridgeSha256, string contentHash) = LiveSandboxSession.ExpectedSdk(feed);
		Assert.Equal(bridgeSha256, first.BridgeSha256);
		Assert.Equal(bridgeSha256, second.BridgeSha256);
		Assert.Equal(contentHash, PluginBundleBuilder.SdkContentHash(feed.ConsumerDirectory));
	}
}
