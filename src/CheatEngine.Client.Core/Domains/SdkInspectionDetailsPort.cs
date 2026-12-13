using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Core.Domains;

internal sealed class SdkInspectionDetailsPort : IInspectionDetailsPort
{
	public InspectionStatus GetSymbolsLoaded(out bool loaded)
	{
		return InspectionDetails.TryGetSymbolsLoaded(out loaded);
	}

	public InspectionStatus GetRegisteredSymbols(Span<RegisteredSymbolInfo> destination, out int count)
	{
		return InspectionDetails.TryGetRegisteredSymbols(destination, out count);
	}

	public InspectionStatus GetRegisteredSymbolLists(Span<RegisteredSymbolListInfo> destination, out int count)
	{
		return InspectionDetails.TryGetRegisteredSymbolLists(destination, out count);
	}

	public InspectionStatus GetModulePreferences(Span<string> destination, out int count)
	{
		return InspectionDetails.TryGetModulePreferences(destination, out count);
	}

	public InspectionStatus GetModuleMembership(Address address, out ModuleMembership membership)
	{
		return InspectionDetails.TryGetModuleMembership(address, out membership);
	}

	public InspectionStatus GetDebuggerObservation(out DebuggerObservation observation)
	{
		return InspectionDetails.TryGetDebuggerObservation(out observation);
	}
}
