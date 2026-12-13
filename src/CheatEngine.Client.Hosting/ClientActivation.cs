using CheatEngine.Client.Extensions.DependencyInjection;
using CheatEngine.Client.Modules;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CheatEngine.Client.Hosting;

/// <summary>One fully resolved Client activation, ready for module and plugin callbacks.</summary>
internal sealed class ClientActivation
{
	private ClientActivation(
		CheatEnginePluginBuilder builder,
		ServiceProvider provider,
		IServiceScope scope,
		ICheatEngineClient client,
		ICheatEngineClientModule[] modules,
		ILogger logger,
		ICheatEngineClientActivationCleanup cleanup)
	{
		Builder = builder;
		Provider = provider;
		Scope = scope;
		Client = client;
		Lifecycle = new ClientActivationLifecycle(client, modules);
		Logger = logger;
		Cleanup = cleanup;
	}

	internal CheatEnginePluginBuilder Builder
	{
		get;
	}

	internal ServiceProvider Provider
	{
		get;
	}

	internal IServiceScope Scope
	{
		get;
	}

	internal ICheatEngineClient Client
	{
		get;
	}

	internal ClientActivationLifecycle Lifecycle
	{
		get;
	}

	internal ILogger Logger
	{
		get;
	}

	internal ICheatEngineClientActivationCleanup Cleanup
	{
		get;
	}

	/// <summary>
	///     Keeps each resource as it is acquired so the plugin can signal failed enable to the SDK before rollback.
	///     On success the activation takes ownership of all three resources.
	/// </summary>
	internal sealed class Startup(CheatEnginePluginBuilder builder)
	{
		private ServiceProvider? _provider;
		private IServiceScope? _scope;

		internal ClientActivation Build()
		{
			_provider = builder.BuildServiceProvider();
			_scope = _provider.CreateScope();
			IServiceProvider services = _scope.ServiceProvider;

			// Plugins have no Generic Host startup. Force option validation before activating any domain or module.
			_ = services.GetRequiredService<IOptions<CheatEngineClientOptions>>().Value;
			ICheatEngineClient client = services.GetRequiredService<ICheatEngineClient>();
			ICheatEngineClientModule[] modules = [.. services.GetServices<ICheatEngineClientModule>()];
			ILogger<CheatEngineClientPlugin> logger = services.GetRequiredService<ILogger<CheatEngineClientPlugin>>();
			ICheatEngineClientActivationCleanup cleanup =
				services.GetRequiredService<ICheatEngineClientActivationCleanup>();

			return new ClientActivation(builder, _provider, _scope, client, modules, logger, cleanup);
		}

		/// <summary>Releases only acquired resources, in reverse order, without invoking module callbacks.</summary>
		internal List<Exception> Rollback()
		{
			List<Exception> failures = [];
			if (_scope is not null)
			{
				TryCleanup(failures, _scope.Dispose);
			}

			if (_provider is not null)
			{
				TryCleanup(failures, _provider.Dispose);
			}

			TryCleanup(failures, builder.ReleaseConfiguration);
			return failures;
		}

		private static void TryCleanup(List<Exception> failures, Action cleanup)
		{
			try
			{
				cleanup();
			}
			catch (Exception exception)
			{
				failures.Add(exception);
			}
		}
	}
}
