using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Assembly;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Assembly;

/// <summary>Reads instruction metadata and disassembles supplied bytes without editing target memory.</summary>
/// <remarks>
///     <b>Call-only.</b> Client provides this service through dependency injection. A minor release may add members.
///     Address-based reads validate the selected process and instruction profile. A byte preview uses the current
///     CE decoder mode. Cancellation is observed before dispatch. Copied results obey the configured memory limits.
/// </remarks>
public interface IInstructionDetailsClient
{
	/// <summary>Tries to disassemble a supplied byte sequence in CE's ambient decoder mode.</summary>
	/// <param name="bytes">One through 65,536 bytes, further bounded by the configured maximum read size.</param>
	/// <param name="origin">The origin for relative operands, or null for zero.</param>
	/// <param name="text">The complete textual preview. This operation does not select a target or read target bytes. On failure the output is empty.</param>
	/// <param name="failure">The classified failure or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True when the host supplied a valid response.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The byte count is outside its allowed range.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryDisassembleBytes(ReadOnlySpan<byte> bytes, Address? origin, out string text,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Disassembles a supplied byte sequence in CE's ambient decoder mode.</summary>
	/// <param name="bytes">One through 65,536 bytes, further bounded by the configured maximum read size.</param>
	/// <param name="origin">The origin for relative operands, or null for zero.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>The complete textual preview. This operation does not select a target or read target bytes.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The byte count is outside its allowed range.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host query failed.</exception>
	public string DisassembleBytes(ReadOnlySpan<byte> bytes, Address? origin = null,
		CancellationToken cancellationToken = default);

	/// <summary>Tries to read the address header separately from the line comment.</summary>
	/// <param name="address">The address in the selected process.</param>
	/// <param name="header">The copied header, or an empty string when CE supplies none. On failure the output is empty.</param>
	/// <param name="failure">The classified failure or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True when the host supplied a valid response.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetHeader(Address address, out string header,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Reads the address header separately from the line comment.</summary>
	/// <param name="address">The address in the selected process.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>The copied header, or an empty string when CE supplies none.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host query failed.</exception>
	public string GetHeader(Address address,
		CancellationToken cancellationToken = default);

	/// <summary>Tries to read CE's estimate of a function's boundaries.</summary>
	/// <param name="address">The address in the selected process.</param>
	/// <param name="range">The estimated boundaries, or null when no estimate is available. The host can guess incorrectly. On failure the output is the default value.</param>
	/// <param name="failure">The classified failure or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True when the host supplied a valid response.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryEstimateFunctionRange(Address address, out EstimatedFunctionRange? range,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Reads CE's estimate of a function's boundaries.</summary>
	/// <param name="address">The address in the selected process.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>The estimated boundaries, or null when no estimate is available. The host can guess incorrectly.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host query failed.</exception>
	public EstimatedFunctionRange? EstimateFunctionRange(Address address,
		CancellationToken cancellationToken = default);

	/// <summary>Tries to read one target instruction in a dedicated decoder.</summary>
	/// <param name="address">The address in the selected process.</param>
	/// <param name="instruction">Copied instruction fields and bytes independent of later decodes. The decoder is released before return. On failure the output is the default value.</param>
	/// <param name="failure">The classified failure or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True when the host supplied a valid response.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryDecodeInstruction(Address address, out DecodedInstruction instruction,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Reads one target instruction in a dedicated decoder.</summary>
	/// <param name="address">The address in the selected process.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>Copied instruction fields and bytes independent of later decodes. The decoder is released before return.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host query failed.</exception>
	public DecodedInstruction DecodeInstruction(Address address,
		CancellationToken cancellationToken = default);
}
