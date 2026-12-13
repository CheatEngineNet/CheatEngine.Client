using CheatEngine.Client.Core.Domains;
using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Scanning.Aob;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Core.Tests.TestSupport;

/// <summary>
///     A configurable <see cref="IAobScanPort" />. By default the global route hands out its list with the outcome the SDK
///     reports for that list (<c>Matches</c>, or <c>NoMatches</c> for an empty list), and reports <c>InvalidResult</c>
///     without a list; its before and after target observations are <see cref="Selection" /> when it is set, and a
///     qualified local target otherwise, so an unqualified selection never yields a qualified global context. The
///     selection observation is unqualified unless <see cref="Selection" /> is set, so a scoped request takes the global
///     route with managed post-filters. The bounded route copies <see cref="BoundedRows" /> into the destination like the
///     SDK (which drops rows by their start only), unless <see cref="BoundedResult" /> says what the SDK reports instead.
/// </summary>
internal sealed class FakeAobScanPort(RecordingAobMatchList? matchList = null) : IAobScanPort
{
	internal ModuleInfo[] Modules
	{
		get;
		init;
	} = [];

	internal int? ReportedModuleCount
	{
		get;
		init;
	}

	/// <summary>Gets the outcome to report instead of the one derived from the list.</summary>
	internal AobHostOutcome? Outcome
	{
		get;
		init;
	}

	internal Action? OnScan
	{
		get;
		init;
	}

	internal Action? OnEnumerateModules
	{
		get;
		init;
	}

	internal int EnumerationCalls
	{
		get;
		private set;
	}

	internal int ScanCalls
	{
		get;
		private set;
	}

	internal int? EnumerationCallsWhenScanStarted
	{
		get;
		private set;
	}

	internal AobScanOptions? LastOptions
	{
		get;
		private set;
	}

	/// <summary>Gets the selection that <see cref="ObserveSelection" /> reports; unqualified by default.</summary>
	internal TargetSelectionFacts Selection
	{
		get;
		init;
	}

	/// <summary>Gets the in-bounds rows the bounded route returns, in Cheat Engine's order.</summary>
	internal Address[] BoundedRows
	{
		get;
		init;
	} = [];

	/// <summary>Gets the result the bounded route reports instead of the one derived from <see cref="BoundedRows" />.</summary>
	internal AobBoundedHostResult? BoundedResult
	{
		get;
		init;
	}

	internal Action? OnObserveSelection
	{
		get;
		init;
	}

	internal Action? OnScanWithinBounds
	{
		get;
		init;
	}

	internal int SelectionCalls
	{
		get;
		private set;
	}

	internal int BoundedCalls
	{
		get;
		private set;
	}

	internal AobScanBounds? LastBounds
	{
		get;
		private set;
	}

	internal int? LastDestinationLength
	{
		get;
		private set;
	}

	internal CancellationToken? LastBoundedToken
	{
		get;
		private set;
	}

	public AobBoundedHostResult TryScanWithinBounds(string pattern, AobScanBounds bounds, AobScanOptions options,
		Span<Address> destination, CancellationToken cancellationToken)
	{
		BoundedCalls++;
		LastOptions = options;
		LastBounds = bounds;
		LastDestinationLength = destination.Length;
		LastBoundedToken = cancellationToken;
		OnScanWithinBounds?.Invoke();
		if (BoundedResult is { } configured)
		{
			BoundedRows.AsSpan(0, Math.Min(Math.Min(configured.Written, BoundedRows.Length), destination.Length))
				.CopyTo(destination);
			return configured;
		}

		int written = Math.Min(BoundedRows.Length, destination.Length);
		BoundedRows.AsSpan(0, written).CopyTo(destination);
		AobBoundedHostResult completed =
			AobHosts.Bounded(written > 0 ? AobBoundedScanOutcomeKind.Matches : AobBoundedScanOutcomeKind.NoMatches);
		return completed with
		{
			HostResultCount = (ulong) BoundedRows.Length,
			Written = written,
			RowsRead = (ulong) written,
			UnreadHostRows = (ulong) (BoundedRows.Length - written),
			IsMaterializationLimitReached = written == destination.Length && BoundedRows.Length > written,
			CopyElapsed = TimeSpan.FromMilliseconds(1)
		};
	}

	public TargetSelectionFacts ObserveSelection()
	{
		SelectionCalls++;
		OnObserveSelection?.Invoke();
		return Selection;
	}

	public AobHostOutcome TryScan(string pattern, AobScanOptions options, out IAobMatchList? matches)
	{
		ScanCalls++;
		LastOptions = options;
		EnumerationCallsWhenScanStarted ??= EnumerationCalls;
		OnScan?.Invoke();
		matches = matchList;
		TargetSelectionFacts context = Selection == default ? AobHosts.Local() : Selection;
		if (Outcome is { } outcome)
		{
			return outcome;
		}

		if (matchList is null)
		{
			return AobHosts.Outcome(AobScanOutcomeKind.InvalidResult, context, context);
		}

		return AobHosts.Outcome(matchList.Count == 0 ? AobScanOutcomeKind.NoMatches : AobScanOutcomeKind.Matches,
			context, context, matchList.Count);
	}

	public InspectionStatus EnumerateModules(ModuleInfo[] destination, out int written)
	{
		EnumerationCalls++;
		OnEnumerateModules?.Invoke();
		Array.Copy(Modules, destination, Math.Min(Modules.Length, destination.Length));
		written = ReportedModuleCount ?? Modules.Length;
		return InspectionStatus.Success;
	}
}
