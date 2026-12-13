using System.Collections.Immutable;

using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Inspection;

/// <summary>Reads debugger, speed and DBVM state on demand, without changing any of them.</summary>
/// <remarks>
///     <b>Call-only.</b> Client provides this service. A minor release may add members.
///     Resolve this service through dependency injection. Each call observes the host at that moment.
///     Results are independent of one another and are not associated with a process identity.
///     A missing function produces <see cref="CheatEngineFailureKind.CapabilityUnavailable" />.
///     Cancellation is observed before dispatch. An expired or stopping activation throws.
/// </remarks>
public interface IHostDiagnosticsClient
{
	/// <summary>Tries to copy the current debugger's complete breakpoint address list.</summary>
	/// <param name="request">A copy limit between 1 and 65,536 inclusive.</param>
	/// <param name="breakpoints">A complete snapshot on success, otherwise an empty array.</param>
	/// <param name="failure">The reason the list could not be read, or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True for a complete list, including an empty one. No debugger may produce <see cref="CheatEngineFailureKind.NotFound" />.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="request" /> must allow between 1 and 65,536 entries.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetBreakpoints(InspectionCollectionRequest request, out ImmutableArray<Address> breakpoints,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Copies the current debugger's breakpoint addresses or throws if the list is unavailable or too large.</summary>
	/// <param name="request">A copy limit between 1 and 65,536 inclusive.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>The complete snapshot in host order.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="request" /> must allow between 1 and 65,536 entries.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host operation failed.</exception>
	public ImmutableArray<Address> GetBreakpoints(InspectionCollectionRequest request,
		CancellationToken cancellationToken = default);

	/// <summary>Tries to read whether Cheat Engine has started its debugger.</summary>
	/// <param name="started">The reported value on success, otherwise false.</param>
	/// <param name="failure">The classified failure, or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True when the host supplied a valid value.</returns>
	/// <remarks>No debugger is started by this call.</remarks>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetDebuggerStarted(out bool started, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Reads whether Cheat Engine has started its debugger, or throws if unavailable.</summary>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>The value reported by the host.</returns>
	/// <remarks>No debugger is started by this call.</remarks>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host operation failed.</exception>
	public bool GetDebuggerStarted(CancellationToken cancellationToken = default);

	/// <summary>Tries to read whether the debugger is stopped at a break.</summary>
	/// <param name="paused">The reported value on success, otherwise false.</param>
	/// <param name="failure">The classified failure, or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True when the host supplied a valid value.</returns>
	/// <remarks>The call does not pause or resume the process.</remarks>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetDebuggerPaused(out bool paused, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Reads whether the debugger is stopped at a break, or throws if unavailable.</summary>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>The value reported by the host.</returns>
	/// <remarks>The call does not pause or resume the process.</remarks>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host operation failed.</exception>
	public bool GetDebuggerPaused(CancellationToken cancellationToken = default);

	/// <summary>Tries to read the last speed factor reported by Cheat Engine.</summary>
	/// <param name="factor">The reported value on success, otherwise zero.</param>
	/// <param name="failure">The classified failure, or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True when the host supplied a valid value.</returns>
	/// <remarks>The reported factor is a host setting. It does not prove that a speed modification is active.</remarks>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetSpeedFactor(out double factor, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Reads the last speed factor reported by Cheat Engine, or throws if unavailable.</summary>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>The value reported by the host.</returns>
	/// <remarks>The reported factor is a host setting. It does not prove that a speed modification is active.</remarks>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host operation failed.</exception>
	public double GetSpeedFactor(CancellationToken cancellationToken = default);

	/// <summary>Tries to read whether DBVM is already initialized.</summary>
	/// <param name="initialized">The reported value on success, otherwise false.</param>
	/// <param name="failure">The classified failure, or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True when the host supplied a valid value.</returns>
	/// <remarks>This never loads a driver or initializes DBVM. A failed query is distinct from an observed false result.</remarks>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetDbvmInitialized(out bool initialized, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Reads whether DBVM is already initialized, or throws if unavailable.</summary>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>The value reported by the host.</returns>
	/// <remarks>This never loads a driver or initializes DBVM. A failed query is distinct from an observed false result.</remarks>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host operation failed.</exception>
	public bool GetDbvmInitialized(CancellationToken cancellationToken = default);
}
