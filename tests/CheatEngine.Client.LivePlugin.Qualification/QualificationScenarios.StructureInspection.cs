using System.Collections.Immutable;

using CheatEngine.Client.Inspection;
using CheatEngine.SDK.Engine.Inspection;

namespace LivePlugin.Qualification;

internal static partial class QualificationScenarios
{
	/// <summary>Reads both fields in separate pages to detect accidental reordering or a repeated first page.</summary>
	internal static string StructureInspection()
	{
		return Guarded("structure_inspection", static observation =>
		{
			if (!QualificationSession.TryGetActive(out QualificationSession.ActiveClient? active))
			{
				return Inactive(observation);
			}

			if (active.Services.GetService(typeof(IStructureInspectionClient)) is not IStructureInspectionClient reader)
			{
				return observation.Boolean("ok", false).String("refusal", "NoStructureInspectionService").Complete();
			}

			InspectionCollectionRequest one = new(1);
			ImmutableArray<StructureInfo> structures = reader.GetStructures(one);
			bool catalog = structures is [{ Name: "ClientInspectionFixture", ElementCount: 2, Size: 9 }];
			StructureElementPage first = reader.ReadElements(0, 0, one);
			StructureElementPage last = reader.ReadElements(0, 1, one);
			StructureElementPage end = reader.ReadElements(0, 2, one);
			bool firstField = catalog && first.Structure == structures[0] && first.StartIndex == 0 && first.HasMore &&
							  first.Elements is [{ Name: "Counter", Offset: 0, ByteSize: 4, VariableTypeCode: 2 }];
			bool lastField = catalog && last.Structure == structures[0] && last.StartIndex == 1 && !last.HasMore &&
							 last.Elements is [{ Name: "Flag", Offset: 8, ByteSize: 1, VariableTypeCode: 0 }];
			bool empty = catalog && end.Structure == structures[0] && end.StartIndex == 2 && end.Elements.IsEmpty && !end.HasMore;
			return observation.Boolean("ok", catalog && firstField && lastField && empty)
				.Boolean("catalog", catalog).Boolean("firstField", firstField)
				.Boolean("lastField", lastField).Boolean("end", empty).Complete();
		});
	}
}
