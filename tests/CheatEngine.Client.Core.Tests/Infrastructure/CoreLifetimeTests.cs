using CheatEngine.Client.Core.Dispatching;
using CheatEngine.Client.Core.Domains;
using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Core.Tests.TestSupport;
using CheatEngine.Client.Results;
using CheatEngine.Client.Runtime;

namespace CheatEngine.Client.Core.Tests.Infrastructure;

public sealed class CoreLifetimeTests
{
	[Fact]
	public void CaptureRejectsClientConstructionOutsideAnEnabledPluginEpoch()
	{
		CheatEngineInvalidStateException exception =
			Assert.Throws<CheatEngineInvalidStateException>(() => CoreLifetime.Capture(null));

		Assert.Equal(CheatEngineFailureKind.InvalidState, exception.Failure.Kind);
		Assert.Equal("Client.Activate", exception.Failure.Operation);
		Assert.Contains("has not enabled a plugin context", exception.Failure.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void CaptureRejectsAStoppingOrExpiredEnable(bool stopping)
	{
		using ControlledCoreLifetimeContext context = new()
		{
			IsCurrent = stopping
		};
		if (stopping)
		{
			context.Stop();
		}

		CheatEngineInvalidStateException exception =
			Assert.Throws<CheatEngineInvalidStateException>(() => CoreLifetime.Capture(context));

		Assert.Equal("Client.Activate", exception.Failure.Operation);
		Assert.Equal(CheatEngineHostEffect.NotStarted, exception.Failure.HostEffect);
	}

	[Fact]
	public void RuntimeOnlyObservesItsOwnEnableAndNeverFollowsAReplacement()
	{
		using ControlledCoreLifetimeContext first = new()
		{
			Epoch = 41
		};
		using CoreLifetime lifetime = CoreLifetime.Capture(first);
		FakeRuntimeObservationPort observations = new();
		RuntimeClient runtime = new(new SdkMainThreadDispatcher(lifetime, new InlineMainThreadInvoker()), lifetime,
			CoreClientPolicy.SafeDefaults, observations);

		CheatEngineRuntimeSnapshot snapshot = runtime.GetSnapshot(TestContext.Current.CancellationToken);

		Assert.Equal(first.Epoch, snapshot.Epoch);
		Assert.Equal([nameof(IRuntimeObservationPort.TryObserveRuntimeInfo)], observations.Calls);
		first.IsCurrent = false;
		using ControlledCoreLifetimeContext second = new()
		{
			Epoch = 42
		};
		using CoreLifetime replacement = CoreLifetime.Capture(second);

		Assert.Throws<CheatEngineActivationExpiredException>(() =>
			runtime.GetSnapshot(TestContext.Current.CancellationToken));
		Assert.Single(observations.Calls);
		Assert.Equal(first.Epoch, runtime.Epoch);
		Assert.Equal(second.Epoch, replacement.Epoch);
		Assert.True(replacement.IsCurrent);
	}
}
