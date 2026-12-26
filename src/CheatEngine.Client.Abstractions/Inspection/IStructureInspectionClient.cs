using System.Collections.Immutable;

using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Inspection;

namespace CheatEngine.Client.Inspection;

/// <summary>Reads copied definitions from Cheat Engine's global structure list without accessing a target process.</summary>
/// <remarks>
///     <b>Call-only.</b> Resolve this service through dependency injection during one plugin activation.
///     Indices are zero-based and can change between calls. A page contains a fresh header and never follows pointers.
///     Each read limits individual names to 4,096 UTF-8 bytes and all names together to 4 MiB.
///     A missing host function returns <see cref="CheatEngineFailureKind.CapabilityUnavailable" />.
/// </remarks>
public interface IStructureInspectionClient
{
	/// <summary>Tries to copy the complete structure list in host order, including duplicate names.</summary>
	/// <param name="request">A copy limit of 1 through 65,536 definitions.</param>
	/// <param name="structures">All copied headers on success, otherwise an empty array.</param>
	/// <param name="failure">The classified failure, or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True for a complete list, including an empty one. Exceeding a limit returns false without a prefix.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The limit in <paramref name="request" /> is outside the supported range.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetStructures(InspectionCollectionRequest request, out ImmutableArray<StructureInfo> structures,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Copies the complete structure list in host order.</summary>
	/// <param name="request">A copy limit of 1 through 65,536 definitions.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>All copied headers, or an empty array if the host has no global definitions.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The limit in <paramref name="request" /> is outside the supported range.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The read failed or exceeded a limit.</exception>
	public ImmutableArray<StructureInfo> GetStructures(InspectionCollectionRequest request,
		CancellationToken cancellationToken = default);

	/// <summary>Tries to read a bounded page of field definitions and its current structure header.</summary>
	/// <param name="structureIndex">The zero-based position in the global list.</param>
	/// <param name="startIndex">The first field to copy. Starting at the element count returns an empty page.</param>
	/// <param name="request">A page size of 1 through 65,536 fields.</param>
	/// <param name="page">The copied page on success, otherwise the default value.</param>
	/// <param name="failure">The classified failure, or the default value on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True for a complete page. A missing definition or a start past the end returns false with NotFound.</returns>
	/// <exception cref="ArgumentOutOfRangeException">
	///     <paramref name="structureIndex" /> or <paramref name="startIndex" /> is negative, or the page size in
	///     <paramref name="request" /> is out of range.
	/// </exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryReadElements(int structureIndex, int startIndex, InspectionCollectionRequest request,
		out StructureElementPage page, out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Reads a bounded page of field definitions and its current structure header.</summary>
	/// <param name="structureIndex">The zero-based position in the global list.</param>
	/// <param name="startIndex">The first field to copy, including the end of the definition.</param>
	/// <param name="request">A page size of 1 through 65,536 fields.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>The copied page, preserving field order, overlapping offsets and raw variable type codes.</returns>
	/// <exception cref="ArgumentOutOfRangeException">
	///     <paramref name="structureIndex" /> or <paramref name="startIndex" /> is negative, or the page size in
	///     <paramref name="request" /> is out of range.
	/// </exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The definition was missing or the read failed.</exception>
	public StructureElementPage ReadElements(int structureIndex, int startIndex, InspectionCollectionRequest request,
		CancellationToken cancellationToken = default);
}
