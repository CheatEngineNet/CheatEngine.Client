using CheatEngine.SDK.Annotations.Lua;

namespace LivePlugin.Qualification;

/// <summary>The one export of the Q19 probe module.</summary>
internal static partial class QualificationWorkerProbeFunctions
{
	/// <summary>The global the driver checks is absent after the worker's refused registration.</summary>
	internal const string ProbeGlobal = "cheatengine_client_qualification_worker_probe";

	/// <summary>Never callable in a qualification run: its registration from a worker is refused.</summary>
	[LuaFunction(ProbeGlobal)]
	public static string Probe()
	{
		return "worker-probe-registered";
	}
}
