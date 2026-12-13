using System.Collections.Immutable;

using CheatEngine.Client.Tables;
using CheatEngine.SDK.Engine.AddressList;
using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Tables;

namespace CheatEngine.Client.Core.Domains;

/// <summary>Reads the current list once per query. No borrowed handles cross the dispatch boundary.</summary>
internal sealed class SdkTableDetailsPort : ITableDetailsPort
{
	public InspectionStatus GetLoadedTableVersion(out int version)
	{
		version = default;
		if (!AddressListAccess.TryGetCurrent(out AddressList list))
		{
			return InspectionStatus.GlobalUnavailable;
		}

		return list.TryGetLoadedTableVersion(out version) ? InspectionStatus.Success : InspectionStatus.InvalidResult;
	}

	public InspectionStatus GetChildCount(MemoryRecordId id, out int count)
	{
		count = default;
		InspectionStatus status = Lookup(id, out MemoryRecord record);
		if (status != InspectionStatus.Success)
		{
			return status;
		}

		return record.TryGetChildCount(out count) ? InspectionStatus.Success : InspectionStatus.InvalidResult;
	}

	public InspectionStatus GetScript(MemoryRecordId id, int maximumBytes, out string? script)
	{
		script = null;
		InspectionStatus status = Lookup(id, out MemoryRecord record);
		return status == InspectionStatus.Success ? record.TryReadScript(maximumBytes, out script) : status;
	}

	public InspectionStatus GetOffsets(MemoryRecordId id, MemoryRecordCollectionRequest request,
		out ImmutableArray<MemoryRecordOffset> offsets)
	{
		offsets = [];
		InspectionStatus status = Lookup(id, out MemoryRecord record);
		if (status != InspectionStatus.Success)
		{
			return status;
		}

		return CopyOffsets(record, request,
			static (MemoryRecord item, out int count) => item.TryGetOffsetCount(out count),
			static (MemoryRecord item, int index, out MemoryRecordOffset offset) => item.TryReadOffset(index, out offset),
			out offsets);
	}

	internal delegate bool ReadCount<in T>(T source, out int count);
	internal delegate InspectionStatus ReadOffset<in T>(T source, int index, out MemoryRecordOffset offset);

	// Keep the borrowed record on this call's stack. Static readers need no closure or boxed record.
	internal static InspectionStatus CopyOffsets<T>(T source, MemoryRecordCollectionRequest request,
		ReadCount<T> readCount, ReadOffset<T> readOffset, out ImmutableArray<MemoryRecordOffset> offsets)
	{
		offsets = [];
		if (!readCount(source, out int count) || count < 0)
		{
			return InspectionStatus.InvalidResult;
		}

		if (count > request.MaximumItems)
		{
			return InspectionStatus.DestinationTooSmall;
		}

		ImmutableArray<MemoryRecordOffset>.Builder copy = ImmutableArray.CreateBuilder<MemoryRecordOffset>(count);
		for (int index = 0; index < count; index++)
		{
			InspectionStatus status = readOffset(source, index, out MemoryRecordOffset offset);
			if (status != InspectionStatus.Success)
			{
				return status == InspectionStatus.NotFound ? InspectionStatus.InvalidResult : status;
			}

			copy.Add(offset);
		}

		if (!readCount(source, out int after) || count != after)
		{
			return InspectionStatus.InvalidResult;
		}

		offsets = copy.MoveToImmutable();
		return InspectionStatus.Success;
	}

	public InspectionStatus GetGroupKind(MemoryRecordId id, out MemoryRecordGrouping kind)
	{
		kind = default;
		InspectionStatus status = Lookup(id, out MemoryRecord record);
		if (status != InspectionStatus.Success)
		{
			return status;
		}

		return record.TryGetGroupKind(out kind) ? InspectionStatus.Success : InspectionStatus.InvalidResult;
	}

	public InspectionStatus GetDiagnostics(MemoryRecordId id, out MemoryRecordDiagnostics recordStatus)
	{
		recordStatus = default;
		InspectionStatus status = Lookup(id, out MemoryRecord record);
		if (status != InspectionStatus.Success)
		{
			return status;
		}

		return record.TryReadDiagnostics(out recordStatus);
	}

	public InspectionStatus FindAttachment(string name, out TableAttachmentInfo attachment)
	{
		return CheatTableFiles.TryFindAttachment(name, out attachment);
	}

	private static InspectionStatus Lookup(MemoryRecordId id, out MemoryRecord record)
	{
		record = default;
		return AddressListAccess.TryGetCurrent(out AddressList list)
			? list.TryReadMemoryRecordById(id, out record)
			: InspectionStatus.GlobalUnavailable;
	}
}
