using System.Collections.Immutable;
using System.Text;

using CheatEngine.Client.Results;
using CheatEngine.Client.Tables;
using CheatEngine.SDK.Engine.AddressList;
using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Tables;

namespace CheatEngine.Client.Core.Domains;

/// <summary>Bounded read-only metadata, sharing the table service's lifecycle and stale identifier checks.</summary>
internal sealed class TableDetailsClient(TableClient tables, ITableDetailsPort port) : ITableDetailsClient
{
	private static readonly UTF8Encoding SNameEncoding = new(false, true);
	private readonly TableClient _tables = tables ?? throw new ArgumentNullException(nameof(tables));
	private readonly ITableDetailsPort _port = port ?? throw new ArgumentNullException(nameof(port));

	private delegate InspectionStatus ReadValue<T>(out T value);

	public bool TryGetLoadedTableVersion(out int version, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default)
	{
		return TryRead("TableDetails.GetLoadedTableVersion", null,
			_port.GetLoadedTableVersion,
			out version, out failure, cancellationToken);
	}

	public int GetLoadedTableVersion(CancellationToken cancellationToken = default)
	{
		if (!TryGetLoadedTableVersion(out int version, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return version;
	}

	public bool TryGetChildCount(MemoryRecordId id, out int count, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default)
	{
		return TryRead("TableDetails.GetChildCount", id,
			(out int result) => _port.GetChildCount(id, out result),
			out count, out failure, cancellationToken);
	}

	public int GetChildCount(MemoryRecordId id, CancellationToken cancellationToken = default)
	{
		if (!TryGetChildCount(id, out int count, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return count;
	}

	public bool TryGetScript(MemoryRecordId id, int maximumBytes, out string? script,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumBytes, MemoryRecord.MaximumScriptBytes);

		return TryRead("TableDetails.GetScript", id,
			(out string? result) => _port.GetScript(id, maximumBytes, out result),
			out script, out failure, cancellationToken);
	}

	public string? GetScript(MemoryRecordId id, int maximumBytes, CancellationToken cancellationToken = default)
	{
		if (!TryGetScript(id, maximumBytes, out string? script, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return script;
	}

	public bool TryGetOffsets(MemoryRecordId id, MemoryRecordCollectionRequest request,
		out ImmutableArray<MemoryRecordOffset> offsets, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default)
	{
		if (request.MaximumItems is < 1 or > 256)
		{
			throw new ArgumentOutOfRangeException(nameof(request), request.MaximumItems, "Allow between 1 and 256 offsets.");
		}

		if (TryRead("TableDetails.GetOffsets", id,
				(out ImmutableArray<MemoryRecordOffset> result) => _port.GetOffsets(id, request, out result),
				out offsets, out failure, cancellationToken))
		{
			if (!offsets.IsDefault && offsets.Length <= request.MaximumItems)
			{
				return true;
			}

			InspectionClient.TryMap(InspectionStatus.InvalidResult, "TableDetails.GetOffsets", out failure);
		}

		offsets = [];
		return false;
	}

	public ImmutableArray<MemoryRecordOffset> GetOffsets(MemoryRecordId id, MemoryRecordCollectionRequest request,
		CancellationToken cancellationToken = default)
	{
		if (!TryGetOffsets(id, request, out ImmutableArray<MemoryRecordOffset> offsets, out CheatEngineFailure failure,
				cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return offsets;
	}

	public bool TryGetGroupKind(MemoryRecordId id, out MemoryRecordGrouping kind, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default)
	{
		return TryRead("TableDetails.GetGroupKind", id,
			(out MemoryRecordGrouping result) => _port.GetGroupKind(id, out result),
			out kind, out failure, cancellationToken);
	}

	public MemoryRecordGrouping GetGroupKind(MemoryRecordId id, CancellationToken cancellationToken = default)
	{
		if (!TryGetGroupKind(id, out MemoryRecordGrouping kind, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return kind;
	}

	public bool TryGetDiagnostics(MemoryRecordId id, out MemoryRecordDiagnostics recordStatus, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default)
	{
		return TryRead("TableDetails.GetDiagnostics", id,
			(out MemoryRecordDiagnostics result) => _port.GetDiagnostics(id, out result),
			out recordStatus, out failure, cancellationToken);
	}

	public MemoryRecordDiagnostics GetDiagnostics(MemoryRecordId id, CancellationToken cancellationToken = default)
	{
		if (!TryGetDiagnostics(id, out MemoryRecordDiagnostics recordStatus, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return recordStatus;
	}

	public bool TryFindAttachment(string name, out TableAttachmentInfo attachment, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(name);
		if (name.Length > CheatTableFiles.MaximumAttachmentNameBytes || name.Contains('\0') ||
			SNameEncoding.GetByteCount(name) > CheatTableFiles.MaximumAttachmentNameBytes)
		{
			throw new ArgumentException("Expected a bounded embedded file name without NUL characters.", nameof(name));
		}

		return TryRead("TableDetails.FindAttachment", null,
			(out TableAttachmentInfo result) => _port.FindAttachment(name, out result),
			out attachment, out failure, cancellationToken);
	}

	public TableAttachmentInfo FindAttachment(string name, CancellationToken cancellationToken = default)
	{
		if (!TryFindAttachment(name, out TableAttachmentInfo attachment, out CheatEngineFailure failure,
				cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return attachment;
	}

	private bool TryRead<T>(string operation, MemoryRecordId? id, ReadValue<T> read, out T value,
		out CheatEngineFailure failure, CancellationToken cancellationToken)
	{
		value = default!;
		T captured = default!;
		InspectionStatus status = InspectionStatus.InvalidResult;
		if (!_tables.TryDispatchDetails(operation, id, () => status = read(out captured), out failure, cancellationToken)
			|| !InspectionClient.TryMap(status, operation, out failure))
		{
			return false;
		}

		value = captured;
		return true;
	}
}
