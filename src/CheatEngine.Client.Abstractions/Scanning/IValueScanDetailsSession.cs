using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

using CheatEngine.Client.Results;

namespace CheatEngine.Client.Scanning;

/// <summary>Optional progress, summary and saved comparison operations for a plugin-owned value scan.</summary>
/// <remarks>
///     <b>Call-only.</b> Sessions returned by the built-in scanner support this interface. A split scan starts immediately.
///     Sample progress at intervals and call <see cref="WaitForCompletion" /> before reading results.
///     Release also settles an outstanding scan. Cancellation never interrupts a host call in progress.
///     Save names belong to this session and its current target and become stale on reset.
/// </remarks>
[Experimental(ClientExperimentalDiagnostics.ValueScans, UrlFormat = ClientExperimentalDiagnostics.UrlFormat)]
public interface IValueScanDetailsSession : IValueScanSession
{
	/// <summary>Tries to start a first scan and return before waiting.</summary>
	/// <param name="request">The bounded first scan.</param>
	/// <param name="failure">The refusal or failure on a false return.</param>
	/// <param name="cancellationToken">Observed before dispatch and between host operations.</param>
	/// <returns>True on success.</returns>
	/// <exception cref="ArgumentException"><paramref name="request" /> is uninitialized or contains invalid scan parameters.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	public bool TryStartFirstScan(ValueScanFirstRequest request, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Starts a first scan and returns before waiting.</summary>
	/// <param name="request">The bounded first scan.</param>
	/// <param name="cancellationToken">Observed before dispatch and between host operations.</param>
	/// <exception cref="ArgumentException"><paramref name="request" /> is uninitialized or contains invalid scan parameters.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch or between host operations.</exception>
	/// <exception cref="CheatEngineOperationException">Cheat Engine refused or failed the operation.</exception>
	public void StartFirstScan(ValueScanFirstRequest request, CancellationToken cancellationToken = default);

	/// <summary>Tries to start a comparison and return before waiting.</summary>
	/// <param name="request">The next comparison over current results.</param>
	/// <param name="savedResultName">A saved baseline or FIRST for relative comparisons, or null for the previous scan.</param>
	/// <param name="failure">The refusal or failure on a false return.</param>
	/// <param name="cancellationToken">Observed before dispatch and between host operations.</param>
	/// <returns>True on success.</returns>
	/// <exception cref="ArgumentException"><paramref name="request" /> is invalid, <paramref name="savedResultName" /> is malformed, or the comparison cannot use a saved baseline.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	public bool TryStartNextScan(ValueScanNextRequest request, string? savedResultName,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Starts a comparison and returns before waiting.</summary>
	/// <param name="request">The next comparison over current results.</param>
	/// <param name="savedResultName">A saved baseline or FIRST for relative comparisons, or null for the previous scan.</param>
	/// <param name="cancellationToken">Observed before dispatch and between host operations.</param>
	/// <exception cref="ArgumentException"><paramref name="request" /> is invalid, <paramref name="savedResultName" /> is malformed, or the comparison cannot use a saved baseline.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch or between host operations.</exception>
	/// <exception cref="CheatEngineOperationException">Cheat Engine refused or failed the operation.</exception>
	public void StartNextScan(ValueScanNextRequest request, string? savedResultName,
		CancellationToken cancellationToken = default);

	/// <summary>Tries to sample the outstanding scan without waiting.</summary>
	/// <param name="progress">Copied counters. Only a successful wait confirms completion.</param>
	/// <param name="failure">The refusal or failure on a false return.</param>
	/// <param name="cancellationToken">Observed before dispatch and between host operations.</param>
	/// <returns>True on success.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	public bool TryGetProgress(out ValueScanProgress progress, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Samples the outstanding scan without waiting.</summary>
	/// <param name="cancellationToken">Observed before dispatch and between host operations.</param>
	/// <returns>Copied counters. Only a successful wait confirms completion.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch or between host operations.</exception>
	/// <exception cref="CheatEngineOperationException">Cheat Engine refused or failed the operation.</exception>
	public ValueScanProgress GetProgress(CancellationToken cancellationToken = default);

	/// <summary>Tries to wait for the outstanding scan and initialize its results.</summary>
	/// <param name="failure">The refusal or failure on a false return.</param>
	/// <param name="cancellationToken">Observed before dispatch and between host operations.</param>
	/// <returns>True on success.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	public bool TryWaitForCompletion(out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Waits for the outstanding scan and initializes its results.</summary>
	/// <param name="cancellationToken">Observed before dispatch and between host operations.</param>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch or between host operations.</exception>
	/// <exception cref="CheatEngineOperationException">Cheat Engine refused or failed the operation.</exception>
	public void WaitForCompletion(CancellationToken cancellationToken = default);

	/// <summary>Tries to copy the last completed scan's metadata.</summary>
	/// <param name="summary">The copied summary. Absent properties stay unknown.</param>
	/// <param name="failure">The refusal or failure on a false return.</param>
	/// <param name="cancellationToken">Observed before dispatch and between host operations.</param>
	/// <returns>True on success.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	public bool TryGetSummary(out ValueScanSummary summary, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Copies the last completed scan's metadata.</summary>
	/// <param name="cancellationToken">Observed before dispatch and between host operations.</param>
	/// <returns>The copied summary. Absent properties stay unknown.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch or between host operations.</exception>
	/// <exception cref="CheatEngineOperationException">Cheat Engine refused or failed the operation.</exception>
	public ValueScanSummary GetSummary(CancellationToken cancellationToken = default);

	/// <summary>Tries to save the current results under a new name.</summary>
	/// <param name="name">One to 64 ASCII letters, digits, underscores or hyphens. FIRST, TMP and UNDO are reserved.</param>
	/// <param name="failure">The refusal or failure on a false return.</param>
	/// <param name="cancellationToken">Observed before dispatch and between host operations.</param>
	/// <returns>True on success.</returns>
	/// <exception cref="ArgumentException"><paramref name="name" /> is invalid or reserved for the first scan.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	public bool TrySaveResults(string name, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Saves the current results under a new name.</summary>
	/// <param name="name">One to 64 ASCII letters, digits, underscores or hyphens. FIRST, TMP and UNDO are reserved.</param>
	/// <param name="cancellationToken">Observed before dispatch and between host operations.</param>
	/// <exception cref="ArgumentException"><paramref name="name" /> is invalid or reserved for the first scan.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch or between host operations.</exception>
	/// <exception cref="CheatEngineOperationException">Cheat Engine refused or failed the operation.</exception>
	public void SaveResults(string name, CancellationToken cancellationToken = default);

	/// <summary>Tries to copy this session's saved comparison names.</summary>
	/// <param name="names">At most 1,024 names, including FIRST if the host lists it.</param>
	/// <param name="failure">The refusal or failure on a false return.</param>
	/// <param name="cancellationToken">Observed before dispatch and between host operations.</param>
	/// <returns>True on success.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	public bool TryGetSavedResults(out ImmutableArray<string> names, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Copies this session's saved comparison names.</summary>
	/// <param name="cancellationToken">Observed before dispatch and between host operations.</param>
	/// <returns>At most 1,024 names, including FIRST if the host lists it.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch or between host operations.</exception>
	/// <exception cref="CheatEngineOperationException">Cheat Engine refused or failed the operation.</exception>
	public ImmutableArray<string> GetSavedResults(CancellationToken cancellationToken = default);
}
