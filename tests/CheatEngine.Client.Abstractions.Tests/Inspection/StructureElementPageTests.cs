using CheatEngine.Client.Inspection;
using CheatEngine.SDK.Engine.Inspection;

namespace CheatEngine.Client.Abstractions.Tests.Inspection;

public sealed class StructureElementPageTests
{
	[Fact]
	public void TheDefaultPageAndADefaultArrayExposeSafeEmptyCollections()
	{
		StructureElementPage empty = default;
		Assert.True(empty.Elements.IsEmpty);
		Assert.Equal(0, empty.NextStartIndex);
		Assert.False(empty.HasMore);

		StructureElementPage end = new(new StructureInfo("empty", 0, 0), 0, default);
		Assert.True(end.Elements.IsEmpty);
		Assert.False(end.HasMore);
	}

	[Fact]
	public void APageAtTheLargestIndexCannotOverflowTheCursor()
	{
		StructureInfo definition = new("large", 1, int.MaxValue);
		StructureElementInfo field = new("last", 0, 1, 0);
		StructureElementPage page = new(definition, int.MaxValue - 1, [field]);
		Assert.Equal(int.MaxValue, page.NextStartIndex);
		Assert.False(page.HasMore);
		Assert.Throws<ArgumentOutOfRangeException>("elements", () =>
			new StructureElementPage(definition, int.MaxValue, [field]));
	}

	[Theory]
	[InlineData(-1)]
	[InlineData(2)]
	public void AnInvalidStartIsRejectedEvenForAnEmptyPage(int start)
	{
		Assert.Throws<ArgumentOutOfRangeException>("startIndex", () =>
			new StructureElementPage(new StructureInfo("small", 1, 1), start, []));
	}
}
