using System.Collections.Immutable;

using CheatEngine.Client.Results;
using CheatEngine.Client.Scanning;
using CheatEngine.SDK.Engine.Values;

using LivePlugin.Qualification.Harness;

// The live plugin is compiled against the package as well as against the source tree.
#pragma warning disable CECLIENT5001

namespace LivePlugin.Qualification;

internal static partial class QualificationScenarios
{
	/// <summary>Exercise only a private scanner over the declared disposable target's scratch page.</summary>
	internal static string ScanDetails(string symbolName)
	{
		return RunMutating("scan_details", (observation, active, processId) =>
		{
			if (!TryResolveDeclaredScratch(observation, active, symbolName, processId, out Address scratch))
			{
				return observation.Complete();
			}

			Address start = scratch + ValueScanOffset;
			if (!active.Client.Memory.TryReadPrimitive(start, out int marker, out CheatEngineFailure failure) ||
				!active.Client.ValueScans.TryCreateSession(out IValueScanSession? session, out failure))
			{
				return observation.Boolean("ok", false).Failure("failure", failure).Complete();
			}

			bool verified;
			bool released;
			try
			{
				ValueScanFirstRequest first = ValueScanFirstRequest.Exact(ValueScanValue.FromInt32(marker))
					.WithRange(start, scratch + ScratchLength);
				verified = session is IValueScanDetailsSession details && VerifyScanDetails(observation, details, first, start);
			}
			finally
			{
				released = session.Release().IsComplete;
			}

			return observation.Boolean("released", released).Boolean("ok", verified && released).Complete();
		});
	}

	private static bool VerifyScanDetails(QualificationObservation observation, IValueScanDetailsSession session,
		ValueScanFirstRequest first, Address start)
	{
		if (!session.TryStartFirstScan(first, out CheatEngineFailure failure))
		{
			observation.Failure("startFailure", failure);
			return false;
		}

		// A tiny scratch scan can already be finished when sampled. Never require an intermediate percentage.
		bool progress = session.TryGetProgress(out _, out failure);
		observation.Boolean("progress", progress);
		if (!progress)
		{
			observation.Failure("progressFailure", failure);
		}

		if (!session.TryWaitForCompletion(out failure))
		{
			observation.Failure("waitFailure", failure);
			return false;
		}

		bool summary = VerifyScanSummary(observation, session);
		const string Name = "checkpoint";
		if (!session.TrySaveResults(Name, out failure) ||
			!session.TryGetSavedResults(out ImmutableArray<string> names, out failure))
		{
			observation.Failure("saveFailure", failure);
			return false;
		}

		string? baseline = names.FirstOrDefault(name => name.Equals(Name, StringComparison.OrdinalIgnoreCase));
		bool saved = baseline is not null && !session.TrySaveResults(Name, out CheatEngineFailure duplicate) &&
					 duplicate.Kind == CheatEngineFailureKind.OperationRejected;
		observation.Boolean("saved", saved);
		if (!saved)
		{
			return false;
		}

		if (!session.TryStartNextScan(ValueScanNextRequest.Unchanged(), baseline, out failure) ||
			!session.TryWaitForCompletion(out failure) ||
			!session.TryRead(new ValueScanReadRequest(0, ValueScanPageSize), out ValueScanPage page, out failure))
		{
			observation.Failure("compareFailure", failure);
			return false;
		}

		bool compared = page.Matches.Any(row => row.Address == start);
		bool reset = session.TryReset(out failure) && session.State == ValueScanSessionState.Created &&
					 !session.TryGetSummary(out _, out CheatEngineFailure stale) &&
					 stale.Kind == CheatEngineFailureKind.InvalidState;
		observation.Boolean("compared", compared).Boolean("reset", reset);
		return progress && summary && compared && reset;
	}

	private static bool VerifyScanSummary(QualificationObservation observation, IValueScanDetailsSession session)
	{
		if (!session.TryGetSummary(out ValueScanSummary snapshot, out CheatEngineFailure failure) ||
			!session.TryGetResultCount(out ulong count, out failure))
		{
			observation.Boolean("summary", false).Failure("summaryFailure", failure);
			return false;
		}

		bool summary = snapshot.LastScanType is { Length: > 0 } && !snapshot.ValueTruncated && count > 0 &&
					   (snapshot.FoundCount is null || snapshot.FoundCount == count);
		observation.Boolean("summary", summary);
		return summary;
	}
}
