using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.SDK.Hosting.Context;

namespace CheatEngine.Client.Hosting;

/// <summary>Exposes the lifetime of one SDK callback context without looking up a later activation.</summary>
internal sealed class PluginContextAdapter(PluginContext context) : ICoreLifetimeContext
{
	internal PluginContext Context
	{
		get;
	} = context;

	public long Epoch => Context.Epoch;

	public CancellationToken Stopping => Context.ShutdownToken;

	public bool IsCurrent => Context.IsCurrent;

	public bool IsMainThread => Context.IsMainThread;
}
