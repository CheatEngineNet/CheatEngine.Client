using CheatEngine.Client.Allocations;
using CheatEngine.Client.Assembly;
using CheatEngine.Client.Dispatching;
using CheatEngine.Client.Inspection;
using CheatEngine.Client.Lua;
using CheatEngine.Client.Memory;
using CheatEngine.Client.Modules;
using CheatEngine.Client.Processes;
using CheatEngine.Client.Results;
using CheatEngine.Client.Runtime;
using CheatEngine.Client.Scanning;
using CheatEngine.Client.Tables;

namespace CheatEngine.Client.Hosting.Tests;

public sealed class ClientActivationLifecycleTests
{
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void RollbackFromAModuleStopsBeforeTheNextModuleOrPluginHook(bool hasNextModule)
	{
		using CancellationTokenSource shutdown = new();
		List<string> events = [];
		RecordingModule first = new("first", events, onEnable: shutdown.Cancel);
		RecordingModule second = new("second", events);
		ClientActivationLifecycle lifecycle = CreateLifecycle(events, out _, hasNextModule ? [first, second] : [first]);

		Assert.Throws<CheatEngineInvalidStateException>(() =>
			lifecycle.Enable(_ => events.Add("application.enabled"), shutdown.Token));

		Assert.Empty(lifecycle.Cleanup(_ => events.Add("application.disabling")));
		Assert.Equal(["first.enabled", "first.disabling"], events);
	}

	[Fact]
	public void EnableThenCleanupRunsTheApplicationHookAndModulesInTheirSpecifiedOrder()
	{
		List<string> events = [];
		RecordingModule first = new("first", events);
		RecordingModule second = new("second", events);
		ClientActivationLifecycle lifecycle = CreateLifecycle(events, out ICheatEngineClient client, first, second);

		lifecycle.Enable(_ => events.Add("application.enabled"), TestContext.Current.CancellationToken);
		List<Exception> failures = lifecycle.Cleanup(_ => events.Add("application.disabling"));

		Assert.Empty(failures);
		Assert.Equal(
			[
				"first.enabled", "second.enabled", "application.enabled", "application.disabling", "second.disabling",
				"first.disabling"
			],
			events);
		Assert.Same(client, first.LastClient);
		Assert.Same(client, second.LastClient);
	}

	[Fact]
	[Trait("Qualification", "Q06")]
	public void FailedModuleEnableStillCompensatesTheFailingModuleThenEarlierModulesInReverseOrder()
	{
		List<string> events = [];
		ClientActivationLifecycle lifecycle = CreateLifecycle(events, out _,
			new RecordingModule("first", events),
			new RecordingModule("second", events, new InvalidOperationException("module enable")));

		InvalidOperationException exception =
			Assert.Throws<InvalidOperationException>(() => lifecycle.Enable(_ => events.Add("application.enabled"), TestContext.Current.CancellationToken));
		List<Exception> failures = lifecycle.Cleanup(_ => events.Add("application.disabling"));

		Assert.Equal("module enable", exception.Message);
		Assert.Empty(failures);
		Assert.Equal(["first.enabled", "second.enabled", "second.disabling", "first.disabling"], events);
	}

	[Fact]
	public void FailedApplicationEnableStillRunsItsCompensatingHookBeforeModuleCleanup()
	{
		List<string> events = [];
		ClientActivationLifecycle lifecycle = CreateLifecycle(events, out _, new RecordingModule("module", events));

		InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => lifecycle.Enable(_ =>
		{
			events.Add("application.enabled");
			throw new InvalidOperationException("application enable");
		}, TestContext.Current.CancellationToken));
		List<Exception> failures = lifecycle.Cleanup(_ => events.Add("application.disabling"));

		Assert.Equal("application enable", exception.Message);
		Assert.Empty(failures);
		Assert.Equal(["module.enabled", "application.enabled", "application.disabling", "module.disabling"], events);
	}

	[Fact]
	[Trait("Qualification", "Q43")]
	public void CleanupContinuesAfterFailuresAndIsIdempotent()
	{
		List<string> events = [];
		ClientActivationLifecycle lifecycle = CreateLifecycle(events, out _,
			new RecordingModule("first", events, disableFailure: new InvalidOperationException("first disable")),
			new RecordingModule("second", events, disableFailure: new InvalidOperationException("second disable")));
		lifecycle.Enable(_ => events.Add("application.enabled"), TestContext.Current.CancellationToken);

		List<Exception> failures = lifecycle.Cleanup(_ =>
		{
			events.Add("application.disabling");
			throw new InvalidOperationException("application disable");
		});
		List<Exception> repeatedFailures = lifecycle.Cleanup(_ => events.Add("unexpected"));

		Assert.Collection(
			failures,
			failure => Assert.Equal("application disable", failure.Message),
			failure => Assert.Equal("second disable", failure.Message),
			failure => Assert.Equal("first disable", failure.Message));
		Assert.Empty(repeatedFailures);
		Assert.Equal(
			[
				"first.enabled", "second.enabled", "application.enabled", "application.disabling", "second.disabling",
				"first.disabling"
			],
			events);
	}

	[Fact]
	public void CleanupReleasesModuleResourcesInReverseOrderBeforeReturningEachFailure()
	{
		List<string> events = [];
		ClientActivationLifecycle lifecycle = CreateLifecycle(events, out _,
			new RecordingResourceModule("first", events),
			new RecordingResourceModule("second", events, new InvalidOperationException("second resources")));
		lifecycle.Enable(_ => events.Add("application.enabled"), TestContext.Current.CancellationToken);

		Assert.Empty(lifecycle.Cleanup(_ => events.Add("application.disabling")));
		List<Exception> failures = lifecycle.ReleaseOwnedResources();
		List<Exception> repeatedFailures = lifecycle.ReleaseOwnedResources();

		Assert.Collection(failures, failure => Assert.Equal("second resources", failure.Message));
		Assert.Empty(repeatedFailures);
		Assert.Equal(
			[
				"first.enabled", "second.enabled", "application.enabled", "application.disabling", "second.disabling",
				"first.disabling", "second.resources", "first.resources"
			],
			events);
	}

	[Fact]
	public void DeactivationNotificationsRunInReverseOrderBeforeResourceCleanupAndAreIdempotent()
	{
		List<string> events = [];
		ClientActivationLifecycle lifecycle = CreateLifecycle(events, out _,
			new RecordingNotificationModule("first", events),
			new RecordingNotificationModule("second", events, new InvalidOperationException("second notification")));
		lifecycle.Enable(_ => events.Add("application.enabled"), TestContext.Current.CancellationToken);

		Assert.Empty(lifecycle.Cleanup(_ => events.Add("application.disabling")));
		List<Exception> failures = lifecycle.NotifyDeactivated();
		List<Exception> repeatedFailures = lifecycle.NotifyDeactivated();

		Assert.Collection(failures, failure => Assert.Equal("second notification", failure.Message));
		Assert.Empty(repeatedFailures);
		Assert.Equal(
			[
				"first.enabled", "second.enabled", "application.enabled", "application.disabling", "second.disabling",
				"first.disabling", "second.notified", "first.notified"
			],
			events);
	}

	[Fact]
	public void CleanupPhasesSelectOnlyTheirParticipantsAndRemainIndependent()
	{
		List<string> events = [];
		ClientActivationLifecycle lifecycle = CreateLifecycle(events, out _,
			new RecordingResourceModule("resources", events),
			new RecordingModule("ordinary", events),
			new RecordingNotificationModule("notification", events));
		lifecycle.Enable(_ => { }, TestContext.Current.CancellationToken);

		Assert.Empty(lifecycle.NotifyDeactivated());
		Assert.Empty(lifecycle.ReleaseOwnedResources());
		Assert.Empty(lifecycle.NotifyDeactivated());
		Assert.Empty(lifecycle.ReleaseOwnedResources());
		Assert.Equal(["resources.enabled", "ordinary.enabled", "notification.enabled", "notification.notified", "resources.resources"], events);
	}

	[Fact]
	public void FailedEnableRollsBackOnlyEnteredParticipantsAcrossAllCleanupPhases()
	{
		List<string> events = [];
		ClientActivationLifecycle lifecycle = CreateLifecycle(events, out _,
			new FailingPhaseModule("first", events),
			new FailingPhaseModule("failing", events, failEnable: true),
			new RecordingResourceModule("never-resources", events),
			new RecordingNotificationModule("never-notification", events));

		Assert.Throws<InvalidOperationException>(() => lifecycle.Enable(_ => events.Add("application.enabled"), TestContext.Current.CancellationToken));
		List<Exception> disabling = lifecycle.Cleanup(_ => events.Add("application.disabling"));
		List<Exception> notifications = lifecycle.NotifyDeactivated();
		List<Exception> resources = lifecycle.ReleaseOwnedResources();

		Assert.Equal(["failing.disabling", "first.disabling"], disabling.Select(failure => failure.Message));
		Assert.Equal(["failing.notified", "first.notified"], notifications.Select(failure => failure.Message));
		Assert.Equal(["failing.resources", "first.resources"], resources.Select(failure => failure.Message));
		Assert.Empty(lifecycle.Cleanup(_ => events.Add("unexpected")));
		Assert.Empty(lifecycle.NotifyDeactivated());
		Assert.Empty(lifecycle.ReleaseOwnedResources());
		Assert.Equal(
			[
				"first.enabled", "failing.enabled", "failing.disabling", "first.disabling",
				"failing.notified", "first.notified", "failing.resources", "first.resources"
			], events);
	}

	[Fact]
	public void NullEnteredModuleProducesDisableFailureButDoesNotJoinOptionalPhases()
	{
		List<string> events = [];
		ClientActivationLifecycle lifecycle = CreateLifecycle(events, out _, new RecordingModule("first", events), null!);

		Assert.Throws<NullReferenceException>(() => lifecycle.Enable(_ => { }, TestContext.Current.CancellationToken));
		List<Exception> failures = lifecycle.Cleanup(_ => { });

		Assert.Collection(failures, failure => Assert.IsType<NullReferenceException>(failure));
		Assert.Empty(lifecycle.NotifyDeactivated());
		Assert.Empty(lifecycle.ReleaseOwnedResources());
		Assert.Equal(["first.enabled", "first.disabling"], events);
	}

	private sealed class FailingPhaseModule(string name, List<string> events, bool failEnable = false)
		: ICheatEngineClientModule, ICheatEngineClientModuleDeactivationNotification, ICheatEngineClientResourceCleanup
	{
		public void OnEnabled(ICheatEngineClient client)
		{
			events.Add($"{name}.enabled");
			if (failEnable)
			{
				throw new InvalidOperationException("enable");
			}
		}

		public void OnDisabling(ICheatEngineClient client) => Fail("disabling");
		public void OnDeactivated(ICheatEngineClient client) => Fail("notified");
		public void OnReleasingResources(ICheatEngineClient client) => Fail("resources");

		private void Fail(string phase)
		{
			string message = $"{name}.{phase}";
			events.Add(message);
			throw new InvalidOperationException(message);
		}
	}

	private static ClientActivationLifecycle CreateLifecycle(
		List<string> events,
		out ICheatEngineClient client,
		params ICheatEngineClientModule[] modules)
	{
		ArgumentNullException.ThrowIfNull(events);
		client = new FakeClient();
		return new ClientActivationLifecycle(client, modules);
	}

	private sealed class RecordingModule(
		string name,
		List<string> events,
		Exception? enableFailure = null,
		Exception? disableFailure = null,
		Action? onEnable = null) : ICheatEngineClientModule
	{
		internal ICheatEngineClient? LastClient
		{
			get;
			private set;
		}

		public void OnEnabled(ICheatEngineClient client)
		{
			LastClient = client;
			events.Add($"{name}.enabled");
			onEnable?.Invoke();
			if (enableFailure is not null)
			{
				throw enableFailure;
			}
		}

		public void OnDisabling(ICheatEngineClient client)
		{
			LastClient = client;
			events.Add($"{name}.disabling");
			if (disableFailure is not null)
			{
				throw disableFailure;
			}
		}
	}

	private sealed class RecordingResourceModule(
		string name,
		List<string> events,
		Exception? resourceFailure = null) : ICheatEngineClientModule, ICheatEngineClientResourceCleanup
	{
		public void OnEnabled(ICheatEngineClient client)
		{
			events.Add($"{name}.enabled");
		}

		public void OnDisabling(ICheatEngineClient client)
		{
			events.Add($"{name}.disabling");
		}

		public void OnReleasingResources(ICheatEngineClient client)
		{
			events.Add($"{name}.resources");
			if (resourceFailure is not null)
			{
				throw resourceFailure;
			}
		}
	}

	private sealed class RecordingNotificationModule(
		string name,
		List<string> events,
		Exception? notificationFailure = null) : ICheatEngineClientModule, ICheatEngineClientModuleDeactivationNotification
	{
		public void OnEnabled(ICheatEngineClient client)
		{
			events.Add($"{name}.enabled");
		}

		public void OnDisabling(ICheatEngineClient client)
		{
			events.Add($"{name}.disabling");
		}

		public void OnDeactivated(ICheatEngineClient client)
		{
			events.Add($"{name}.notified");
			if (notificationFailure is not null)
			{
				throw notificationFailure;
			}
		}
	}

	private sealed class FakeClient : ICheatEngineClient
	{
		public long Epoch => 42;
		public CancellationToken Stopping => CancellationToken.None;
		public ICheatEngineRuntime Runtime => null!;
		public ICheatEngineDispatcher Dispatcher => null!;
		public IProcessClient Processes => null!;
		public IMemoryClient Memory => null!;
		public IPatternScanner Patterns => null!;
		public IValueScanner ValueScans => null!;
		public IInspectionClient Inspection => null!;
		public ITableClient Tables => null!;
		public ILuaClient Lua => null!;
		public IAllocationClient Allocations => null!;
#pragma warning disable CECLIENT5003 // The test client implements the experimental instruction property.
		public IAssemblyClient Assembly => null!;
#pragma warning restore CECLIENT5003
	}
}
