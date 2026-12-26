using System.Collections.Immutable;

using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Dispatching;
using CheatEngine.Client.Inspection;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Core.Domains;

/// <summary>Dispatches bounded read-only inspection requests on the active plugin thread.</summary>
internal sealed class InspectionDetailsClient(
	ICheatEngineDispatcher dispatcher,
	CoreLifetime lifetime,
	IInspectionDetailsPort port) : IInspectionDetailsClient
{
	private readonly InspectionReader _reader = new(dispatcher, lifetime);
	private readonly IInspectionDetailsPort _port = port ?? throw new ArgumentNullException(nameof(port));

	public bool TryGetSymbolsLoaded(out bool loaded,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		return _reader.TryRead("InspectionDetails.GetSymbolsLoaded", _port.GetSymbolsLoaded, out loaded,
			out failure, cancellationToken);
	}

	public bool GetSymbolsLoaded(CancellationToken cancellationToken = default)
	{
		if (!TryGetSymbolsLoaded(out bool loaded,
				out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return loaded;
	}

	public bool TryGetRegisteredSymbols(InspectionCollectionRequest request,
		out ImmutableArray<RegisteredSymbolInfo> symbols,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		return _reader.TryCopy("InspectionDetails.GetRegisteredSymbols", request, _port.GetRegisteredSymbols, out symbols,
			out failure, cancellationToken);
	}

	public ImmutableArray<RegisteredSymbolInfo> GetRegisteredSymbols(InspectionCollectionRequest request,
		CancellationToken cancellationToken = default)
	{
		if (!TryGetRegisteredSymbols(request, out ImmutableArray<RegisteredSymbolInfo> symbols,
				out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return symbols;
	}

	public bool TryGetRegisteredSymbolLists(InspectionCollectionRequest request,
		out ImmutableArray<RegisteredSymbolListInfo> lists,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		return _reader.TryCopy("InspectionDetails.GetRegisteredSymbolLists", request, _port.GetRegisteredSymbolLists, out lists,
			out failure, cancellationToken);
	}

	public ImmutableArray<RegisteredSymbolListInfo> GetRegisteredSymbolLists(InspectionCollectionRequest request,
		CancellationToken cancellationToken = default)
	{
		if (!TryGetRegisteredSymbolLists(request, out ImmutableArray<RegisteredSymbolListInfo> lists,
				out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return lists;
	}

	public bool TryGetModulePreferences(InspectionCollectionRequest request,
		out ImmutableArray<string> modules,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		return _reader.TryCopy("InspectionDetails.GetModulePreferences", request, _port.GetModulePreferences, out modules,
			out failure, cancellationToken);
	}

	public ImmutableArray<string> GetModulePreferences(InspectionCollectionRequest request,
		CancellationToken cancellationToken = default)
	{
		if (!TryGetModulePreferences(request, out ImmutableArray<string> modules,
				out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return modules;
	}

	public bool TryGetModuleMembership(Address address, out ModuleMembership membership,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		return _reader.TryRead("InspectionDetails.GetModuleMembership", Read, out membership,
			out failure, cancellationToken);

		InspectionStatus Read(out ModuleMembership result)
		{
			return _port.GetModuleMembership(address, out result);
		}
	}

	public ModuleMembership GetModuleMembership(Address address, CancellationToken cancellationToken = default)
	{
		if (!TryGetModuleMembership(address, out ModuleMembership membership,
				out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return membership;
	}

	public bool TryGetDebuggerObservation(out DebuggerObservation observation,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		return _reader.TryRead("InspectionDetails.GetDebuggerObservation", _port.GetDebuggerObservation, out observation,
			out failure, cancellationToken);
	}

	public DebuggerObservation GetDebuggerObservation(CancellationToken cancellationToken = default)
	{
		if (!TryGetDebuggerObservation(out DebuggerObservation observation,
				out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return observation;
	}
}
