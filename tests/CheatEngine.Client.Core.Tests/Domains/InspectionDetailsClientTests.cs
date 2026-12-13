using System.Collections.Immutable;

using CheatEngine.Client.Core.Dispatching;
using CheatEngine.Client.Core.Domains;
using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Core.Tests.TestSupport;
using CheatEngine.Client.Inspection;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Core.Tests.Domains;

public sealed class InspectionDetailsClientTests
{
	private readonly Port _port = new();

	[Fact]
	public void ReadsPreserveFalseResultsAndCopyOnlyReportedRows()
	{
		InspectionDetailsClient details = CreateClient();
		InspectionCollectionRequest limit = new(3);
		CancellationToken token = TestContext.Current.CancellationToken;
		Assert.Equal(0, _port.Queries);
		Assert.False(details.GetSymbolsLoaded(token));
		RegisteredSymbolInfo symbol = Assert.Single(details.GetRegisteredSymbols(limit, token));
		Assert.Equal("selected", symbol.Name);
		Assert.Equal(ulong.MaxValue, symbol.Address.Value);
		Assert.False(symbol.DoNotSave);
		Assert.Null(symbol.AllocationSize);
		Assert.Equal(new RegisteredSymbolListInfo("main", 42),
			Assert.Single(details.GetRegisteredSymbolLists(limit, token)));
		Assert.Equal("image", Assert.Single(details.GetModulePreferences(limit, token)));
		Assert.Equal(new ModuleMembership(true, false), details.GetModuleMembership(ulong.MaxValue, token));
		Assert.Equal(new DebuggerObservation(true, false, null, null, null, null),
			details.GetDebuggerObservation(token));
		Assert.Equal(6, _port.Queries);
	}

	[Theory]
	[InlineData(InspectionStatus.DestinationTooSmall, CheatEngineFailureKind.ResultLimitExceeded)]
	[InlineData(InspectionStatus.InvalidResult, CheatEngineFailureKind.InvalidHostResult)]
	[InlineData(InspectionStatus.LuaFailure, CheatEngineFailureKind.LuaError)]
	[InlineData(InspectionStatus.GlobalUnavailable, CheatEngineFailureKind.CapabilityUnavailable)]
	public void FailedCallsDiscardEveryOutputAndPreserveTheFailureKind(InspectionStatus status, CheatEngineFailureKind kind)
	{
		_port.Status = status;
		InspectionDetailsClient details = CreateClient();
		CancellationToken token = TestContext.Current.CancellationToken;
		Assert.False(details.TryGetRegisteredSymbols(new InspectionCollectionRequest(1),
			out ImmutableArray<RegisteredSymbolInfo> symbols, out CheatEngineFailure failure, token));
		Assert.True(symbols.IsEmpty);
		Assert.Equal(kind, failure.Kind);
		Assert.Equal("InspectionDetails.GetRegisteredSymbols", failure.Operation);
		Assert.False(details.TryGetDebuggerObservation(out DebuggerObservation result, out failure, token));
		Assert.Equal(default, result);
		Assert.Equal(kind, failure.Kind);
		Assert.Equal("InspectionDetails.GetDebuggerObservation", failure.Operation);
		Assert.Throws<CheatEngineOperationException>(() => details.GetModuleMembership(ulong.MaxValue, token));
	}

	[Fact]
	public void DetachedInspectionReadsTranslateSdkFaultsForScalarsAndCollections()
	{
		CoreLifetime lifetime = InertCoreLifetime.Create();
		InspectionDetailsClient client = new(new SdkMainThreadDispatcher(lifetime, new InlineMainThreadInvoker()),
			lifetime, new SdkInspectionDetailsPort());
		CancellationToken token = TestContext.Current.CancellationToken;
		InspectionCollectionRequest limit = new(1);

		Refused("GetSymbolsLoaded", () => client.GetSymbolsLoaded(token));
		Refused("GetRegisteredSymbols", () => client.GetRegisteredSymbols(limit, token));
		Refused("GetRegisteredSymbolLists", () => client.GetRegisteredSymbolLists(limit, token));
		Refused("GetModulePreferences", () => client.GetModulePreferences(limit, token));
		Refused("GetModuleMembership", () => client.GetModuleMembership(42UL, token));
		Refused("GetDebuggerObservation", () => client.GetDebuggerObservation(token));

		static void Refused(string operation, Action read)
		{
			CheatEngineOperationException error = Assert.Throws<CheatEngineOperationException>(read);
			Assert.Equal($"InspectionDetails.{operation}", error.Failure.Operation);
			Assert.Equal(CheatEngineFailureKind.OperationRejected, error.Failure.Kind);
			Assert.IsType<InvalidOperationException>(error.InnerException);
		}
	}

	[Theory]
	[InlineData(0)]
	[InlineData(65_537)]
	public void BadCollectionBoundsAreRejectedBeforeDispatch(int maximum)
	{
		InspectionCollectionRequest limit = maximum == 0 ? default : new InspectionCollectionRequest(maximum);
		Assert.Throws<ArgumentOutOfRangeException>(() => CreateClient().GetRegisteredSymbolLists(limit,
			TestContext.Current.CancellationToken));
		Assert.Equal(0, _port.Queries);
	}

	[Theory]
	[InlineData(-1)]
	[InlineData(2)]
	public void AReportedCountOutsideTheCopyLimitDiscardsAllNames(int count)
	{
		_port.Count = count;
		Assert.False(CreateClient().TryGetModulePreferences(new InspectionCollectionRequest(1),
			out ImmutableArray<string> names, out CheatEngineFailure failure, TestContext.Current.CancellationToken));
		Assert.True(names.IsEmpty);
		Assert.Equal(CheatEngineFailureKind.InvalidHostResult, failure.Kind);
	}

	[Fact]
	public void CancellationAndExpiredActivationsRefuseReadsBeforeCallingTheHost()
	{
		using ControlledCoreLifetimeContext context = new();
		InspectionDetailsClient details = CreateClient(new CoreLifetime(context));
		Assert.False(details.TryGetSymbolsLoaded(out _, out CheatEngineFailure failure, new CancellationToken(true)));
		Assert.Equal(CheatEngineFailureKind.Cancelled, failure.Kind);
		context.IsCurrent = false;
		Assert.Throws<CheatEngineActivationExpiredException>(() => details.GetDebuggerObservation(
			TestContext.Current.CancellationToken));
		Assert.Equal(0, _port.Queries);
	}

	private InspectionDetailsClient CreateClient(CoreLifetime? lifetime = null)
	{
		lifetime ??= InertCoreLifetime.Create();
		return new InspectionDetailsClient(new SdkMainThreadDispatcher(lifetime, new InlineMainThreadInvoker()),
			lifetime, _port);
	}

	private sealed class Port : IInspectionDetailsPort
	{
		internal int Queries
		{
			get; private set;
		}

		internal int Count
		{
			get; set;
		} = 1;

		internal InspectionStatus Status
		{
			get; set;
		} = InspectionStatus.Success;

		public InspectionStatus GetSymbolsLoaded(out bool loaded)
		{
			Queries++;
			loaded = false;
			return Status;
		}

		public InspectionStatus GetRegisteredSymbols(Span<RegisteredSymbolInfo> destination, out int count)
		{
			Queries++;
			destination[0] = new RegisteredSymbolInfo("selected", ulong.MaxValue, null, null, false);
			count = Count;
			return Status;
		}

		public InspectionStatus GetRegisteredSymbolLists(Span<RegisteredSymbolListInfo> destination, out int count)
		{
			Queries++;
			destination[0] = new RegisteredSymbolListInfo("main", 42);
			count = Count;
			return Status;
		}

		public InspectionStatus GetModulePreferences(Span<string> destination, out int count)
		{
			Queries++;
			destination[0] = "image";
			count = Count;
			return Status;
		}

		public InspectionStatus GetModuleMembership(Address address, out ModuleMembership membership)
		{
			Queries++;
			membership = new ModuleMembership(address.Value == ulong.MaxValue, false);
			return Status;
		}

		public InspectionStatus GetDebuggerObservation(out DebuggerObservation observation)
		{
			Queries++;
			observation = new DebuggerObservation(true, false, null, null, null, null);
			return Status;
		}
	}
}
