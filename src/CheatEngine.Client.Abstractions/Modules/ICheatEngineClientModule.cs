namespace CheatEngine.Client.Modules;

/// <summary>A scoped feature that participates in the Cheat Engine client lifecycle.</summary>
/// <remarks>
///     <b>Implementable.</b> Applications implement this interface and the Client calls it. Its members are frozen for
///     the 2.x line.
/// </remarks>
public interface ICheatEngineClientModule
{
	/// <summary>Runs once per enable after the client scope and Lua runtime are active.</summary>
	/// <param name="client">
	///     The client for this activation. Use it only until <see cref="OnDisabling" /> returns.
	///     A later enable supplies a new client.
	/// </param>
	public void OnEnabled(ICheatEngineClient client);

	/// <summary>Runs before the client scope is disposed and the Lua runtime is detached.</summary>
	/// <param name="client">
	///     The client of the activation that is stopping. Release owned resources here and discard references
	///     to this client before the callback returns.
	/// </param>
	/// <remarks>
	///     If <see cref="OnEnabled" /> throws, rollback includes this module. Release only resources
	///     whose initialization completed. Modules whose startup was never attempted receive no callback.
	///     On normal disable this runs on Cheat Engine's main thread after
	///     <see cref="ICheatEngineClient.Stopping" /> was cancelled and before the activation releases what it owns.
	///     A call it makes on that thread can still read and change existing state and release leases, but cannot
	///     create a lease, attach, run Lua, instructions or Auto Assembler scripts, or load or save a table: see the
	///     deactivation callbacks of <see cref="ICheatEngineClient" />.
	/// </remarks>
	public void OnDisabling(ICheatEngineClient client);
}
