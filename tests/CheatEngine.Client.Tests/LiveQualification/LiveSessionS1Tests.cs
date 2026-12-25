using System.Runtime.Versioning;

namespace CheatEngine.Client.Tests.LiveQualification;

/// <summary>S1: the x64 core on gtutorial-x86_64.</summary>
[Collection(LiveQualificationSerialGroup.Name)]
[Trait("Category", "LiveQualification")]
[Trait("Category", "PackageConsumption")]
[Trait("Session", "S1")]
[Trait("Qualification", "Q05")]
[Trait("Qualification", "Q16.b")]
[Trait("Qualification", "Q19")]
[Trait("Qualification", "Q20")]
[Trait("Qualification", "Q21")]
[Trait("Qualification", "Q25")]
[Trait("Qualification", "Q26")]
[Trait("Qualification", "Q27")]
[Trait("Qualification", "Q28")]
[Trait("Qualification", "Q29")]
[Trait("Qualification", "Q30.a")]
[Trait("Qualification", "Q31")]
[Trait("Qualification", "Q32")]
[Trait("Qualification", "Q33")]
[Trait("Qualification", "Q34")]
[Trait("Qualification", "Q35")]
[Trait("Qualification", "Q40")]
[Trait("Qualification", "Q45")]
[Trait("Qualification", "Q46")]
[Trait("Qualification", "Q49")]
[Trait("Qualification", "Q50")]
[Trait("Qualification", "Q51")]
[Trait("Qualification", "Q52")]
[Trait("Qualification", "Q53")]
[Trait("Qualification", "Q54")]
[Trait("Qualification", "Q55")]
[Trait("Qualification", "Q56")]
[Trait("Qualification", "Q57")]
[SupportedOSPlatform("windows")]
public sealed class LiveSessionS1Tests(LiveQualificationFixture fixture)
{
	[Fact]
	public async Task X64CoreSessionRecordsItsReceiptsAsync()
	{
		Assert.Equal(SessionOutcome.Completed, await LiveSessions.RunAsync(fixture, SessionPlans.S1));
	}
}
