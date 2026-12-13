using System.Diagnostics.CodeAnalysis;

namespace CheatEngine.Client.Scanning;

/// <summary>A single sample from a running scan.</summary>
[Experimental(ClientExperimentalDiagnostics.ValueScans, UrlFormat = ClientExperimentalDiagnostics.UrlFormat)]
public readonly record struct ValueScanProgress
{
	/// <summary>Creates a snapshot independent of the scan session.</summary>
	/// <param name="totalAddressesToScan">The total work CE reports, possibly zero at startup.</param>
	/// <param name="currentlyScanned">The amount scanned so far.</param>
	/// <param name="resultsFound">The matches reported at this sample.</param>
	public ValueScanProgress(ulong totalAddressesToScan,
		ulong currentlyScanned,
		ulong resultsFound)
	{
		TotalAddressesToScan = totalAddressesToScan;
		CurrentlyScanned = currentlyScanned;
		ResultsFound = resultsFound;
	}

	/// <summary>The total work CE reports, possibly zero at startup.</summary>
	public ulong TotalAddressesToScan
	{
		get;
	}

	/// <summary>The amount scanned so far.</summary>
	public ulong CurrentlyScanned
	{
		get;
	}

	/// <summary>The matches reported at this sample.</summary>
	public ulong ResultsFound
	{
		get;
	}
}
