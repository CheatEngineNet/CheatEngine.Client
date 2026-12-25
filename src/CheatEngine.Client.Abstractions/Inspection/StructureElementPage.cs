using System.Collections.Immutable;

using CheatEngine.SDK.Engine.Inspection;

namespace CheatEngine.Client.Inspection;

/// <summary>A copied page of structure field definitions and the header observed during the same read.</summary>
/// <remarks>Each page is independent. A matching header does not guarantee that the host kept a definition unchanged.</remarks>
public readonly struct StructureElementPage
{
	private readonly ImmutableArray<StructureElementInfo> _elements;

	/// <summary>Creates a page within the indicated structure.</summary>
	/// <param name="structure">The copied header.</param>
	/// <param name="startIndex">The zero-based index of the first field.</param>
	/// <param name="elements">The copied fields in host order. A default array is treated as empty.</param>
	/// <exception cref="ArgumentOutOfRangeException">
	///     <paramref name="startIndex" /> or the length of <paramref name="elements" /> falls outside the definition.
	/// </exception>
	public StructureElementPage(StructureInfo structure, int startIndex, ImmutableArray<StructureElementInfo> elements)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(startIndex);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(startIndex, structure.ElementCount);
		_elements = elements.IsDefault ? [] : elements;
		if (_elements.Length > structure.ElementCount - startIndex)
		{
			throw new ArgumentOutOfRangeException(nameof(elements), "The fields extend beyond the end of the structure.");
		}

		Structure = structure;
		StartIndex = startIndex;
	}

	/// <summary>Gets the current name, byte size and field count for this page.</summary>
	public StructureInfo Structure
	{
		get;
	}

	/// <summary>Gets the zero-based start of this page.</summary>
	public int StartIndex
	{
		get;
	}

	/// <summary>Gets the copied field definitions. The default page returns an empty array.</summary>
	public ImmutableArray<StructureElementInfo> Elements => _elements.IsDefault ? [] : _elements;

	/// <summary>Gets the next field index, or the field count at the end.</summary>
	public int NextStartIndex => StartIndex + Elements.Length;

	/// <summary>Gets whether more fields followed this page at the time of the read.</summary>
	public bool HasMore => NextStartIndex < Structure.ElementCount;
}
