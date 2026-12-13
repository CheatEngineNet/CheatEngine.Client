using System.Runtime.Versioning;

namespace CheatEngine.Client.Tests.LiveQualification;

/// <summary>S6: the template, instantiated from the packed Templates package.</summary>
[Collection(LiveQualificationSerialGroup.Name)]
[Trait("Category", "LiveQualification")]
[Trait("Category", "PackageConsumption")]
[Trait("Session", "S6")]
[Trait("Qualification", "Q40")]
[SupportedOSPlatform("windows")]
public sealed class LiveSessionS6Tests(LiveQualificationFixture fixture)
{
	[Fact]
	public async Task TemplateSessionRecordsItsReceiptsAsync()
	{
		Assert.Equal(SessionOutcome.Completed, await LiveSessions.RunAsync(fixture, SessionPlans.S6));
	}
}
