using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Core.Domains;

/// <summary>Typed SDK queries. Resolving the port does not probe CE.</summary>
internal interface IInspectionDetailsPort
{
	public InspectionStatus GetSymbolsLoaded(out bool loaded);

	public InspectionStatus GetRegisteredSymbols(Span<RegisteredSymbolInfo> destination, out int count);

	public InspectionStatus GetRegisteredSymbolLists(Span<RegisteredSymbolListInfo> destination, out int count);

	public InspectionStatus GetModulePreferences(Span<string> destination, out int count);

	public InspectionStatus GetModuleMembership(Address address, out ModuleMembership membership);

	public InspectionStatus GetDebuggerObservation(out DebuggerObservation observation);
}
