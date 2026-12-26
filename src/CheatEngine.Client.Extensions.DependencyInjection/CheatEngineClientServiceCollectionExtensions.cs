using CheatEngine.Client.Allocations;
using CheatEngine.Client.Assembly;
using CheatEngine.Client.Core;
using CheatEngine.Client.Core.Dispatching;
using CheatEngine.Client.Core.Domains;
using CheatEngine.Client.Core.Domains.Allocations;
using CheatEngine.Client.Core.Domains.Assembly;
using CheatEngine.Client.Core.Domains.ValueScanning;
using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Debugging;
using CheatEngine.Client.Dispatching;
using CheatEngine.Client.Events;
using CheatEngine.Client.Inspection;
using CheatEngine.Client.Lua;
using CheatEngine.Client.Memory;
using CheatEngine.Client.Processes;
using CheatEngine.Client.Runtime;
using CheatEngine.Client.Scanning;
using CheatEngine.Client.Tables;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CheatEngine.Client.Extensions.DependencyInjection;

/// <summary>Registers the high-level Cheat Engine client without building a nested service provider.</summary>
/// <remarks>
///     This package is the composition layer of CheatEngine.Client.Hosting: <c>CheatEnginePluginBuilder</c> calls
///     <c>AddCheatEngineClient</c> once for each activation provider, which Hosting builds, validates and disposes around
///     one Cheat Engine enable epoch. Only Hosting supplies the context for that enable. Resolving a Client from an
///     unrelated provider fails even while another plugin is active.
/// </remarks>
public static class CheatEngineClientServiceCollectionExtensions
{
	/// <summary>Adds the client options, their validators, logging, and explicit Client service registrations.</summary>
	/// <param name="services">The service collection of the activation provider.</param>
	/// <returns>The builder of the Client registrations, to add modules and opt-ins.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="services" /> is <see langword="null" />.</exception>
	/// <remarks>No memory codec is registered: a codec is an application service passed with each codec request.</remarks>
	public static CheatEngineClientBuilder AddCheatEngineClient(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddLogging();
		services.AddOptions<CheatEngineClientOptions>();
		services.TryAddEnumerable(
			ServiceDescriptor
				.Singleton<IValidateOptions<CheatEngineClientOptions>, ValidateCheatEngineClientOptions>());
		services.TryAddEnumerable(
			ServiceDescriptor
				.Singleton<IValidateOptions<CheatEngineClientOptions>, CheatEngineClientOptionsSemanticValidator>());
		AddActivationServices(services);
		AddRuntimeAndProcesses(services);
		AddMemoryAndScanning(services);
		AddInspectionAndTables(services);
		AddDevelopmentServices(services);
		AddLuaAndClient(services);

		return new CheatEngineClientBuilder(services);
	}

	/// <summary>Adds the client and binds its options from the default client section.</summary>
	/// <param name="services">The service collection of the activation provider.</param>
	/// <param name="configuration">
	///     The configuration whose <see cref="CheatEngineClientOptions.ConfigurationSectionName" /> section is bound.
	/// </param>
	/// <returns>The builder of the Client registrations, to add modules and opt-ins.</returns>
	/// <exception cref="ArgumentNullException">
	///     <paramref name="services" /> or <paramref name="configuration" /> is <see langword="null" />.
	/// </exception>
	public static CheatEngineClientBuilder AddCheatEngineClient(
		this IServiceCollection services,
		IConfiguration configuration)
	{
		ArgumentNullException.ThrowIfNull(configuration);
		return services.AddCheatEngineClient().BindConfiguration(configuration);
	}

	/// <summary>Adds the client and binds its options from an explicitly selected configuration section.</summary>
	/// <param name="services">The service collection of the activation provider.</param>
	/// <param name="section">The configuration section bound to the options.</param>
	/// <returns>The builder of the Client registrations, to add modules and opt-ins.</returns>
	/// <exception cref="ArgumentNullException">
	///     <paramref name="services" /> or <paramref name="section" /> is <see langword="null" />.
	/// </exception>
	public static CheatEngineClientBuilder AddCheatEngineClient(
		this IServiceCollection services,
		IConfigurationSection section)
	{
		ArgumentNullException.ThrowIfNull(section);
		return services.AddCheatEngineClient().BindConfiguration(section);
	}

	/// <summary>Adds the client and applies a programmatic options configuration.</summary>
	/// <param name="services">The service collection of the activation provider.</param>
	/// <param name="configure">Configures the options of every activation.</param>
	/// <returns>The builder of the Client registrations, to add modules and opt-ins.</returns>
	/// <exception cref="ArgumentNullException">
	///     <paramref name="services" /> or <paramref name="configure" /> is <see langword="null" />.
	/// </exception>
	public static CheatEngineClientBuilder AddCheatEngineClient(
		this IServiceCollection services,
		Action<CheatEngineClientOptions> configure)
	{
		ArgumentNullException.ThrowIfNull(configure);
		return services.AddCheatEngineClient().Configure(configure);
	}

	private static void AddActivationServices(IServiceCollection services)
	{
		// Hosting supplies one context for this provider. Never fall back to another plugin's active context.
		services.TryAddSingleton<LoggerCoreDiagnostics>(static serviceProvider =>
			new LoggerCoreDiagnostics(serviceProvider.GetRequiredService<ILoggerFactory>()));
		services.TryAddSingleton<CoreLifetime>(static serviceProvider =>
			CoreLifetime.Capture(serviceProvider.GetService<ICoreLifetimeContext>(),
				serviceProvider.GetRequiredService<LoggerCoreDiagnostics>()));
		services.TryAddSingleton<ICheatEngineClientActivationCleanup>(static serviceProvider =>
			new CheatEngineClientActivationCleanup(serviceProvider.GetRequiredService<CoreLifetime>()));
		services.TryAddSingleton<CoreClientPolicy>(static serviceProvider =>
		{
			CheatEngineClientOptions options =
				serviceProvider.GetRequiredService<IOptions<CheatEngineClientOptions>>().Value;
			bool enableUnsafeLuaExecution = serviceProvider
				.GetService<UnsafeLuaExecutionRegistration>()?
				.IsEnabled == true;
			bool enableAutoAssemblerPatches = serviceProvider
				.GetService<AutoAssemblerPatchesRegistration>()?
				.IsEnabled == true;
			return new CoreClientPolicy(options.AllowedTableRoots, enableUnsafeLuaExecution,
				enableAutoAssemblerPatches);
		});

		AddService<ICheatEngineDispatcher, SdkMainThreadDispatcher>(services, static serviceProvider =>
			new SdkMainThreadDispatcher(serviceProvider.GetRequiredService<CoreLifetime>()));
	}

	private static void AddRuntimeAndProcesses(IServiceCollection services)
	{
		services.TryAddSingleton<IProcessHost>(static _ => new LocalProcessHost());
		services.TryAddSingleton<IRuntimeObservationPort>(SdkRuntimeObservationPort.Instance);
		services.TryAddSingleton<IProcessSelectionPort>(SdkProcessSelectionPort.Instance);

		AddService<ICheatEngineRuntime, RuntimeClient>(services, static serviceProvider =>
			new RuntimeClient(
				serviceProvider.GetRequiredService<SdkMainThreadDispatcher>(),
				serviceProvider.GetRequiredService<CoreLifetime>(),
				serviceProvider.GetRequiredService<CoreClientPolicy>(),
				serviceProvider.GetRequiredService<IRuntimeObservationPort>()));

		AddService<IProcessClient, ProcessClient>(services, static serviceProvider =>
			new ProcessClient(
				serviceProvider.GetRequiredService<SdkMainThreadDispatcher>(),
				serviceProvider.GetRequiredService<IProcessHost>(),
				serviceProvider.GetRequiredService<IRuntimeObservationPort>(),
				serviceProvider.GetRequiredService<IProcessSelectionPort>(),
				serviceProvider.GetRequiredService<CoreLifetime>()));
	}

	private static void AddMemoryAndScanning(IServiceCollection services)
	{
		services.TryAddSingleton<IMemoryCodecContextPort>(SdkMemoryCodecContextPort.Instance);
		services.TryAddSingleton<IAobScanPort>(static _ => new SdkAobScanPort());
		services.TryAddSingleton<IValueScanPort>(SdkValueScanPort.Instance);
		services.TryAddSingleton<IAllocationPort>(SdkAllocationPort.Instance);
		services.TryAddSingleton<IInstructionPort>(SdkInstructionPort.Instance);

		AddService<IMemoryClient, MemoryClient>(services, static serviceProvider =>
			new MemoryClient(
				serviceProvider.GetRequiredService<SdkMainThreadDispatcher>(),
				serviceProvider.GetRequiredService<CoreLifetime>(),
				serviceProvider.GetRequiredService<IMemoryCodecContextPort>(),
				serviceProvider.GetRequiredService<IOptions<CheatEngineClientOptions>>().Value.MemoryResourceLimits));

		AddService<IPatternScanner, PatternScanner>(services, static serviceProvider =>
			new PatternScanner(serviceProvider.GetRequiredService<SdkMainThreadDispatcher>(),
				serviceProvider.GetRequiredService<IAobScanPort>()));

		AddService<IValueScanner, ValueScanner>(services, static serviceProvider =>
			new ValueScanner(serviceProvider.GetRequiredService<SdkMainThreadDispatcher>(),
				serviceProvider.GetRequiredService<ProcessClient>(),
				serviceProvider.GetRequiredService<IValueScanPort>()));

		AddService<IAllocationClient, AllocationClient>(services, static serviceProvider =>
			new AllocationClient(serviceProvider.GetRequiredService<SdkMainThreadDispatcher>(),
				serviceProvider.GetRequiredService<ProcessClient>(),
				serviceProvider.GetRequiredService<IAllocationPort>()));

		AddService<IAssemblyClient, AssemblyClient>(services, static serviceProvider =>
			new AssemblyClient(
				serviceProvider.GetRequiredService<SdkMainThreadDispatcher>(),
				serviceProvider.GetRequiredService<CoreLifetime>(),
				serviceProvider.GetRequiredService<IOptions<CheatEngineClientOptions>>().Value.MemoryResourceLimits,
				serviceProvider.GetRequiredService<IInstructionPort>()));
	}

	private static void AddDevelopmentServices(IServiceCollection services)
	{
		services.TryAddSingleton<ITableDetailsPort>(static _ => new SdkTableDetailsPort());
		services.TryAddSingleton<IInspectionDetailsPort>(static _ => new SdkInspectionDetailsPort());
		services.TryAddSingleton<IStructureInspectionPort>(static _ => new SdkStructureInspectionPort());
		services.TryAddSingleton<IInstructionDetailsPort>(static _ => new SdkInstructionDetailsPort());
		services.TryAddSingleton<IDebuggerPort>(static _ => new SdkDebuggerPort());

		AddService<ITableDetailsClient, TableDetailsClient>(services, static provider =>
			new TableDetailsClient(provider.GetRequiredService<TableClient>(), provider.GetRequiredService<ITableDetailsPort>()));
		AddService<IInspectionDetailsClient, InspectionDetailsClient>(services, static provider =>
			new InspectionDetailsClient(provider.GetRequiredService<SdkMainThreadDispatcher>(),
				provider.GetRequiredService<CoreLifetime>(), provider.GetRequiredService<IInspectionDetailsPort>()));
		AddService<IStructureInspectionClient, StructureInspectionClient>(services, static provider =>
			new StructureInspectionClient(provider.GetRequiredService<SdkMainThreadDispatcher>(),
				provider.GetRequiredService<CoreLifetime>(), provider.GetRequiredService<IStructureInspectionPort>()));
		AddService<IInstructionDetailsClient, InstructionDetailsClient>(services, static provider =>
			new InstructionDetailsClient(provider.GetRequiredService<SdkMainThreadDispatcher>(),
				provider.GetRequiredService<CoreLifetime>(),
				provider.GetRequiredService<IOptions<CheatEngineClientOptions>>().Value.MemoryResourceLimits,
				provider.GetRequiredService<IInstructionDetailsPort>()));
		AddService<IPluginEventsClient, PluginEventsClient>(services, static provider =>
			new PluginEventsClient(provider.GetRequiredService<SdkMainThreadDispatcher>(),
				provider.GetRequiredService<CoreLifetime>(), provider.GetRequiredService<TableClient>()));
		AddService<ILocalDebuggerClient, LocalDebuggerClient>(services, static provider =>
			new LocalDebuggerClient(provider.GetRequiredService<SdkMainThreadDispatcher>(),
				provider.GetRequiredService<CoreLifetime>(), provider.GetRequiredService<IDebuggerPort>()));
	}

	private static void AddInspectionAndTables(IServiceCollection services)
	{
		services.TryAddSingleton<IHostDiagnosticsPort>(static _ => new SdkHostDiagnosticsPort());
		services.TryAddSingleton<IAssemblyCommentPort>(SdkInstructionPort.Instance);

		AddService<IHostDiagnosticsClient, HostDiagnosticsClient>(services, static serviceProvider =>
			new HostDiagnosticsClient(
				serviceProvider.GetRequiredService<SdkMainThreadDispatcher>(),
				serviceProvider.GetRequiredService<CoreLifetime>(),
				serviceProvider.GetRequiredService<IHostDiagnosticsPort>()));

		AddService<IAssemblyCommentClient, AssemblyCommentClient>(services, static serviceProvider =>
			new AssemblyCommentClient(
				serviceProvider.GetRequiredService<SdkMainThreadDispatcher>(),
				serviceProvider.GetRequiredService<CoreLifetime>(),
				serviceProvider.GetRequiredService<IOptions<CheatEngineClientOptions>>().Value.MemoryResourceLimits,
				serviceProvider.GetRequiredService<IAssemblyCommentPort>()));

		services.TryAddSingleton<IInspectionPort>(static _ => new SdkInspectionPort());
		services.TryAddSingleton<ITableRecordMutationPort>(static _ => new SdkTableRecordMutationPort());
		services.TryAddSingleton<ITableFilePort>(SdkTableFilePort.Instance);
		AddService<ITableRecordLookupPort, SdkTableRecordLookupPort>(services,
			static _ => new SdkTableRecordLookupPort());
		services.TryAddSingleton<ITableHierarchyPort>(static serviceProvider =>
			serviceProvider.GetRequiredService<SdkTableRecordLookupPort>());

		AddService<IInspectionClient, InspectionClient>(services, static serviceProvider =>
			new InspectionClient(
				serviceProvider.GetRequiredService<SdkMainThreadDispatcher>(),
				serviceProvider.GetRequiredService<CoreLifetime>(),
				serviceProvider.GetRequiredService<IInspectionPort>()));

		AddService<ITableClient, TableClient>(services, static serviceProvider =>
			new TableClient(
				serviceProvider.GetRequiredService<SdkMainThreadDispatcher>(),
				serviceProvider.GetRequiredService<CoreClientPolicy>(),
				serviceProvider.GetRequiredService<ITableRecordMutationPort>(),
				serviceProvider.GetRequiredService<CoreLifetime>(),
				serviceProvider.GetRequiredService<ITableRecordLookupPort>(),
				serviceProvider.GetRequiredService<ITableFilePort>(),
				serviceProvider.GetRequiredService<ITableHierarchyPort>()));
	}

	private static void AddLuaAndClient(IServiceCollection services)
	{
		AddService<ILuaClient, LuaClient>(services, static serviceProvider =>
			new LuaClient(
				serviceProvider.GetRequiredService<SdkMainThreadDispatcher>(),
				serviceProvider.GetRequiredService<CoreLifetime>()));

		AddService<ICheatEngineClient, CheatEngineClient>(services, static serviceProvider =>
		{
			CoreLifetime lifetime = serviceProvider.GetRequiredService<CoreLifetime>();
			ICheatEngineRuntime runtime = serviceProvider.GetRequiredService<ICheatEngineRuntime>();
			ICheatEngineDispatcher dispatcher = serviceProvider.GetRequiredService<ICheatEngineDispatcher>();
			IProcessClient processes = serviceProvider.GetRequiredService<IProcessClient>();
			IMemoryClient memory = serviceProvider.GetRequiredService<IMemoryClient>();
			IPatternScanner patterns = serviceProvider.GetRequiredService<IPatternScanner>();
			IValueScanner scans = serviceProvider.GetRequiredService<IValueScanner>();
			IInspectionClient inspection = serviceProvider.GetRequiredService<IInspectionClient>();
			ITableClient tables = serviceProvider.GetRequiredService<ITableClient>();
			ILuaClient lua = serviceProvider.GetRequiredService<ILuaClient>();
			IAllocationClient allocations = serviceProvider.GetRequiredService<IAllocationClient>();
			IAssemblyClient assembly = serviceProvider.GetRequiredService<IAssemblyClient>();

			return new CheatEngineClient(
				lifetime,
				new CheatEngineClientRuntimeServices(runtime, dispatcher),
				new CheatEngineClientDomainServices(
					processes,
					memory,
					patterns,
					scans,
					inspection,
					tables,
					lua,
					allocations,
					assembly));
		});
	}

	// Internal consumers and the public contract share one implementation per enable. Honor explicit overrides.
	private static void AddService<TContract, TImplementation>(
		IServiceCollection services, Func<IServiceProvider, TImplementation> create)
		where TContract : class
		where TImplementation : class, TContract
	{
		services.TryAddSingleton<TImplementation>(create);
		services.TryAddSingleton<TContract>(static provider => provider.GetRequiredService<TImplementation>());
	}
}
