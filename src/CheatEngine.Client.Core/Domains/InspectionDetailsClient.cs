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
	private const int MaximumItems = 65_536;
	private readonly ICheatEngineDispatcher _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
	private readonly CoreLifetime _lifetime = lifetime ?? throw new ArgumentNullException(nameof(lifetime));
	private readonly IInspectionDetailsPort _port = port ?? throw new ArgumentNullException(nameof(port));

	private delegate InspectionStatus ReadValue<T>(out T value);
	private delegate InspectionStatus CopyItems<T>(Span<T> destination, out int count);

	public bool TryGetSymbolsLoaded(out bool loaded,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		return TryRead("InspectionDetails.GetSymbolsLoaded", _port.GetSymbolsLoaded, out loaded,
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
		return TryCopy("InspectionDetails.GetRegisteredSymbols", request, _port.GetRegisteredSymbols, out symbols,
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
		return TryCopy("InspectionDetails.GetRegisteredSymbolLists", request, _port.GetRegisteredSymbolLists, out lists,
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
		return TryCopy("InspectionDetails.GetModulePreferences", request, _port.GetModulePreferences, out modules,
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
		return TryRead("InspectionDetails.GetModuleMembership", Read, out membership,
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
		return TryRead("InspectionDetails.GetDebuggerObservation", _port.GetDebuggerObservation, out observation,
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

	private bool TryCopy<T>(string operation, InspectionCollectionRequest request, CopyItems<T> copy,
		out ImmutableArray<T> items, out CheatEngineFailure failure, CancellationToken cancellationToken)
	{
		if (request.MaximumItems is < 1 or > MaximumItems)
		{
			throw new ArgumentOutOfRangeException(nameof(request), request.MaximumItems,
				"The item limit must be between 1 and 65,536.");
		}

		bool success = TryRead(operation, Read, out items, out failure, cancellationToken);
		if (!success)
		{
			items = [];
		}

		return success;

		InspectionStatus Read(out ImmutableArray<T> result)
		{
			result = [];
			T[] buffer = new T[request.MaximumItems];
			InspectionStatus status = copy(buffer, out int count);
			if (status != InspectionStatus.Success)
			{
				return status;
			}

			if (count < 0 || count > buffer.Length)
			{
				return InspectionStatus.InvalidResult;
			}

			result = ImmutableArray.Create(buffer, 0, count);
			return InspectionStatus.Success;
		}
	}

	private bool TryRead<T>(string operation, ReadValue<T> read, out T value, out CheatEngineFailure failure,
		CancellationToken cancellationToken)
	{
		_lifetime.ThrowIfDispatchRefused(operation);
		value = default!;
		T result = default!;
		InspectionStatus status = InspectionStatus.InvalidResult;
		if (!SdkBoundary.TryInvoke(_dispatcher, operation, () => status = read(out result),
				CheatEngineHostEffect.Unknown, _lifetime, out failure, cancellationToken) ||
			!InspectionClient.TryMap(status, operation, out failure))
		{
			return false;
		}

		value = result;
		return true;
	}
}
