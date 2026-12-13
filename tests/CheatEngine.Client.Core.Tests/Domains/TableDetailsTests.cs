using System.Collections.Immutable;

using CheatEngine.Client.Core.Dispatching;
using CheatEngine.Client.Core.Domains;
using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Core.Tests.TestSupport;
using CheatEngine.Client.Results;
using CheatEngine.Client.Tables;
using CheatEngine.SDK.Engine.AddressList;
using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Tables;

namespace CheatEngine.Client.Core.Tests.Domains;

public sealed class TableDetailsTests
{
	private static readonly MemoryRecordId Id = new(7);
	private readonly Port _port = new();

	[Fact]
	public void MetadataIsCopiedThroughTheCurrentActivation()
	{
		TableDetailsClient client = Client();
		CancellationToken token = TestContext.Current.CancellationToken;
		Assert.Equal(42, client.GetLoadedTableVersion(token));
		Assert.Equal(2, client.GetChildCount(Id, token));
		Assert.Equal(MemoryRecordGrouping.Group, client.GetGroupKind(Id, token));
		Assert.Equal(new MemoryRecordDiagnostics(null, 37), client.GetDiagnostics(Id, token));
		Assert.Equal(new TableAttachmentInfo("λ.txt", true), client.FindAttachment("λ.txt", token));
		Assert.Equal(new MemoryRecordOffset(5, "symbol+1"),
			Assert.Single(client.GetOffsets(Id, new MemoryRecordCollectionRequest(1), token)));
		Assert.True(client.TryGetScript(Id, 32, out string? none, out _, token));
		Assert.Null(none);
		_port.Text = string.Empty;
		Assert.Equal(string.Empty, client.GetScript(Id, 0, token));
		Assert.Equal(8, _port.Reads);
	}

	[Theory]
	[InlineData(InspectionStatus.NotFound, CheatEngineFailureKind.NotFound)]
	[InlineData(InspectionStatus.InvalidResult, CheatEngineFailureKind.InvalidHostResult)]
	[InlineData(InspectionStatus.LuaFailure, CheatEngineFailureKind.LuaError)]
	[InlineData(InspectionStatus.DestinationTooSmall, CheatEngineFailureKind.ResultLimitExceeded)]
	public void FailedReadsNeverPublishPartialResults(InspectionStatus status, CheatEngineFailureKind expected)
	{
		TableDetailsClient client = Client();
		CancellationToken token = TestContext.Current.CancellationToken;
		_port.Status = status;
		_port.Text = "private";
		Assert.False(client.TryGetScript(Id, 8, out string? script, out CheatEngineFailure failure, token));
		Assert.Null(script);
		Assert.Equal(expected, failure.Kind);
		Assert.DoesNotContain(_port.Text, failure.Message, StringComparison.Ordinal);
		Assert.False(client.TryGetOffsets(Id, new MemoryRecordCollectionRequest(1),
			out ImmutableArray<MemoryRecordOffset> offsets, out failure, token));
		Assert.True(offsets.IsEmpty);
		Assert.Equal(expected, failure.Kind);
		Assert.False(client.TryFindAttachment("λ.txt", out TableAttachmentInfo info, out failure, token));
		Assert.Equal(default, info);
		Assert.Equal(expected, failure.Kind);
		Assert.Throws<CheatEngineOperationException>(() => client.GetDiagnostics(Id, token));
	}

	[Fact]
	public void InvalidArgumentsAndCancellationNeverReadTheTable()
	{
		TableDetailsClient client = Client();
		CancellationToken token = TestContext.Current.CancellationToken;
		Assert.Throws<ArgumentOutOfRangeException>(() => client.GetScript(Id, -1, token));
		Assert.Throws<ArgumentOutOfRangeException>(() => client.GetScript(Id, MemoryRecord.MaximumScriptBytes + 1, token));
		Assert.Throws<ArgumentOutOfRangeException>(() => client.GetOffsets(Id, default, token));
		Assert.Throws<ArgumentOutOfRangeException>(() =>
			client.GetOffsets(Id, new MemoryRecordCollectionRequest(257), token));
		Assert.ThrowsAny<ArgumentException>(() => client.FindAttachment("x\0y", token));
		Assert.ThrowsAny<ArgumentException>(() => client.FindAttachment(new string('λ', 2049), token));
		Assert.False(client.TryGetChildCount(Id, out _, out CheatEngineFailure failure, new CancellationToken(true)));
		Assert.Equal(CheatEngineFailureKind.Cancelled, failure.Kind);
		Assert.Equal(0, _port.Reads);
	}

	[Fact]
	public void DiagnosticsRejectNegativeDurationsAndPreserveAnIdleObservation()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new MemoryRecordDiagnostics(true, -1));
		MemoryRecordDiagnostics idle = new(false, null);
		Assert.False(idle.CachedReadability);
		Assert.Null(idle.ProcessingMilliseconds);
	}

	[Fact]
	public void EndedActivationCannotReadMetadata()
	{
		using ControlledCoreLifetimeContext context = new();
		TableDetailsClient client = Client(new CoreLifetime(context));
		context.IsCurrent = false;
		Assert.Throws<CheatEngineActivationExpiredException>(() =>
			client.GetLoadedTableVersion(TestContext.Current.CancellationToken));
		Assert.Equal(0, _port.Reads);
	}

	private TableDetailsClient Client(CoreLifetime? lifetime = null)
	{
		lifetime ??= InertCoreLifetime.Create();
		TableClient tables = new(new SdkMainThreadDispatcher(lifetime, new InlineMainThreadInvoker()),
			CoreClientPolicy.SafeDefaults, lifetime: lifetime);
		return new TableDetailsClient(tables, _port);
	}

	private sealed class Port : ITableDetailsPort
	{
		internal int Reads
		{
			get;
			private set;
		}
		internal InspectionStatus Status
		{
			get;
			set;
		}
		internal string? Text
		{
			get;
			set;
		}

		public InspectionStatus GetLoadedTableVersion(out int version)
		{
			return Copy(42, out version);
		}

		public InspectionStatus GetChildCount(MemoryRecordId id, out int count)
		{
			return Copy(2, out count);
		}

		public InspectionStatus GetScript(MemoryRecordId id, int maximumBytes, out string? script)
		{
			return Copy(Text, out script);
		}

		public InspectionStatus GetOffsets(MemoryRecordId id, MemoryRecordCollectionRequest request,
			out ImmutableArray<MemoryRecordOffset> offsets)
		{
			return Copy([new MemoryRecordOffset(5, "symbol+1")], out offsets);
		}

		public InspectionStatus GetGroupKind(MemoryRecordId id, out MemoryRecordGrouping kind)
		{
			return Copy(MemoryRecordGrouping.Group, out kind);
		}

		public InspectionStatus GetDiagnostics(MemoryRecordId id, out MemoryRecordDiagnostics recordStatus)
		{
			return Copy(new MemoryRecordDiagnostics(null, 37), out recordStatus);
		}

		public InspectionStatus FindAttachment(string name, out TableAttachmentInfo attachment)
		{
			return Copy(new TableAttachmentInfo(name, true), out attachment);
		}

		private InspectionStatus Copy<T>(T source, out T destination)
		{
			Reads++;
			destination = source;
			return Status;
		}
	}
}
