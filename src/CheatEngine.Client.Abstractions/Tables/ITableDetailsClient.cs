using System.Collections.Immutable;

using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.AddressList;
using CheatEngine.SDK.Engine.Tables;

namespace CheatEngine.Client.Tables;

/// <summary>Reads table and record metadata as bounded copies, without retaining CE object handles.</summary>
/// <remarks>
///     <b>Call-only.</b> Resolve this service through dependency injection. Identifier checks share the current
///     <see cref="ITableClient" /> activation and its trusted table loads. A manual reload outside Client
///     cannot be detected. Always reacquire identifiers after a reload.
/// </remarks>
public interface ITableDetailsClient
{
	/// <summary>Tries to read the format version of the last table loaded in this host.</summary>
	/// <param name="version">The nonnegative format version reported by Cheat Engine. Zero can be a host default.</param>
	/// <param name="failure">The classified failure or default on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True only when the complete read succeeded.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetLoadedTableVersion(out int version, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Reads the format version of the last table loaded in this host or throws on failure.</summary>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>The nonnegative format version reported by Cheat Engine. Zero can be a host default.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host operation failed.</exception>
	public int GetLoadedTableVersion(CancellationToken cancellationToken = default);

	/// <summary>Tries to read the immediate child count without copying child records.</summary>
	/// <param name="id">A record identifier observed since the last trusted table load.</param>
	/// <param name="count">The immediate child count, which can be zero.</param>
	/// <param name="failure">The classified failure or default on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True only when the complete read succeeded.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetChildCount(MemoryRecordId id, out int count, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Reads the immediate child count without copying child records or throws on failure.</summary>
	/// <param name="id">A record identifier observed since the last trusted table load.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>The immediate child count, which can be zero.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host operation failed.</exception>
	public int GetChildCount(MemoryRecordId id, CancellationToken cancellationToken = default);

	/// <summary>Tries to read script text without executing it.</summary>
	/// <param name="id">A record identifier observed since the last trusted table load.</param>
	/// <param name="maximumBytes">Maximum UTF-8 bytes from 0 to 1,048,576, inclusive.</param>
	/// <param name="script">Null for a non-script record, otherwise the exact text including an empty script.</param>
	/// <param name="failure">The classified failure or default on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True only when the complete read succeeded.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="maximumBytes" /> is outside this range.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetScript(MemoryRecordId id, int maximumBytes, out string? script,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Reads script text without executing it or throws on failure.</summary>
	/// <param name="id">A record identifier observed since the last trusted table load.</param>
	/// <param name="maximumBytes">Maximum UTF-8 bytes from 0 to 1,048,576, inclusive.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>Null for a non-script record, otherwise the exact text including an empty script.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="maximumBytes" /> is outside this range.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host operation failed.</exception>
	public string? GetScript(MemoryRecordId id, int maximumBytes, CancellationToken cancellationToken = default);

	/// <summary>Tries to read all numeric offsets and expressions in CE index order.</summary>
	/// <param name="id">A record identifier observed since the last trusted table load.</param>
	/// <param name="request">A limit between 1 and 256 offsets, inclusive.</param>
	/// <param name="offsets">All copied offsets. A plain record returns an empty collection.</param>
	/// <param name="failure">The classified failure or default on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True only when the complete read succeeded.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="request" /> must allow 1 to 256 offsets.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetOffsets(MemoryRecordId id, MemoryRecordCollectionRequest request,
		out ImmutableArray<MemoryRecordOffset> offsets, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Reads all numeric offsets and expressions in CE index order or throws on failure.</summary>
	/// <param name="id">A record identifier observed since the last trusted table load.</param>
	/// <param name="request">A limit between 1 and 256 offsets, inclusive.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>All copied offsets. A plain record returns an empty collection.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="request" /> must allow 1 to 256 offsets.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host operation failed.</exception>
	public ImmutableArray<MemoryRecordOffset> GetOffsets(MemoryRecordId id, MemoryRecordCollectionRequest request,
		CancellationToken cancellationToken = default);

	/// <summary>Tries to read the structural group kind independently of child count.</summary>
	/// <param name="id">A record identifier observed since the last trusted table load.</param>
	/// <param name="kind">The observed record, group or address group kind.</param>
	/// <param name="failure">The classified failure or default on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True only when the complete read succeeded.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetGroupKind(MemoryRecordId id, out MemoryRecordGrouping kind, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Reads the structural group kind independently of child count or throws on failure.</summary>
	/// <param name="id">A record identifier observed since the last trusted table load.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>The observed record, group or address group kind.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host operation failed.</exception>
	public MemoryRecordGrouping GetGroupKind(MemoryRecordId id, CancellationToken cancellationToken = default);

	/// <summary>Tries to read cached readability and activation time without fetching the record value.</summary>
	/// <param name="id">A record identifier observed since the last trusted table load.</param>
	/// <param name="recordStatus">The cached flags and timing. A false readability flag is inconclusive before CE first reads the value.</param>
	/// <param name="failure">The classified failure or default on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True only when the complete read succeeded.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryGetDiagnostics(MemoryRecordId id, out MemoryRecordDiagnostics recordStatus, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Reads cached readability and activation time without fetching the record value or throws on failure.</summary>
	/// <param name="id">A record identifier observed since the last trusted table load.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>The cached flags and timing. A false readability flag is inconclusive before CE first reads the value.</returns>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host operation failed.</exception>
	public MemoryRecordDiagnostics GetDiagnostics(MemoryRecordId id, CancellationToken cancellationToken = default);

	/// <summary>Tries to read metadata for an embedded file without opening its stream.</summary>
	/// <param name="name">The embedded name, at most 4,096 UTF-8 bytes.</param>
	/// <param name="attachment">The copied metadata. A missing name is reported as a not-found failure.</param>
	/// <param name="failure">The classified failure or default on success.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>True only when the complete read succeeded.</returns>
	/// <exception cref="ArgumentException"><paramref name="name" /> is blank, malformed, too long or contains NUL.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	public bool TryFindAttachment(string name, out TableAttachmentInfo attachment, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Reads metadata for an embedded file without opening its stream or throws on failure.</summary>
	/// <param name="name">The embedded name, at most 4,096 UTF-8 bytes.</param>
	/// <param name="cancellationToken">Observed before dispatch.</param>
	/// <returns>The copied metadata. A missing name is reported as a not-found failure.</returns>
	/// <exception cref="ArgumentException"><paramref name="name" /> is blank, malformed, too long or contains NUL.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation is stopping or in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">The host operation failed.</exception>
	public TableAttachmentInfo FindAttachment(string name, CancellationToken cancellationToken = default);
}
