using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Core.Domains;

internal sealed class SdkHostDiagnosticsPort : IHostDiagnosticsPort
{
	public InspectionStatus GetBreakpoints(Span<Address> destination, out int count)
	{
		return HostDiagnostics.TryGetBreakpoints(destination, out count);
	}

	public InspectionStatus GetDebuggerStarted(out bool started)
	{
		return HostDiagnostics.TryGetDebuggerStarted(out started);
	}

	public InspectionStatus GetDebuggerPaused(out bool paused)
	{
		return HostDiagnostics.TryGetDebuggerPaused(out paused);
	}

	public InspectionStatus GetSpeedFactor(out double factor)
	{
		return HostDiagnostics.TryGetSpeed(out factor);
	}

	public InspectionStatus GetDbvmInitialized(out bool initialized)
	{
		return HostDiagnostics.TryGetDbvmInitialized(out initialized);
	}
}
