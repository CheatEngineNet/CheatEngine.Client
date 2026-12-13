using System.Runtime.Versioning;

namespace CheatEngine.Client.Tests.LiveQualification;

/// <summary>Runs one session of <see cref="SessionPlans" /> and asserts what a session itself must guarantee.</summary>
[SupportedOSPlatform("windows")]
internal static class LiveSessions
{
	/// <summary>
	///     Runs <paramref name="plan" /> in the collection's run: the workstation is left as it was, the driver ran to its
	///     end, and no check failed. A NotExecuted check is recorded as such and does not fail the fact: whether the
	///     release can go ahead is decided on the recorded summary, never by skipping or inventing a pass.
	/// </summary>
	internal static async Task RunAsync(LiveQualificationFixture fixture, QualificationSessionPlan plan)
	{
		LiveQualificationInputs inputs = fixture.RequireAuthorization();

		LiveSessionResult result = await LiveSandboxSession.RunSessionAsync(plan, inputs, fixture.Feed,
			CheatEngineRegistryGuard.ForWorkstation(), fixture.Run(inputs), TestContext.Current.CancellationToken);

		foreach (QualificationReceipt receipt in result.Receipts)
		{
			TestContext.Current.TestOutputHelper?.WriteLine(
				$"receipt[{receipt.Scenario}/{receipt.Check}] {receipt.Status}: {receipt.Observation}");
		}

		TestContext.Current.TestOutputHelper?.WriteLine($"run directory: {result.Layout.RunDirectory}");
		Assert.True(result.UserStateRestored, "The Cheat Engine user state was not restored and verified.");
		Assert.Empty(result.InstallationChanges);
		Assert.Empty(result.LeftoverProcesses);
		Assert.Equal(SessionOutcome.Completed, result.Outcome);
		Assert.All(result.Receipts, static receipt => Assert.True(receipt.Status != ReceiptStatus.Failed,
			$"{receipt.Scenario}/{receipt.Check}: {receipt.Observation}"));
	}
}
