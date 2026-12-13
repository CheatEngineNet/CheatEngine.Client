using CheatEngine.Client.Core.Dispatching;
using CheatEngine.Client.Core.Domains;
using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Core.Tests.TestSupport;
using CheatEngine.Client.Events;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.AddressList;

namespace CheatEngine.Client.Core.Tests.Domains;

/// <summary>Checks registration inputs and cancellation without installing host callbacks.</summary>
[Trait("Qualification", "Q55")]
public sealed class PluginEventsClientTests
{
	[Theory]
	[InlineData(0)]
	[InlineData(255)]
	[InlineData(17)]
	public void InvalidHotkeyIsRejectedBeforeDispatch(int secondKey)
	{
		PluginEventsClient events = Create();
		CancellationToken cancelled = new(true);
		Assert.Throws<ArgumentException>("keys", () =>
			events.TryRegisterHotkey([17, secondKey], static () => { }, out _, out _, cancelled));
		Assert.Throws<ArgumentException>("keys", () =>
			events.RegisterHotkey([17, secondKey], static () => { }, cancelled));
	}

	[Fact]
	public void InvalidChordLengthAndTimerIntervalAreArgumentErrors()
	{
		PluginEventsClient events = Create();
		CancellationToken token = TestContext.Current.CancellationToken;
		Assert.Throws<ArgumentOutOfRangeException>("keys", () => events.RegisterHotkey([], static () => { }, token));
		Assert.Throws<ArgumentOutOfRangeException>("keys", () =>
			events.RegisterHotkey([1, 2, 3, 4, 5, 6], static () => { }, token));
		Assert.Throws<ArgumentOutOfRangeException>("milliseconds", () => events.StartTimer(0, static () => { }, token));
	}

	[Fact]
	public void CancelledRegistrationsPublishNoSubscriptions()
	{
		PluginEventsClient events = Create();
		CancellationToken cancelled = new(true);
		Assert.False(events.TryStartTimer(10, static () => { }, out IPluginSubscription? timer,
			out CheatEngineFailure failure, cancelled));
		Assert.Equal(CheatEngineFailureKind.Cancelled, failure.Kind);
		Assert.Null(timer);

		Assert.False(events.TryRegisterHotkey([1, 2, 3, 4, 254], static () => { }, out IPluginSubscription? key,
			out failure, cancelled));
		Assert.Equal(CheatEngineFailureKind.Cancelled, failure.Kind);
		Assert.Null(key);

		Assert.False(events.TryWatchRecord(new MemoryRecordId(7), true, static () => { }, out IPluginSubscription? record,
			out failure, cancelled));
		Assert.Equal(CheatEngineFailureKind.Cancelled, failure.Kind);
		Assert.Null(record);
	}

	private static PluginEventsClient Create()
	{
		CoreLifetime lifetime = InertCoreLifetime.Create();
		SdkMainThreadDispatcher dispatcher = new(lifetime, new InlineMainThreadInvoker());
		TableClient tables = new(dispatcher, CoreClientPolicy.SafeDefaults, lifetime: lifetime);
		return new PluginEventsClient(dispatcher, lifetime, tables);
	}
}
