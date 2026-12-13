using System.Collections.Immutable;

using CheatEngine.Client.Inspection;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Inspection;

using LivePlugin.Qualification.Harness;

namespace LivePlugin.Qualification;

internal static partial class QualificationScenarios
{
	/// <summary>Reads symbols and the disposable target's image membership with no debugger running.</summary>
	internal static string InspectionDetails()
	{
		return Guarded("inspection_details", static observation =>
		{
			if (!QualificationSession.TryGetActive(out QualificationSession.ActiveClient? active))
			{
				return Inactive(observation);
			}

			if (active.Services.GetService(typeof(IInspectionDetailsClient)) is not IInspectionDetailsClient details)
			{
				return observation.Boolean("ok", false).String("refusal", "NoInspectionDetailsService").Complete();
			}

			InspectionCollectionRequest limit = new(ModuleLimit);
			bool ready = details.TryGetSymbolsLoaded(out _, out CheatEngineFailure readyFailure);
			bool registered = details.TryGetRegisteredSymbols(limit, out _, out CheatEngineFailure registeredFailure);
			bool preferred = details.TryGetModulePreferences(limit, out _, out CheatEngineFailure preferenceFailure);
			bool lists = details.TryGetRegisteredSymbolLists(limit, out _, out CheatEngineFailure listsFailure);
			bool symbols = ready && registered && preferred;
			bool membership = active.Client.Inspection.TryGetModules(limit, null, out ImmutableArray<ModuleInfo> modules,
					out CheatEngineFailure membershipFailure) &&
				modules.FirstOrDefault(static module => module.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
					is { Name.Length: > 0 } image &&
				details.TryGetModuleMembership(image.BaseAddress, out ModuleMembership classification, out membershipFailure) &&
				classification.InModule;
			bool debugger = details.TryGetDebuggerObservation(out DebuggerObservation state, out CheatEngineFailure debuggerFailure) &&
				state is { IsDebugging: false, InterfaceCode: null, CanBreak: null, IsBroken: null, WasStepping: null };
			observation.Boolean("ok", symbols && lists && membership && debugger).Boolean("symbols", symbols)
				.Boolean("lists", lists).Boolean("membership", membership).Boolean("debugger", debugger);
			WriteInspectionFailure(observation, "readyFailure", readyFailure);
			WriteInspectionFailure(observation, "registeredFailure", registeredFailure);
			WriteInspectionFailure(observation, "preferenceFailure", preferenceFailure);
			WriteInspectionFailure(observation, "listsFailure", listsFailure);
			WriteInspectionFailure(observation, "membershipFailure", membershipFailure);
			WriteInspectionFailure(observation, "debuggerFailure", debuggerFailure);
			return observation.Complete();
		});
	}

	private static void WriteInspectionFailure(QualificationObservation observation, string name, CheatEngineFailure failure)
	{
		if (!failure.IsDefault)
		{
			observation.Failure(name, failure);
		}
	}
}
