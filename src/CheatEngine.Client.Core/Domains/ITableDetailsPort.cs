using System.Collections.Immutable;

using CheatEngine.Client.Tables;
using CheatEngine.SDK.Engine.AddressList;
using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Tables;

namespace CheatEngine.Client.Core.Domains;

/// <summary>Copies values from the current host table, entirely inside a dispatched callback.</summary>
internal interface ITableDetailsPort
{
	public InspectionStatus GetLoadedTableVersion(out int version);

	public InspectionStatus GetChildCount(MemoryRecordId id, out int count);

	public InspectionStatus GetScript(MemoryRecordId id, int maximumBytes, out string? script);

	public InspectionStatus GetOffsets(MemoryRecordId id, MemoryRecordCollectionRequest request,
		out ImmutableArray<MemoryRecordOffset> offsets);

	public InspectionStatus GetGroupKind(MemoryRecordId id, out MemoryRecordGrouping kind);

	public InspectionStatus GetDiagnostics(MemoryRecordId id, out MemoryRecordDiagnostics recordStatus);

	public InspectionStatus FindAttachment(string name, out TableAttachmentInfo attachment);
}
