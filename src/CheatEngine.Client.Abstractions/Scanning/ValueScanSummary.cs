using System.Diagnostics.CodeAnalysis;

namespace CheatEngine.Client.Scanning;

/// <summary>CE metadata for the last completed scan. Missing fields are null.</summary>
[Experimental(ClientExperimentalDiagnostics.ValueScans, UrlFormat = ClientExperimentalDiagnostics.UrlFormat)]
public readonly record struct ValueScanSummary
{
	/// <summary>Creates a snapshot independent of the scan session.</summary>
	/// <param name="foundCount">The count CE reported on its scanner.</param>
	/// <param name="lastScanWasRegionScan">Whether the last scan was an unknown initial value scan.</param>
	/// <param name="lastScanValue">The last scanned text capped at 4,096 UTF-8 bytes.</param>
	/// <param name="valueTruncated">Whether the last value was shortened.</param>
	/// <param name="lastScanType">The host's scan type text.</param>
	public ValueScanSummary(ulong? foundCount,
		bool? lastScanWasRegionScan,
		string? lastScanValue,
		bool valueTruncated,
		string? lastScanType)
	{
		FoundCount = foundCount;
		LastScanWasRegionScan = lastScanWasRegionScan;
		LastScanValue = lastScanValue;
		ValueTruncated = valueTruncated;
		LastScanType = lastScanType;
	}

	/// <summary>The count CE reported on its scanner.</summary>
	public ulong? FoundCount
	{
		get;
	}

	/// <summary>Whether the last scan was an unknown initial value scan.</summary>
	public bool? LastScanWasRegionScan
	{
		get;
	}

	/// <summary>The last scanned text capped at 4,096 UTF-8 bytes.</summary>
	public string? LastScanValue
	{
		get;
	}

	/// <summary>Whether the last value was shortened.</summary>
	public bool ValueTruncated
	{
		get;
	}

	/// <summary>The host's scan type text.</summary>
	public string? LastScanType
	{
		get;
	}
}
