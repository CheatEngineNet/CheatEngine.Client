using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Modules;

namespace CheatEngine.Client.Hosting;

/// <summary>Owns the reversible application callbacks inside one already-created Client activation.</summary>
/// <remarks>
///     This type deliberately knows nothing about the SDK, service-provider construction, or resource disposal. Keeping
///     the module/hook sequence isolated lets it be unit-tested without faking the SDK's process-wide plugin host.
/// </remarks>
internal sealed class ClientActivationLifecycle
{
	private readonly ICheatEngineClient _client;
	private readonly ICheatEngineClientModule[] _modules;
	private bool _cleanupStarted;
	private bool _notificationStarted;
	private bool _resourceCleanupStarted;
	private bool _clientEnableHookEntered;
	private int _enabledModuleCount;

	internal ClientActivationLifecycle(ICheatEngineClient client, ICheatEngineClientModule[] modules)
	{
		_client = client ?? throw new ArgumentNullException(nameof(client));
		_modules = modules ?? throw new ArgumentNullException(nameof(modules));
	}

	/// <summary>Stops before the next startup callback if the SDK has begun rolling back this enable.</summary>
	internal static void ThrowIfRollbackRequested(CancellationToken shutdownToken)
	{
		if (shutdownToken.IsCancellationRequested)
		{
			throw ClientExceptions.InvalidState("Client.Activate", "Rollback was requested during activation.");
		}
	}

	/// <summary>Enables modules in registration order, then invokes the application enable hook.</summary>
	/// <remarks>
	///     Each callback is marked as entered before execution. Consequently a callback that partially initializes and then
	///     throws still receives its compensating disable callback during rollback.
	/// </remarks>
	internal void Enable(Action<ICheatEngineClient> onClientEnabled, CancellationToken shutdownToken)
	{
		ArgumentNullException.ThrowIfNull(onClientEnabled);

		for (int index = 0; index < _modules.Length; index++)
		{
			ThrowIfRollbackRequested(shutdownToken);
			_enabledModuleCount = index + 1;
			_modules[index].OnEnabled(_client);
		}

		ThrowIfRollbackRequested(shutdownToken);
		_clientEnableHookEntered = true;
		onClientEnabled(_client);
	}

	/// <summary>Runs compensations exactly once: application hook, then modules in reverse enable order.</summary>
	/// <remarks>
	///     Cleanup is best-effort: every callback gets a chance to release its state and all failures are returned to the
	///     owner for aggregation after provider and configuration cleanup also complete.
	/// </remarks>
	internal List<Exception> Cleanup(Action<ICheatEngineClient> onClientDisabling)
	{
		ArgumentNullException.ThrowIfNull(onClientDisabling);
		if (_cleanupStarted)
		{
			return [];
		}

		_cleanupStarted = true;
		List<Exception> failures = [];

		if (_clientEnableHookEntered)
		{
			try
			{
				onClientDisabling(_client);
			}
			catch (Exception exception)
			{
				failures.Add(exception);
			}
		}

		InvokeReverse(failures, static (module, client) => module.OnDisabling(client));
		return failures;
	}

	/// <summary>Finalizes enabled modules' persistent state in reverse order before owned resources are released.</summary>
	internal List<Exception> NotifyDeactivated()
	{
		if (_notificationStarted)
		{
			return [];
		}

		_notificationStarted = true;
		List<Exception> failures = [];
		InvokeReverse(failures, static (module, client) =>
		{
			if (module is ICheatEngineClientModuleDeactivationNotification notification)
			{
				notification.OnDeactivated(client);
			}
		});
		return failures;
	}

	/// <summary>Releases enabled modules' owned resources in reverse order before Client leases are drained.</summary>
	internal List<Exception> ReleaseOwnedResources()
	{
		if (_resourceCleanupStarted)
		{
			return [];
		}

		_resourceCleanupStarted = true;
		List<Exception> failures = [];
		InvokeReverse(failures, static (module, client) =>
		{
			if (module is ICheatEngineClientResourceCleanup owner)
			{
				owner.OnReleasingResources(client);
			}
		});
		return failures;
	}

	// Only modules whose enable callback was entered can participate in rollback.
	private void InvokeReverse(List<Exception> failures, Action<ICheatEngineClientModule, ICheatEngineClient> callback)
	{
		for (int index = _enabledModuleCount - 1; index >= 0; index--)
		{
			try
			{
				callback(_modules[index], _client);
			}
			catch (Exception exception)
			{
				failures.Add(exception);
			}
		}
	}
}
