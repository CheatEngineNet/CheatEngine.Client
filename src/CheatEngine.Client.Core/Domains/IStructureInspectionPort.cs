using CheatEngine.SDK.Engine.Inspection;

namespace CheatEngine.Client.Core.Domains;

internal interface IStructureInspectionPort
{
	public InspectionStatus GetStructures(Span<StructureInfo> destination, out int count);

	public InspectionStatus ReadElements(int structureIndex, int startIndex, Span<StructureElementInfo> destination,
		out StructureInfo structure, out int count);
}
