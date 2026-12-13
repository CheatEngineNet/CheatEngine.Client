using CheatEngine.Client.Core.Domains;
using CheatEngine.SDK.Engine.Runtime;
using CheatEngine.SDK.Engine.Scanning.Aob;
using CheatEngine.SDK.Engine.Scanning.Values;
using CheatEngine.SDK.Engine.Targets;
using CheatEngine.SDK.Lua.Calls;

namespace CheatEngine.Client.Core.Tests.TestSupport;

/// <summary>Builds the copied SDK AOB outcomes and target observations that the AOB port doubles return.</summary>
internal static class AobHosts
{
	/// <summary>Gets the observation of a file opened as a process: no incarnation, the sentinel PID.</summary>
	internal static TargetSelectionFacts FileAsProcess => new(
		TargetSelectionObservationStatus.CurrentTargetFileAsProcess, TargetBackend.FileAsProcess, -1, null);

	/// <summary>Gets the observation of a CEServer target: a PID without a local incarnation.</summary>
	internal static TargetSelectionFacts Remote => new(
		TargetSelectionObservationStatus.CurrentTargetRemoteBackend, TargetBackend.CEServer, 42, null);

	/// <summary>Returns a qualified local selection (PID 42 by default).</summary>
	internal static TargetSelectionFacts Local(int processId = 42, long startedAtUtcTicks = 1_000)
	{
		return new TargetSelectionFacts(TargetSelectionObservationStatus.CurrentTargetQualified,
			TargetBackend.LocalProcess, processId, TargetObservations.Incarnation(processId, startedAtUtcTicks));
	}

	/// <summary>
	///     Returns a bounded result as the SDK reports it after a session was created and released: both owners
	///     <c>Released</c>, no stop required, and a host scan time when the scan completed. A
	///     <see cref="AobBoundedScanOutcomeKind.SessionCreationFailed" /> result carries the factory's
	///     <see cref="MemoryScanCreationStatus.NoScannerResult" /> instead of a successful creation.
	/// </summary>
	internal static AobBoundedHostResult Bounded(AobBoundedScanOutcomeKind kind, bool scanCompleted = true)
	{
		return new AobBoundedHostResult
		{
			Kind = kind,
			CreationStatus = kind == AobBoundedScanOutcomeKind.SessionCreationFailed
				? MemoryScanCreationStatus.NoScannerResult
				: MemoryScanCreationStatus.Success,
			LuaStatus = kind == AobBoundedScanOutcomeKind.ScanFailed ? LuaStatus.RuntimeError : LuaStatus.Ok,
			HostScanElapsed = scanCompleted ? TimeSpan.FromMilliseconds(5) : TimeSpan.Zero,
			FoundListRelease = TargetReleaseStatus.Released,
			MemScanRelease = TargetReleaseStatus.Released,
			ReleaseTermination = MemoryScanTerminationStatus.NotRequired
		};
	}

	/// <summary>Returns a global outcome whose target observations both denote the same local incarnation.</summary>
	internal static AobHostOutcome Outcome(AobScanOutcomeKind kind, int resultCount = 0)
	{
		return Outcome(kind, Local(), Local(), resultCount);
	}

	/// <summary>Returns a global outcome with explicit target observations.</summary>
	internal static AobHostOutcome Outcome(AobScanOutcomeKind kind, TargetSelectionFacts before,
		TargetSelectionFacts after, int resultCount = 0)
	{
		LuaStatus luaStatus = kind == AobScanOutcomeKind.ProtectedLuaFailure ? LuaStatus.RuntimeError : LuaStatus.Ok;
		return new AobHostOutcome(kind, luaStatus, resultCount, before, after);
	}
}
