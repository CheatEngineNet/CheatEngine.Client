using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Core.Domains;

/// <summary>Explicit host queries. Resolving this port must not probe the debugger, speed or DBVM.</summary>
internal interface IHostDiagnosticsPort
{
	public InspectionStatus GetBreakpoints(Span<Address> destination, out int count);
	public InspectionStatus GetDebuggerStarted(out bool started);
	public InspectionStatus GetDebuggerPaused(out bool paused);
	public InspectionStatus GetSpeedFactor(out double factor);
	public InspectionStatus GetDbvmInitialized(out bool initialized);
}
