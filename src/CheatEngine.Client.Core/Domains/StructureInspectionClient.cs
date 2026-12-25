using System.Collections.Immutable;

using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Dispatching;
using CheatEngine.Client.Inspection;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Inspection;

namespace CheatEngine.Client.Core.Domains;

/// <summary>Copies structure definitions during a single activation-scoped dispatch per read.</summary>
internal sealed class StructureInspectionClient(
	ICheatEngineDispatcher dispatcher,
	CoreLifetime lifetime,
	IStructureInspectionPort port) : IStructureInspectionClient
{
	private readonly InspectionReader _reader = new(dispatcher, lifetime);
	private readonly IStructureInspectionPort _port = port ?? throw new ArgumentNullException(nameof(port));

	public bool TryGetStructures(InspectionCollectionRequest request, out ImmutableArray<StructureInfo> structures,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		return _reader.TryCopy("StructureInspection.GetStructures", request, _port.GetStructures, out structures,
			out failure, cancellationToken);
	}

	public ImmutableArray<StructureInfo> GetStructures(InspectionCollectionRequest request,
		CancellationToken cancellationToken = default)
	{
		if (!TryGetStructures(request, out ImmutableArray<StructureInfo> structures, out CheatEngineFailure failure,
				cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return structures;
	}

	public bool TryReadElements(int structureIndex, int startIndex, InspectionCollectionRequest request,
		out StructureElementPage page, out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(structureIndex);
		ArgumentOutOfRangeException.ThrowIfNegative(startIndex);
		InspectionReader.ValidateRequest(request);
		return _reader.TryRead("StructureInspection.ReadElements", Read, out page, out failure, cancellationToken);

		InspectionStatus Read(out StructureElementPage result)
		{
			result = default;
			StructureElementInfo[] buffer = new StructureElementInfo[request.MaximumItems];
			InspectionStatus status = _port.ReadElements(structureIndex, startIndex, buffer,
				out StructureInfo header, out int count);
			if (status != InspectionStatus.Success)
			{
				return status;
			}

			// A partial page could leave the caller repeating the same cursor forever.
			if (header.ElementCount < startIndex || count != Math.Min(buffer.Length, header.ElementCount - startIndex))
			{
				return InspectionStatus.InvalidResult;
			}

			result = new StructureElementPage(header, startIndex, ImmutableArray.Create(buffer, 0, count));
			return InspectionStatus.Success;
		}
	}

	public StructureElementPage ReadElements(int structureIndex, int startIndex, InspectionCollectionRequest request,
		CancellationToken cancellationToken = default)
	{
		if (!TryReadElements(structureIndex, startIndex, request, out StructureElementPage page,
				out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return page;
	}
}
