using System.Diagnostics.CodeAnalysis;

using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.AddressList;

namespace CheatEngine.Client.Events;

/// <summary>Registers plugin callbacks on the active CE host. Resolve through dependency injection.</summary>
/// <remarks>
///     <b>Call-only.</b> Keep handlers short. Release the subscription outside the handler. An event passes
///     no borrowed CE objects. The subscription records the most recent handler exception.
/// </remarks>
public interface IPluginEventsClient
{
	/// <summary>Tries to start a repeating timer with a positive interval in milliseconds.</summary>
	/// <param name="milliseconds">A positive interval between timer notifications, in milliseconds.</param>
	/// <param name="tick">A short callback invoked by CE on each tick.</param>
	/// <param name="subscription">The owned subscription on success, otherwise null.</param>
	/// <param name="failure">The classified failure on a false return, otherwise the default value.</param>
	/// <param name="cancellationToken">Observed before dispatch. Cancellation does not interrupt a host call in progress.</param>
	/// <returns>True when CE accepted the registration and Client took ownership.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="milliseconds" /> is zero or negative.</exception>
	/// <exception cref="ArgumentNullException"><paramref name="tick" /> is null.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	public bool TryStartTimer(int milliseconds, Action tick, [NotNullWhen(true)] out IPluginSubscription? subscription,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Starts a repeating timer or throws on refusal.</summary>
	/// <param name="milliseconds">A positive interval between timer notifications, in milliseconds.</param>
	/// <param name="tick">A short callback invoked by CE on each tick.</param>
	/// <param name="cancellationToken">Observed before dispatch. Cancellation does not interrupt a host call in progress.</param>
	/// <returns>The owned repeating timer subscription.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="milliseconds" /> is zero or negative.</exception>
	/// <exception cref="ArgumentNullException"><paramref name="tick" /> is null.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">Cheat Engine refused or failed the operation.</exception>
	public IPluginSubscription StartTimer(int milliseconds, Action tick, CancellationToken cancellationToken = default);

	/// <summary>Tries to register one to five distinct Windows virtual keys. A held key can repeat.</summary>
	/// <param name="keys">One to five distinct Windows virtual-key codes, each from 1 through 254.</param>
	/// <param name="handler">The callback to invoke when CE detects the chord. A held key can repeat.</param>
	/// <param name="subscription">The owned subscription on success, otherwise null.</param>
	/// <param name="failure">The classified failure on a false return, otherwise the default value.</param>
	/// <param name="cancellationToken">Observed before dispatch. Cancellation does not interrupt a host call in progress.</param>
	/// <returns>True when CE accepted the registration and Client took ownership.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="keys" /> contains fewer than one or more than five entries.</exception>
	/// <exception cref="ArgumentException"><paramref name="keys" /> contains a duplicate or an unsupported virtual-key code.</exception>
	/// <exception cref="ArgumentNullException"><paramref name="handler" /> is null.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	public bool TryRegisterHotkey(ReadOnlySpan<int> keys, Action handler, [NotNullWhen(true)] out IPluginSubscription? subscription,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default);

	/// <summary>Registers a shortcut or throws on refusal.</summary>
	/// <param name="keys">One to five distinct Windows virtual-key codes, each from 1 through 254.</param>
	/// <param name="handler">The callback to invoke when CE detects the chord. A held key can repeat.</param>
	/// <param name="cancellationToken">Observed before dispatch. Cancellation does not interrupt a host call in progress.</param>
	/// <returns>The owned shortcut subscription.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="keys" /> contains fewer than one or more than five entries.</exception>
	/// <exception cref="ArgumentException"><paramref name="keys" /> contains a duplicate or an unsupported virtual-key code.</exception>
	/// <exception cref="ArgumentNullException"><paramref name="handler" /> is null.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">Cheat Engine refused or failed the operation.</exception>
	public IPluginSubscription RegisterHotkey(ReadOnlySpan<int> keys, Action handler, CancellationToken cancellationToken = default);

	/// <summary>Tries to observe all changes or only user edits on one current record without replacing a handler.</summary>
	/// <param name="id">A record identifier from the current table.</param>
	/// <param name="userEditsOnly">True to observe user edits only, false to observe all reported value changes.</param>
	/// <param name="handler">The callback to notify. No record object or value is passed.</param>
	/// <param name="subscription">The owned subscription on success, otherwise null.</param>
	/// <param name="failure">The classified failure on a false return, otherwise the default value.</param>
	/// <param name="cancellationToken">Observed before dispatch. Cancellation does not interrupt a host call in progress.</param>
	/// <returns>True when CE accepted the registration and Client took ownership.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="handler" /> is null.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	public bool TryWatchRecord(MemoryRecordId id, bool userEditsOnly, Action handler,
		[NotNullWhen(true)] out IPluginSubscription? subscription, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default);

	/// <summary>Watches the specified record until release or record destruction. Re-register after table replacement.</summary>
	/// <param name="id">A record identifier from the current table.</param>
	/// <param name="userEditsOnly">True to observe user edits only, false to observe all reported value changes.</param>
	/// <param name="handler">The callback to notify. No record object or value is passed.</param>
	/// <param name="cancellationToken">Observed before dispatch. Cancellation does not interrupt a host call in progress.</param>
	/// <returns>The owned subscription for the chosen record event.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="handler" /> is null.</exception>
	/// <exception cref="CheatEngineActivationExpiredException">The plugin activation has ended.</exception>
	/// <exception cref="CheatEngineInvalidStateException">The activation or session is in an invalid state.</exception>
	/// <exception cref="CheatEngineOperationCanceledException">Cancellation was observed before dispatch.</exception>
	/// <exception cref="CheatEngineOperationException">Cheat Engine refused or failed the operation.</exception>
	public IPluginSubscription WatchRecord(MemoryRecordId id, bool userEditsOnly, Action handler,
		CancellationToken cancellationToken = default);
}

/// <summary>A callback owned by one Client activation. Release outside callbacks and check the outcome.</summary>
/// <remarks>
///     <b>Call-only.</b> Keep this lease while notifications are needed. Check
///     <see cref="ICheatEngineLease.Release" /> for the cleanup result.
/// </remarks>
public interface IPluginSubscription : ICheatEngineLease
{
	/// <summary>The last exception thrown by the handler, if any.</summary>
	public Exception? LastCallbackException
	{
		get;
	}
}
