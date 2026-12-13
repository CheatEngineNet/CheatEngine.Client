using System.Collections.Immutable;

using CheatEngine.Client.Assembly;
using CheatEngine.Client.Inspection;
using CheatEngine.Client.Processes;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Values;

using LivePlugin.Qualification.Harness;

namespace LivePlugin.Qualification;

internal static partial class QualificationScenarios
{
	/// <summary>Q49 uses only an empty comment slot in the disposable target. No text goes into the receipt.</summary>
	internal static string AssemblyComments(string symbolName)
	{
		return RunMutating("assembly_comments", (observation, active, processId) =>
		{
			if (!TryResolveDeclaredScratch(observation, active, symbolName, processId, out Address scratch))
			{
				return observation.Complete();
			}

			const string Marker = "Client Q49 · λ";
			if (active.Services.GetService(typeof(IAssemblyCommentClient)) is not IAssemblyCommentClient comments ||
				!comments.TryGetComment(scratch, out string original, out _) || original.Length != 0)
			{
				return observation.Boolean("ok", false).String("refusal", "NoEmptyCommentSlot").Complete();
			}

			bool roundTrip;
			bool restored = false;
			try
			{
				roundTrip = comments.TrySetComment(scratch, Marker, out _) &&
							comments.TryGetComment(scratch, out string observed, out _) && observed == Marker;
			}
			finally
			{
				// Even a failed edit might have reached the host. Never erase another editor's text.
				if (active.Client.Processes.TryRefresh(out ProcessSnapshot selected, out _) &&
					selected.Id.Value == processId && comments.TryGetComment(scratch, out string current, out _))
				{
					restored = current.Length == 0 || (current == Marker && comments.TryClearComment(scratch, out _) &&
						comments.TryGetComment(scratch, out string after, out _) && after.Length == 0);
				}
			}

			return observation.Boolean("ok", roundTrip && restored).Boolean("roundTrip", roundTrip)
				.Boolean("restored", restored).Complete();
		});
	}

	/// <summary>Q50 observes a fresh sandbox. Report only query outcomes, never addresses or host settings.</summary>
	internal static string HostStatus()
	{
		return Guarded("host_status", static observation =>
		{
			if (!QualificationSession.TryGetActive(out QualificationSession.ActiveClient? active))
			{
				return Inactive(observation);
			}

			if (active.Services.GetService(typeof(IHostDiagnosticsClient)) is not IHostDiagnosticsClient diagnostics)
			{
				return observation.Boolean("ok", false).String("refusal", "NoDiagnosticsService").Complete();
			}

			bool idle = diagnostics.TryGetDebuggerStarted(out bool started, out _) && !started;
			bool running = diagnostics.TryGetDebuggerPaused(out bool paused, out _) && !paused;
			bool copied = diagnostics.TryGetBreakpoints(new InspectionCollectionRequest(16),
				out ImmutableArray<Address> points, out CheatEngineFailure failure);
			bool noBreakpoints = copied ? points.IsEmpty : failure.Kind == CheatEngineFailureKind.NotFound;
			bool speed = diagnostics.TryGetSpeedFactor(out double factor, out _) && double.IsFinite(factor);
			bool dbvm = diagnostics.TryGetDbvmInitialized(out _, out _);
			bool stillIdle = diagnostics.TryGetDebuggerStarted(out bool after, out _) && !after;
			return observation.Boolean("ok", idle && running && noBreakpoints && stillIdle && speed && dbvm)
				.Boolean("debuggerIdle", idle && running && stillIdle).Boolean("noBreakpoints", noBreakpoints)
				.Boolean("speedRead", speed).Boolean("dbvmRead", dbvm).Complete();
		});
	}
}
