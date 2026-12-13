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

	[Fact]
	public void DetachedSdkRegistrationFaultsAreClassifiedForAllEventKinds()
	{
		PluginEventsClient events = Create();
		CancellationToken token = TestContext.Current.CancellationToken;
		CheatEngineOperationException timer = Assert.Throws<CheatEngineOperationException>(() =>
			events.StartTimer(10, static () => { }, token));
		CheatEngineOperationException key = Assert.Throws<CheatEngineOperationException>(() =>
			events.RegisterHotkey([17, 81], static () => { }, token));
		CheatEngineOperationException record = Assert.Throws<CheatEngineOperationException>(() =>
			events.WatchRecord(new MemoryRecordId(7), false, static () => { }, token));

		Assert.Equal("PluginEvents.StartTimer", timer.Failure.Operation);
		Assert.Equal("PluginEvents.RegisterHotkey", key.Failure.Operation);
		Assert.Equal("PluginEvents.WatchRecord", record.Failure.Operation);
		Assert.All<CheatEngineOperationException>([timer, key, record], static error =>
		{
			Assert.Equal(CheatEngineFailureKind.OperationRejected, error.Failure.Kind);
			Assert.IsType<InvalidOperationException>(error.Failure.Exception);
		});
	}

	[Fact]
	public void TimerReleasesOnceAfterACallbackAndPreservesCallbackErrors()
	{
		EventPort port = new();
		PluginEventsClient events = Create(port);
		LeaseReleaseOutcome attempted = default;
		InvalidOperationException error = new("The plugin callback failed.");
		IPluginSubscription? active = null;
		using IPluginSubscription timer = events.StartTimer(123, Tick, TestContext.Current.CancellationToken);
		active = timer;
		Assert.Equal(123, port.Interval);
		Assert.Null(timer.LastCallbackException);

		port.Deliver();
		Assert.Same(error, timer.LastCallbackException);
		Assert.Equal(LeaseReleaseKind.CleanupUnavailable, attempted.Kind);
		Assert.True(attempted.IsRetryable);
		Assert.False(timer.IsReleased);
		Assert.True(timer.Release().IsComplete);
		Assert.True(timer.Release().IsComplete);
		Assert.Equal(1, port.Removals);

		void Tick()
		{
			port.DuringRemoval = static () => throw new InvalidOperationException("CE refused removal during delivery.");
			attempted = active!.Release();
			port.DuringRemoval = null;
			throw error;
		}
	}

	[Fact]
	public void HotkeySurvivesTargetChangesAndIsRemovedDuringPluginDisable()
	{
		EventPort port = new();
		using ControlledCoreLifetimeContext context = new();
		using CoreLifetime lifetime = new(context);
		PluginEventsClient events = Create(port, lifetime);
		int callbacks = 0;
		using IPluginSubscription key = events.RegisterHotkey([17, 81], () => callbacks++,
			TestContext.Current.CancellationToken);
		Assert.Equal([17, 81], port.Keys);
		_ = lifetime.TargetSelection.Advance("Processes.Attach");
		port.Deliver();
		Assert.Equal(1, callbacks);
		Assert.Equal(0, port.Removals);

		context.Stop();
		using (lifetime.EnterCleanupScope())
		{
			lifetime.DrainOwnedResourcesForDisable();
		}

		Assert.True(key.IsReleased);
		Assert.Equal(1, port.Removals);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void RecordWatchForwardsTheEventChoiceAndReportsUnconfirmedCleanup(bool userEditsOnly)
	{
		EventPort port = new()
		{
			LastCleanupException = new InvalidOperationException("The record was removed.")
		};
		MemoryRecordId id = new(7);
		int notifications = 0;
		using IPluginSubscription record = Create(port).WatchRecord(id, userEditsOnly, () => notifications++,
			TestContext.Current.CancellationToken);
		Assert.Equal(id, port.Record);
		Assert.Equal(userEditsOnly, port.UserEditsOnly);
		port.Deliver();
		Assert.Equal(1, notifications);

		Assert.Equal(LeaseReleaseKind.CleanupUnconfirmed, record.Release().Kind);
		Assert.True(record.RequiresManualRecovery);
		Assert.False(record.Release().IsComplete);
		Assert.Equal(1, port.Removals);
	}

	[Fact]
	public void RefusedRegistrationLeavesTheExistingHandlerAlone()
	{
		EventPort port = new()
		{
			RefuseRegistration = true
		};
		Assert.False(Create(port).TryWatchRecord(new MemoryRecordId(7), true, static () => { },
			out IPluginSubscription? subscription, out CheatEngineFailure failure, TestContext.Current.CancellationToken));
		Assert.Null(subscription);
		Assert.Equal(CheatEngineFailureKind.OperationRejected, failure.Kind);
		Assert.Equal("PluginEvents.WatchRecord", failure.Operation);
		Assert.Equal(0, port.Removals);
	}

	[Theory]
	[InlineData(false, CheatEngineHostEffect.Completed)]
	[InlineData(true, CheatEngineHostEffect.CleanupUnconfirmed)]
	public void ActivationStoppingDuringInstallationReportsTheCleanupOutcome(bool fails, CheatEngineHostEffect effect)
	{
		using ControlledCoreLifetimeContext context = new();
		using CoreLifetime lifetime = new(context);
		EventPort port = new()
		{
			DuringRegistration = context.Stop,
			LastCleanupException = fails ? new InvalidOperationException("Cleanup failed.") : null
		};
		PluginEventsClient events = Create(port, lifetime);
		CheatEngineInvalidStateException stopped = Assert.Throws<CheatEngineInvalidStateException>(() =>
			events.StartTimer(1, static () => { }, TestContext.Current.CancellationToken));
		Assert.Equal(effect, stopped.Failure.HostEffect);
		Assert.Equal(1, port.Removals);
	}

	private static PluginEventsClient Create(IPluginEventPort? port = null, CoreLifetime? owner = null)
	{
		CoreLifetime lifetime = owner ?? InertCoreLifetime.Create();
		SdkMainThreadDispatcher dispatcher = new(lifetime, new InlineMainThreadInvoker());
		TableClient tables = new(dispatcher, CoreClientPolicy.SafeDefaults, lifetime: lifetime);
		return port is null
			? new PluginEventsClient(dispatcher, lifetime, tables)
			: new PluginEventsClient(dispatcher, lifetime, tables, port);
	}

	private sealed class EventPort : IPluginEventPort, IPluginEventHandle
	{
		private Action? _handler;
		internal Action? DuringRemoval;
		internal int Interval;
		internal int[] Keys = [];
		internal MemoryRecordId Record;
		internal bool UserEditsOnly;
		internal bool RefuseRegistration;
		internal Action? DuringRegistration;
		internal int Removals;
		public bool IsDisposed => Removals != 0;
		public Exception? LastCallbackException
		{
			get; private set;
		}
		public Exception? LastCleanupException
		{
			get; init;
		}

		public IPluginEventHandle? StartTimer(int milliseconds, Action tick)
		{
			Interval = milliseconds;
			return Install(tick);
		}

		public IPluginEventHandle? RegisterHotkey(ReadOnlySpan<int> keys, Action handler)
		{
			Keys = keys.ToArray();
			return Install(handler);
		}

		public IPluginEventHandle? WatchRecord(MemoryRecordId id, bool userEditsOnly, Action handler)
		{
			Record = id;
			UserEditsOnly = userEditsOnly;
			return Install(handler);
		}

		public void Dispose()
		{
			DuringRemoval?.Invoke();
			Removals++;
			_handler = null;
		}

		internal void Deliver()
		{
			try
			{
				_handler?.Invoke();
			}
			catch (Exception exception)
			{
				LastCallbackException = exception;
			}
		}

		private EventPort? Install(Action handler)
		{
			if (RefuseRegistration)
			{
				return null;
			}

			_handler = handler;
			DuringRegistration?.Invoke();
			return this;
		}
	}
}
