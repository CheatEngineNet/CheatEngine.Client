using System.Runtime.Versioning;

namespace CheatEngine.Client.Tests.LiveQualification;

/// <summary>S4: the x86 target gtutorial-i386.</summary>
[Collection(LiveQualificationSerialGroup.Name)]
[Trait("Category", "LiveQualification")]
[Trait("Category", "PackageConsumption")]
[Trait("Session", "S4")]
[Trait("Qualification", "Q21")]
[Trait("Qualification", "Q28")]
[Trait("Qualification", "Q32")]
[SupportedOSPlatform("windows")]
public sealed class LiveSessionS4Tests(LiveQualificationFixture fixture)
{
	[Fact]
	public async Task X86SessionRecordsItsReceiptsAsync()
	{
		Assert.Equal(SessionOutcome.Completed, await LiveSessions.RunAsync(fixture, SessionPlans.S4));
	}
}
