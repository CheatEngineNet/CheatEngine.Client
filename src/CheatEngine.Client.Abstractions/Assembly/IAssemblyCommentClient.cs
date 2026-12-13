using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Assembly;

/// <summary>Reads and edits Cheat Engine disassembler comments for the selected target.</summary>
/// <remarks>
///     <b>Call-only.</b> Client provides this service. A minor release may add members.
///     Resolve this service through dependency injection. Comments belong to the host and may persist after
///     plugin disable. Editing them never writes instructions or target memory. Each call checks the current
///     instruction profile independently. Cancellation is observed before dispatch. An expired or stopping
///     activation throws. After a failed edit inspect <see cref="CheatEngineFailure.HostEffect" /> before retrying.
/// </remarks>
public interface IAssemblyCommentClient
{
	/// <summary>Tries to read the entire comment at an instruction address.</summary>
	/// <param name="address">The address in the selected process.</param>
	/// <param name="comment">The text, or an empty string on absence or failure.</param>
	/// <param name="failure">The classified failure, or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True for a successful read, including an absent comment.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetComment(Address address, out string comment, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Reads the entire comment or throws if the host cannot supply it.</summary>
	/// <param name="address">The address in the selected process.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>The comment or an empty string if none exists.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host operation failed.</exception>
	public string GetComment(Address address, CancellationToken cancellationToken = default);

	/// <summary>Tries to replace the host comment with literal text.</summary>
	/// <param name="address">The address in the selected process.</param>
	/// <param name="comment">Text bounded by the configured string limit and 65,536 UTF-8 bytes. Empty clears the comment.</param>
	/// <param name="failure">The classified failure, or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True when the host call completed and the target still matched.</returns>
	/// <exception cref="ArgumentException"><paramref name="comment" /> is null, contains NUL or malformed UTF-16, or exceeds the byte limit.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TrySetComment(Address address, string comment, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Replaces the host comment or throws if the operation fails.</summary>
	/// <param name="address">The address in the selected process.</param>
	/// <param name="comment">Literal text subject to the same bounds as <see cref="TrySetComment" />.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <exception cref="ArgumentException"><paramref name="comment" /> is null, contains NUL or malformed UTF-16, or exceeds the byte limit.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host operation failed.</exception>
	public void SetComment(Address address, string comment, CancellationToken cancellationToken = default);

	/// <summary>Tries to remove the host comment at an address.</summary>
	/// <param name="address">The address in the selected process.</param>
	/// <param name="failure">The classified failure, or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True when the host call completed and the target still matched.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryClearComment(Address address, out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Clears the comment or throws if the operation fails.</summary>
	/// <param name="address">The address in the selected process.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host operation failed.</exception>
	public void ClearComment(Address address, CancellationToken cancellationToken = default);
}
