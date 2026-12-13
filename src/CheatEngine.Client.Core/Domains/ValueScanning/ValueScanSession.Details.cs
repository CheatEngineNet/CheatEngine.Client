using System.Collections.Immutable;

using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Results;
using CheatEngine.Client.Scanning;
using CheatEngine.SDK.Engine.Scanning.Values;

namespace CheatEngine.Client.Core.Domains.ValueScanning;

internal sealed partial class ValueScanSession
{
	private const string StartFirstOperation = "ValueScans.StartFirstScan";
	private const string StartNextOperation = "ValueScans.StartNextScan";
	private const string WaitOperation = "ValueScans.WaitForCompletion";
	private const string ProgressOperation = "ValueScans.GetProgress";
	private const string SummaryOperation = "ValueScans.GetSummary";
	private const string SaveOperation = "ValueScans.SaveResults";
	private const string ListOperation = "ValueScans.GetSavedResults";

	public bool TryStartFirstScan(ValueScanFirstRequest request, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default)
	{
		FirstScanRequest sdkRequest = ValueScanRequests.CreateFirst(request);
		return TryRun(StartFirstOperation,
			token => FirstScanOnMainThread(sdkRequest, request.ValueType, token, wait: false), out failure,
			cancellationToken);
	}

	public void StartFirstScan(ValueScanFirstRequest request, CancellationToken cancellationToken = default)
	{
		if (!TryStartFirstScan(request, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}
	}

	public bool TryStartNextScan(ValueScanNextRequest request, string? savedResultName,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		ValueScanRequests.ValidateNext(request);
		if (savedResultName is not null)
		{
			if (!MemoryScanSession.IsValidResultName(savedResultName))
			{
				throw new ArgumentException("Supply a result name other than TMP or UNDO.", nameof(savedResultName));
			}

			if (request.Comparison is < ValueScanComparison.Increased or > ValueScanComparison.Unchanged)
			{
				throw new ArgumentException("A saved baseline requires a relative comparison.", nameof(request));
			}

			if (savedResultName.Equals("FIRST", StringComparison.OrdinalIgnoreCase))
			{
				savedResultName = "FIRST";
			}
		}

		return TryRun(StartNextOperation, token => NextScanOnMainThread(request, token, wait: false, savedResultName),
			out failure, cancellationToken);
	}

	public void StartNextScan(ValueScanNextRequest request, string? savedResultName,
		CancellationToken cancellationToken = default)
	{
		if (!TryStartNextScan(request, savedResultName, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}
	}

	public bool TryWaitForCompletion(out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		return TryRun(WaitOperation, token => WaitForResults(WaitOperation, token), out failure, cancellationToken);
	}

	public void WaitForCompletion(CancellationToken cancellationToken = default)
	{
		if (!TryWaitForCompletion(out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}
	}

	public bool TryGetProgress(out ValueScanProgress progress, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default)
	{
		return TryReadDetails(ProgressOperation, static handle =>
		{
			MemoryScanProgress sample = handle.GetProgress();
			return new ValueScanProgress(sample.TotalAddressesToScan, sample.CurrentlyScanned, sample.ResultsFound);
		}, out progress, out failure, cancellationToken);
	}

	public ValueScanProgress GetProgress(CancellationToken cancellationToken = default)
	{
		if (!TryGetProgress(out ValueScanProgress progress, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return progress;
	}

	public bool TryGetSummary(out ValueScanSummary summary, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default)
	{
		return TryReadDetails(SummaryOperation, static handle =>
		{
			MemoryScanSummary result = handle.GetSummary();
			return new ValueScanSummary(result.FoundCount, result.LastScanWasRegionScan, result.LastScanValue,
				result.ValueTruncated, result.LastScanType);
		}, out summary, out failure, cancellationToken);
	}

	public ValueScanSummary GetSummary(CancellationToken cancellationToken = default)
	{
		if (!TryGetSummary(out ValueScanSummary summary, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return summary;
	}

	public bool TryGetSavedResults(out ImmutableArray<string> names, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default)
	{
		if (TryReadDetails(ListOperation, static handle => handle.GetSavedResults(), out names, out failure,
				cancellationToken))
		{
			return true;
		}

		names = [];
		return false;
	}

	public ImmutableArray<string> GetSavedResults(CancellationToken cancellationToken = default)
	{
		if (!TryGetSavedResults(out ImmutableArray<string> names, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return names;
	}

	public bool TrySaveResults(string name, out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		if (!MemoryScanSession.IsValidResultName(name) || name.Equals("FIRST", StringComparison.OrdinalIgnoreCase))
		{
			throw new ArgumentException("Choose a result name other than FIRST, TMP or UNDO.", nameof(name));
		}

		return TryRun(SaveOperation, token => SaveOnMainThread(name, token), out failure, cancellationToken);
	}

	public void SaveResults(string name, CancellationToken cancellationToken = default)
	{
		if (!TrySaveResults(name, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}
	}

	private CheatEngineFailure? SaveOnMainThread(string name, CancellationToken cancellationToken)
	{
		try
		{
			if (!_handle.TrySaveResults(name, cancellationToken))
			{
				return new CheatEngineFailure(CheatEngineFailureKind.OperationRejected, SaveOperation,
					"This scan session already contains the saved name.", null, CheatEngineHostEffect.NotStarted);
			}
		}
		catch (OperationCanceledException)
		{
			return CancellationMapping.BeforeNativeCall(SaveOperation);
		}
		catch (Exception fault) when (SdkBoundary.IsSdkFault(fault))
		{
			return SdkBoundary.Translate(SaveOperation, fault, ValueScanMapping.MutationFaultEffect(fault),
				_dispatcher.Lifetime);
		}

		return cancellationToken.IsCancellationRequested ? CancellationMapping.AfterNativeCall(SaveOperation) : null;
	}

	private bool TryReadDetails<T>(string operation, Func<IValueScanSessionHandle, T> read, out T result,
		out CheatEngineFailure failure, CancellationToken cancellationToken)
	{
		T copy = default!;
		bool success = TryRun(operation, ReadOnMainThread, out failure, cancellationToken);
		result = success ? copy : default!;
		return success;

		CheatEngineFailure? ReadOnMainThread(CancellationToken token)
		{
			try
			{
				copy = read(_handle);
			}
			catch (Exception fault) when (SdkBoundary.IsSdkFault(fault))
			{
				return SdkBoundary.Translate(operation, fault, ValueScanMapping.ReadFaultEffect(fault),
					_dispatcher.Lifetime);
			}

			return token.IsCancellationRequested ? CancellationMapping.AfterNativeCall(operation) : null;
		}
	}
}
