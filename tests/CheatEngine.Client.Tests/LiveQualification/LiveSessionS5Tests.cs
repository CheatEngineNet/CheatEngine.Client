using System.Runtime.Versioning;

namespace CheatEngine.Client.Tests.LiveQualification;

/// <summary>S5: coexistence, in both load orders.</summary>
[Collection(LiveQualificationSerialGroup.Name)]
[Trait("Category", "LiveQualification")]
[Trait("Category", "PackageConsumption")]
[Trait("Session", "S5")]
[Trait("Qualification", "Q09")]
[Trait("Qualification", "Q10")]
[Trait("Qualification", "Q16")]
[SupportedOSPlatform("windows")]
public sealed class LiveSessionS5Tests(LiveQualificationFixture fixture)
{
	[Fact]
	public async Task PluginANeighbourPluginBOrderRecordsItsReceiptsAsync()
	{
		Assert.Equal(SessionOutcome.Completed, await LiveSessions.RunAsync(fixture, SessionPlans.S5a));
	}

	[Fact]
	public async Task NeighbourPluginAPluginBOrderRecordsItsReceiptsAsync()
	{
		Assert.Equal(SessionOutcome.Completed, await LiveSessions.RunAsync(fixture, SessionPlans.S5b));
	}
}
