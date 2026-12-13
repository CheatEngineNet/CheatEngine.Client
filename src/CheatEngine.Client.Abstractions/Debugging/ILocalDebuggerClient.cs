using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

using CheatEngine.Client.Inspection;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Debugging;

/// <summary>Starts Windows debugging on a selected local development process. Resolve through dependency injection.</summary>
/// <remarks>
///     <b>Call-only.</b> Use this service for a local development process that you control. The host must have
///     no active debugger or pause. Check the host before retrying a failed start.
/// </remarks>
public interface ILocalDebuggerClient
{
	/// <summary>Tries to start a new session. The expected PID must still be selected and running.</summary>
	/// <param name="expectedProcessId">The positive ID of the selected, running local process. The host process is excluded.</param>
	/// <param name="session">The owned debugger session on success, otherwise null.</param>
	/// <param name="failure">The classified failure on a false return, otherwise the default value.</param>
	/// <param name="cancellationToken">Observed before dispatch. Cancellation does not interrupt a host call in progress.</param>
	/// <returns>True when CE confirms the selected process has a new Windows debugging session.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="expectedProcessId" /> is zero or negative.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	public bool TryStart(int expectedProcessId, [NotNullWhen(true)] out ILocalDebuggerSession? session,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Starts a session or throws on refusal. Release before selecting a different process.</summary>
	/// <param name="expectedProcessId">The positive ID of the selected, running local process. The host process is excluded.</param>
	/// <param name="cancellationToken">Observed before dispatch. Cancellation does not interrupt a host call in progress.</param>
	/// <returns>The new session. Release it before changing the target.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="expectedProcessId" /> is zero or negative.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">Cheat Engine refused or failed the operation.</exception>
	public ILocalDebuggerSession Start(int expectedProcessId, CancellationToken cancellationToken = default);
}

/// <summary>Activation and target-bound debugger ownership. Use Release to detach and inspect the cleanup result.</summary>
/// <remarks>
///     <b>Call-only.</b> CE can report a paused process during a debugger stop. <see cref="ResumeExecution" />
///     handles a pause owned by this session or a debugger stop. Detaching can resume execution.
///     Leave debugger control to this lease until release.
/// </remarks>
public interface ILocalDebuggerSession : ICheatEngineLease
{
	/// <summary>The process ID verified at admission.</summary>
	public int ProcessId
	{
		get;
	}

	/// <summary>Tries to observe a running or stopped debug session.</summary>
	/// <param name="state">Sequential host observations on success, otherwise the default value.</param>
	/// <param name="failure">The classified failure on a false return, otherwise the default value.</param>
	/// <param name="cancellationToken">Observed before dispatch. Cancellation does not interrupt a host call in progress.</param>
	/// <returns>True when the selected process and active debugger could be verified.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	public bool TryGetState(out DebuggerObservation state, out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Reads the debugger status or throws on refusal.</summary>
	/// <param name="cancellationToken">Observed before dispatch. Cancellation does not interrupt a host call in progress.</param>
	/// <returns>A snapshot of the pause and debugger state. Individual flags can change between reads.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">Cheat Engine refused or failed the operation.</exception>
	public DebuggerObservation GetState(CancellationToken cancellationToken = default);

	/// <summary>Tries to copy existing breakpoint addresses within the requested limit.</summary>
	/// <param name="request">A limit of 1 through 65,536 addresses.</param>
	/// <param name="addresses">All reported breakpoint addresses on success, otherwise an empty array.</param>
	/// <param name="failure">The classified failure on a false return, otherwise the default value.</param>
	/// <param name="cancellationToken">Observed before dispatch. Cancellation does not interrupt a host call in progress.</param>
	/// <returns>True when the complete breakpoint list fit within the requested limit.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="request" /> must allow 1 through 65,536 addresses.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	public bool TryGetBreakpoints(InspectionCollectionRequest request, out ImmutableArray<Address> addresses,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Copies breakpoint addresses or throws on refusal.</summary>
	/// <param name="request">A limit of 1 through 65,536 addresses.</param>
	/// <param name="cancellationToken">Observed before dispatch. Cancellation does not interrupt a host call in progress.</param>
	/// <returns>A copy of the existing addresses in host order.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="request" /> must allow 1 through 65,536 addresses.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">Cheat Engine refused or failed the operation.</exception>
	public ImmutableArray<Address> GetBreakpoints(InspectionCollectionRequest request, CancellationToken cancellationToken = default);

	/// <summary>Tries to pause a running target without taking over an external pause.</summary>
	/// <param name="failure">The classified failure on a false return, otherwise the default value.</param>
	/// <param name="cancellationToken">Observed before dispatch. Cancellation does not interrupt a host call in progress.</param>
	/// <returns>True when the process is paused by this session.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	public bool TryPause(out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Pauses execution or throws on refusal.</summary>
	/// <param name="cancellationToken">Observed before dispatch. Cancellation does not interrupt a host call in progress.</param>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">Cheat Engine refused or failed the operation.</exception>
	public void Pause(CancellationToken cancellationToken = default);

	/// <summary>Tries to resume a session pause or continue a debugger stop.</summary>
	/// <param name="failure">The classified failure on a false return, otherwise the default value.</param>
	/// <param name="cancellationToken">Observed before dispatch. Cancellation does not interrupt a host call in progress.</param>
	/// <returns>True when the debugger session reports a running process.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	public bool TryResumeExecution(out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Resumes execution or throws on refusal.</summary>
	/// <param name="cancellationToken">Observed before dispatch. Cancellation does not interrupt a host call in progress.</param>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">Cheat Engine refused or failed the operation.</exception>
	public void ResumeExecution(CancellationToken cancellationToken = default);

	/// <summary>Ends this session using the same cleanup path as <see cref="ICheatEngineLease.Release"/>.</summary>
	/// <returns>The release outcome. Inspect it to confirm that the debugger detached.</returns>
	public LeaseReleaseOutcome Detach();
}
