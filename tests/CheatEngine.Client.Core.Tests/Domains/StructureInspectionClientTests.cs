using System.Collections.Immutable;

using CheatEngine.Client.Core.Dispatching;
using CheatEngine.Client.Core.Domains;
using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Core.Tests.TestSupport;
using CheatEngine.Client.Inspection;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Inspection;

namespace CheatEngine.Client.Core.Tests.Domains;

public sealed class StructureInspectionClientTests
{
	private readonly Port _port = new();

	[Fact]
	public void ReadsPreserveHostOrderDuplicateNamesAndOverlappingFieldsAcrossPages()
	{
		StructureInspectionClient client = CreateClient();
		CancellationToken token = TestContext.Current.CancellationToken;
		InspectionCollectionRequest limit = new(2);
		Assert.Equal(0, _port.Queries);

		ImmutableArray<StructureInfo> structures = client.GetStructures(limit, token);
		Assert.Equal([new StructureInfo("point", 0, 0), new StructureInfo("point", 8, 3)], structures);
		StructureElementPage first = client.ReadElements(1, 0, limit, token);
		Assert.Equal(structures[1], first.Structure);
		Assert.Equal(0, first.StartIndex);
		Assert.Equal([new StructureElementInfo("x", 0, 4, 2), new StructureElementInfo("", 0, 1, 901)], first.Elements);
		Assert.True(first.HasMore);
		Assert.Equal(2, first.NextStartIndex);

		_port.Header = new StructureInfo("renamed", 8, 3);
		Assert.True(client.TryReadElements(1, first.NextStartIndex, limit, out StructureElementPage last,
			out CheatEngineFailure failure, token));
		Assert.Equal(default, failure);
		Assert.Equal("point", first.Structure.Name);
		Assert.Equal("renamed", last.Structure.Name);
		Assert.Equal(2, last.StartIndex);
		Assert.Equal(new StructureElementInfo("y", 4, 4, 2), Assert.Single(last.Elements));
		Assert.False(last.HasMore);
		Assert.Equal(3, last.NextStartIndex);

		StructureElementPage end = client.ReadElements(1, last.NextStartIndex, limit, token);
		Assert.True(end.Elements.IsEmpty);
		Assert.False(end.HasMore);
		Assert.Equal(3, end.NextStartIndex);
		Assert.Equal(4, _port.Queries);
	}

	[Fact]
	public void EmptyListsAndDefinitionsReturnSuccessfulEmptySnapshots()
	{
		StructureInspectionClient client = CreateClient();
		CancellationToken token = TestContext.Current.CancellationToken;
		InspectionCollectionRequest limit = new(1);
		_port.ReportedCount = 0;
		Assert.True(client.TryGetStructures(limit, out ImmutableArray<StructureInfo> structures, out _, token));
		Assert.True(structures.IsEmpty);
		StructureElementPage page = client.ReadElements(0, 0, limit, token);
		Assert.Equal("point", page.Structure.Name);
		Assert.True(page.Elements.IsEmpty);
		Assert.False(page.HasMore);
	}

	[Theory]
	[InlineData(InspectionStatus.NotFound, CheatEngineFailureKind.NotFound)]
	[InlineData(InspectionStatus.DestinationTooSmall, CheatEngineFailureKind.ResultLimitExceeded)]
	[InlineData(InspectionStatus.GlobalUnavailable, CheatEngineFailureKind.CapabilityUnavailable)]
	[InlineData(InspectionStatus.InvalidResult, CheatEngineFailureKind.InvalidHostResult)]
	[InlineData(InspectionStatus.LuaFailure, CheatEngineFailureKind.LuaError)]
	public void FailedReadsDiscardPartialResultsAndPreserveOperationAndReason(InspectionStatus status,
		CheatEngineFailureKind expected)
	{
		_port.Status = status;
		StructureInspectionClient client = CreateClient();
		CancellationToken token = TestContext.Current.CancellationToken;
		InspectionCollectionRequest limit = new(1);

		Assert.False(client.TryGetStructures(limit, out ImmutableArray<StructureInfo> structures,
			out CheatEngineFailure failure, token));
		Assert.True(structures.IsEmpty);
		Assert.Equal(expected, failure.Kind);
		Assert.Equal("StructureInspection.GetStructures", failure.Operation);
		Assert.False(client.TryReadElements(1, 0, limit, out StructureElementPage page, out failure, token));
		Assert.Equal(default, page);
		Assert.Equal(expected, failure.Kind);
		Assert.Equal("StructureInspection.ReadElements", failure.Operation);
		CheatEngineOperationException error = Assert.Throws<CheatEngineOperationException>(() =>
			client.ReadElements(1, 0, limit, token));
		Assert.Equal(expected, error.Failure.Kind);
	}

	[Theory]
	[InlineData(-1)]
	[InlineData(2)]
	public void InvalidHeaderCountsDiscardTheEntireList(int count)
	{
		_port.ReportedCount = count;
		Assert.False(CreateClient().TryGetStructures(new InspectionCollectionRequest(1),
			out ImmutableArray<StructureInfo> structures, out CheatEngineFailure failure, TestContext.Current.CancellationToken));
		Assert.True(structures.IsEmpty);
		Assert.Equal(CheatEngineFailureKind.InvalidHostResult, failure.Kind);
	}

	[Theory]
	[InlineData(0, -1)]
	[InlineData(0, 0)]
	[InlineData(0, 1)]
	[InlineData(0, 3)]
	[InlineData(2, 2)]
	[InlineData(4, 0)]
	public void TruncatedOversizedOrOutOfRangePagesAreNeverReturned(int start, int count)
	{
		_port.ReportedCount = count;
		Assert.False(CreateClient().TryReadElements(1, start, new InspectionCollectionRequest(2),
			out StructureElementPage page, out CheatEngineFailure failure, TestContext.Current.CancellationToken));
		Assert.Equal(default, page);
		Assert.Equal(CheatEngineFailureKind.InvalidHostResult, failure.Kind);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(65_537)]
	public void InvalidBoundsAreRejectedBeforeDispatch(int maximum)
	{
		StructureInspectionClient client = CreateClient();
		CancellationToken token = TestContext.Current.CancellationToken;
		InspectionCollectionRequest limit = maximum == 0 ? default : new InspectionCollectionRequest(maximum);
		Assert.Throws<ArgumentOutOfRangeException>("request", () => client.TryGetStructures(limit, out _, out _, token));
		Assert.Throws<ArgumentOutOfRangeException>("request", () => client.ReadElements(0, 0, limit, token));
		Assert.Equal(0, _port.Queries);
	}

	[Theory]
	[InlineData(-1, 0, "structureIndex")]
	[InlineData(0, -1, "startIndex")]
	public void NegativeIndicesAreRejectedBeforeDispatch(int index, int start, string parameter)
	{
		Assert.Throws<ArgumentOutOfRangeException>(parameter, () => CreateClient().TryReadElements(index, start,
			new InspectionCollectionRequest(1), out _, out _, TestContext.Current.CancellationToken));
		Assert.Equal(0, _port.Queries);
	}

	[Fact]
	public void CancellationAndExpiredActivationsRefuseReadsBeforeCallingTheHost()
	{
		using ControlledCoreLifetimeContext context = new();
		StructureInspectionClient client = CreateClient(new CoreLifetime(context));
		InspectionCollectionRequest limit = new(1);
		CancellationToken cancelled = new(true);
		Assert.False(client.TryGetStructures(limit, out ImmutableArray<StructureInfo> structures,
			out CheatEngineFailure failure, cancelled));
		Assert.True(structures.IsEmpty);
		Assert.Equal(CheatEngineFailureKind.Cancelled, failure.Kind);
		Assert.Throws<CheatEngineOperationCanceledException>(() => client.ReadElements(1, 0, limit, cancelled));
		context.IsCurrent = false;
		Assert.Throws<CheatEngineActivationExpiredException>(() => client.TryReadElements(1, 0, limit, out _, out _,
			TestContext.Current.CancellationToken));
		Assert.Throws<CheatEngineActivationExpiredException>(() => client.GetStructures(limit,
			TestContext.Current.CancellationToken));
		Assert.Equal(0, _port.Queries);
	}

	[Fact]
	public void DetachedSdkFaultsAreClassifiedForBothHostCalls()
	{
		StructureInspectionClient client = CreateClient(port: new SdkStructureInspectionPort());
		CancellationToken token = TestContext.Current.CancellationToken;
		InspectionCollectionRequest limit = new(1);
		CheatEngineOperationException headers = Assert.Throws<CheatEngineOperationException>(() =>
			client.GetStructures(limit, token));
		CheatEngineOperationException page = Assert.Throws<CheatEngineOperationException>(() =>
			client.ReadElements(0, 0, limit, token));
		Assert.Equal("StructureInspection.GetStructures", headers.Failure.Operation);
		Assert.Equal("StructureInspection.ReadElements", page.Failure.Operation);
		Assert.Equal(CheatEngineFailureKind.OperationRejected, headers.Failure.Kind);
		Assert.Equal(CheatEngineFailureKind.OperationRejected, page.Failure.Kind);
		Assert.IsType<InvalidOperationException>(headers.InnerException);
		Assert.IsType<InvalidOperationException>(page.InnerException);
	}

	private StructureInspectionClient CreateClient(CoreLifetime? lifetime = null, IStructureInspectionPort? port = null)
	{
		lifetime ??= InertCoreLifetime.Create();
		return new StructureInspectionClient(new SdkMainThreadDispatcher(lifetime, new InlineMainThreadInvoker()),
			lifetime, port ?? _port);
	}

	private sealed class Port : IStructureInspectionPort
	{
		private readonly StructureInfo _empty = new("point", 0, 0);
		private readonly StructureElementInfo[] _elements = [new("x", 0, 4, 2), new("", 0, 1, 901), new("y", 4, 4, 2)];

		internal int Queries
		{
			get; private set;
		}

		internal int? ReportedCount
		{
			get; set;
		}

		internal InspectionStatus Status
		{
			get; set;
		} = InspectionStatus.Success;

		internal StructureInfo Header
		{
			get; set;
		} = new("point", 8, 3);

		public InspectionStatus GetStructures(Span<StructureInfo> destination, out int count)
		{
			Queries++;
			destination[0] = _empty;
			if (destination.Length > 1)
			{
				destination[1] = Header;
			}

			count = ReportedCount ?? 2;
			return Status;
		}

		public InspectionStatus ReadElements(int structureIndex, int startIndex, Span<StructureElementInfo> destination,
			out StructureInfo structure, out int count)
		{
			Queries++;
			structure = structureIndex == 1 ? Header : _empty;
			int length = Math.Clamp(structure.ElementCount - startIndex, 0, destination.Length);
			if (length > 0)
			{
				_elements.AsSpan(startIndex, length).CopyTo(destination);
			}

			count = ReportedCount ?? length;
			return Status;
		}
	}
}
