using System.Runtime.Versioning;

namespace CheatEngine.Client.Tests.LiveQualification;

/// <summary>S2: lifecycle and faults, without the Auto Assembler opt-in.</summary>
[Collection(LiveQualificationSerialGroup.Name)]
[Trait("Category", "LiveQualification")]
[Trait("Category", "PackageConsumption")]
[Trait("Session", "S2")]
[Trait("Qualification", "Q05")]
[Trait("Qualification", "Q06")]
[Trait("Qualification", "Q16")]
[Trait("Qualification", "Q43")]
[Trait("Qualification", "Q44")]
[Trait("Qualification", "Q46")]
[SupportedOSPlatform("windows")]
public sealed class LiveSessionS2Tests(LiveQualificationFixture fixture)
{
	[Fact]
	public async Task LifecycleSessionRecordsItsReceiptsAsync()
	{
		Assert.Equal(SessionOutcome.Completed, await LiveSessions.RunAsync(fixture, SessionPlans.S2));
	}
}
