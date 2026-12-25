using CheatEngine.SDK.Engine.Inspection;

namespace CheatEngine.Client.Core.Domains;

internal sealed class SdkStructureInspectionPort : IStructureInspectionPort
{
	public InspectionStatus GetStructures(Span<StructureInfo> destination, out int count)
	{
		return StructureCatalog.TryGetStructures(destination, out count);
	}

	public InspectionStatus ReadElements(int structureIndex, int startIndex, Span<StructureElementInfo> destination,
		out StructureInfo structure, out int count)
	{
		return StructureCatalog.TryReadElements(structureIndex, startIndex, destination, out structure, out count);
	}
}
