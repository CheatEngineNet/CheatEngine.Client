using System.Collections.Immutable;

using CheatEngine.Client.Core.Domains;
using CheatEngine.Client.Tables;
using CheatEngine.SDK.Engine.AddressList;
using CheatEngine.SDK.Engine.Inspection;

namespace CheatEngine.Client.Core.Tests.Domains;

public sealed class SdkTableDetailsPortTests
{
	[Fact]
	public void ReadsWithoutAnEnabledPluginPropagateTheAdmissionFaultToTheSdkBoundary()
	{
		SdkTableDetailsPort port = new();
		MemoryRecordId id = new(7);

		Assert.Throws<InvalidOperationException>(() => port.GetLoadedTableVersion(out _));
		Assert.Throws<InvalidOperationException>(() => port.GetChildCount(id, out _));
		Assert.Throws<InvalidOperationException>(() => port.GetScript(id, 32, out _));
		Assert.Throws<InvalidOperationException>(() => port.GetOffsets(id, new MemoryRecordCollectionRequest(2), out _));
		Assert.Throws<InvalidOperationException>(() => port.GetGroupKind(id, out _));
		Assert.Throws<InvalidOperationException>(() => port.GetDiagnostics(id, out _));
		Assert.Throws<InvalidOperationException>(() => port.FindAttachment("notes.txt", out _));
	}

	[Fact]
	public void TheExactLimitCopiesBothValuesAndExpressionsInIndexOrder()
	{
		Offsets source = new(2, 2);

		Assert.Equal(InspectionStatus.Success, source.Copy(out ImmutableArray<MemoryRecordOffset> result));
		Assert.Equal([new MemoryRecordOffset(-16, "base-10"), new MemoryRecordOffset(4, "4")], result);
		Assert.Equal(2, source.CountReads);
		Assert.Equal(2, source.OffsetReads);
	}

	[Fact]
	public void AnEmptyListStillRequiresAStableCount()
	{
		Offsets source = new(0, 0);

		Assert.Equal(InspectionStatus.Success, source.Copy(out ImmutableArray<MemoryRecordOffset> result));
		Assert.True(result.IsEmpty);
		Assert.Equal(2, source.CountReads);
		Assert.Equal(0, source.OffsetReads);
	}

	[Theory]
	[InlineData(null, InspectionStatus.InvalidResult)]
	[InlineData(-1, InspectionStatus.InvalidResult)]
	[InlineData(3, InspectionStatus.DestinationTooSmall)]
	public void InvalidOrOversizedCountsStopBeforeReadingOffsets(int? count, InspectionStatus expected)
	{
		Offsets source = new(count, null);

		Assert.Equal(expected, source.Copy(out ImmutableArray<MemoryRecordOffset> result));
		Assert.True(result.IsEmpty);
		Assert.Equal(1, source.CountReads);
		Assert.Equal(0, source.OffsetReads);
	}

	[Theory]
	[InlineData(null)]
	[InlineData(1)]
	[InlineData(3)]
	public void AChangedOrUnreadableFinalCountDiscardsTheCopy(int? after)
	{
		Offsets source = new(2, after);

		Assert.Equal(InspectionStatus.InvalidResult, source.Copy(out ImmutableArray<MemoryRecordOffset> result));
		Assert.True(result.IsEmpty);
		Assert.Equal(2, source.CountReads);
		Assert.Equal(2, source.OffsetReads);
	}

	[Theory]
	[InlineData(InspectionStatus.NotFound, InspectionStatus.InvalidResult)]
	[InlineData(InspectionStatus.LuaFailure, InspectionStatus.LuaFailure)]
	[InlineData(InspectionStatus.DestinationTooSmall, InspectionStatus.DestinationTooSmall)]
	public void MissingIndicesInvalidateTheSnapshotAndOtherFailuresPropagateWithoutAPrefix(
		InspectionStatus secondRead, InspectionStatus expected)
	{
		Offsets source = new(2, 2, secondRead);

		Assert.Equal(expected, source.Copy(out ImmutableArray<MemoryRecordOffset> result));
		Assert.True(result.IsEmpty);
		Assert.Equal(1, source.CountReads);
		Assert.Equal(2, source.OffsetReads);
	}

	private sealed class Offsets(int? before, int? after, InspectionStatus secondRead = InspectionStatus.Success)
	{
		internal int CountReads;
		internal int OffsetReads;

		internal InspectionStatus Copy(out ImmutableArray<MemoryRecordOffset> result)
		{
			return SdkTableDetailsPort.CopyOffsets(this, new MemoryRecordCollectionRequest(2), ReadCount, ReadOffset,
				out result);
		}

		private static bool ReadCount(Offsets source, out int count)
		{
			int? value = source.CountReads++ == 0 ? source.Before : source.After;
			count = value.GetValueOrDefault();
			return value.HasValue;
		}

		private static InspectionStatus ReadOffset(Offsets source, int index, out MemoryRecordOffset offset)
		{
			Assert.Equal(source.OffsetReads++, index);
			offset = index == 0 ? new MemoryRecordOffset(-16, "base-10") : new MemoryRecordOffset(4, "4");
			return index == 0 ? InspectionStatus.Success : source.SecondRead;
		}

		private int? Before => before;
		private int? After => after;
		private InspectionStatus SecondRead => secondRead;
	}
}
