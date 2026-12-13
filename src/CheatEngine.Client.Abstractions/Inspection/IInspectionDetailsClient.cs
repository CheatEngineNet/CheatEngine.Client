using System.Collections.Immutable;

using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Inspection;

/// <summary>Reads copied symbols, module classifications and debugger state without changing the host.</summary>
/// <remarks>
///     <b>Call-only.</b> Client provides this service through dependency injection. A minor release may add members.
///     Each read is a transient observation. It does not establish process identity. Calls observe cancellation
///     before dispatch. A missing CE global yields <see cref="CheatEngineFailureKind.CapabilityUnavailable" />.
///     Copied names are bounded to 4 MiB of UTF-8 per call across all entries.
/// </remarks>
public interface IInspectionDetailsClient
{
	/// <summary>Tries to read symbol handler readiness.</summary>
	/// <remarks>False on a successful read means CE reports that loading is incomplete. Independent providers may still be loading when true.</remarks>
	/// <param name="loaded">The copied result on success, otherwise the default value.</param>
	/// <param name="failure">The classified failure, or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True when the host supplied a complete result.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetSymbolsLoaded(out bool loaded,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Reads symbol handler readiness.</summary>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>False on a successful read means CE reports that loading is incomplete. Independent providers may still be loading when true.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The query failed.</exception>
	public bool GetSymbolsLoaded(CancellationToken cancellationToken = default);

	/// <summary>Tries to read registered symbols and their optional allocation metadata.</summary>
	/// <remarks>The result preserves CE order. A successful empty collection means CE returned no registered symbols.</remarks>
	/// <param name="request">A copy limit of 1 through 65,536 entries.</param>
	/// <param name="symbols">The copied result on success, otherwise an empty array.</param>
	/// <param name="failure">The classified failure, or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True when the host supplied a complete result.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="request" /> must allow 1 through 65,536 entries.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetRegisteredSymbols(InspectionCollectionRequest request,
		out ImmutableArray<RegisteredSymbolInfo> symbols,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Reads registered symbols and their optional allocation metadata.</summary>
	/// <param name="request">A copy limit of 1 through 65,536 entries.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>The result preserves CE order. A successful empty collection means CE returned no registered symbols.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="request" /> must allow 1 through 65,536 entries.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The query failed.</exception>
	public ImmutableArray<RegisteredSymbolInfo> GetRegisteredSymbols(InspectionCollectionRequest request,
		CancellationToken cancellationToken = default);

	/// <summary>Tries to read registered symbol list names and process identifiers.</summary>
	/// <remarks>Lists remain owned by CE. The result contains neither handles nor individual symbol definitions.</remarks>
	/// <param name="request">A copy limit of 1 through 65,536 entries.</param>
	/// <param name="lists">The copied result on success, otherwise an empty array.</param>
	/// <param name="failure">The classified failure, or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True when the host supplied a complete result.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="request" /> must allow 1 through 65,536 entries.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetRegisteredSymbolLists(InspectionCollectionRequest request,
		out ImmutableArray<RegisteredSymbolListInfo> lists,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Reads registered symbol list names and process identifiers.</summary>
	/// <param name="request">A copy limit of 1 through 65,536 entries.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>Lists remain owned by CE. The result contains neither handles nor individual symbol definitions.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="request" /> must allow 1 through 65,536 entries.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The query failed.</exception>
	public ImmutableArray<RegisteredSymbolListInfo> GetRegisteredSymbolLists(InspectionCollectionRequest request,
		CancellationToken cancellationToken = default);

	/// <summary>Tries to read the module lookup order for ambiguous names.</summary>
	/// <remarks>An empty result on success means CE reported no preferred modules.</remarks>
	/// <param name="request">A copy limit of 1 through 65,536 entries.</param>
	/// <param name="modules">The copied result on success, otherwise an empty array.</param>
	/// <param name="failure">The classified failure, or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True when the host supplied a complete result.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="request" /> must allow 1 through 65,536 entries.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetModulePreferences(InspectionCollectionRequest request,
		out ImmutableArray<string> modules,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Reads the module lookup order for ambiguous names.</summary>
	/// <param name="request">A copy limit of 1 through 65,536 entries.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>An empty result on success means CE reported no preferred modules.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="request" /> must allow 1 through 65,536 entries.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The query failed.</exception>
	public ImmutableArray<string> GetModulePreferences(InspectionCollectionRequest request,
		CancellationToken cancellationToken = default);

	/// <summary>Tries to read CE's module and system module classification.</summary>
	/// <remarks>The two flags are independent observations for the currently selected target.</remarks>
	/// <param name="address">An address in the selected target.</param>
	/// <param name="membership">The copied result on success, otherwise the default value.</param>
	/// <param name="failure">The classified failure, or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True when the host supplied a complete result.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetModuleMembership(Address address, out ModuleMembership membership,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Reads CE's module and system module classification.</summary>
	/// <param name="address">An address in the selected target.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>The two flags are independent observations for the currently selected target.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The query failed.</exception>
	public ModuleMembership GetModuleMembership(Address address, CancellationToken cancellationToken = default);

	/// <summary>Tries to read CE's pause and debugger state.</summary>
	/// <remarks>When the debugger is idle, details specific to an active session are null. The host can report a paused target independently.</remarks>
	/// <param name="observation">The copied result on success, otherwise the default value.</param>
	/// <param name="failure">The classified failure, or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True when the host supplied a complete result.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetDebuggerObservation(out DebuggerObservation observation,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Reads CE's pause and debugger state.</summary>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>When the debugger is idle, details specific to an active session are null. The host can report a paused target independently.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The query failed.</exception>
	public DebuggerObservation GetDebuggerObservation(CancellationToken cancellationToken = default);
}
