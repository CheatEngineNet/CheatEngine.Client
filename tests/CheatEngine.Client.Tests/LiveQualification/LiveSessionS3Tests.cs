using System.Runtime.Versioning;

namespace CheatEngine.Client.Tests.LiveQualification;

/// <summary>S3: target identity on two gtutorial-x86_64 instances and a file opened as a process.</summary>
[Collection(LiveQualificationSerialGroup.Name)]
[Trait("Category", "LiveQualification")]
[Trait("Category", "PackageConsumption")]
[Trait("Session", "S3")]
[Trait("Qualification", "Q26")]
[Trait("Qualification", "Q28")]
[Trait("Qualification", "Q30.a")]
[Trait("Qualification", "Q30.b")]
[Trait("Qualification", "Q32")]
[Trait("Qualification", "Q35")]
[SupportedOSPlatform("windows")]
public sealed class LiveSessionS3Tests(LiveQualificationFixture fixture)
{
	[Fact]
	public async Task TargetIdentitySessionRecordsItsReceiptsAsync()
	{
		Assert.Equal(SessionOutcome.Completed, await LiveSessions.RunAsync(fixture, SessionPlans.S3));
	}
}
