using System.Collections.Immutable;

using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Dispatching;
using CheatEngine.Client.Inspection;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Core.Domains;

/// <summary>One protected host query per request. Unavailable and false observations stay distinct.</summary>
internal sealed class HostDiagnosticsClient(
	ICheatEngineDispatcher dispatcher,
	CoreLifetime lifetime,
	IHostDiagnosticsPort port) : IHostDiagnosticsClient
{
	private const int MaximumBreakpoints = 65_536;
	private readonly ICheatEngineDispatcher _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
	private readonly CoreLifetime _lifetime = lifetime ?? throw new ArgumentNullException(nameof(lifetime));
	private readonly IHostDiagnosticsPort _port = port ?? throw new ArgumentNullException(nameof(port));

	private delegate InspectionStatus ReadValue<T>(out T value);

	public bool TryGetBreakpoints(InspectionCollectionRequest request, out ImmutableArray<Address> breakpoints,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		if (request.MaximumItems is < 1 or > MaximumBreakpoints)
		{
			throw new ArgumentOutOfRangeException(nameof(request), request.MaximumItems,
				$"The breakpoint limit must be between 1 and {MaximumBreakpoints}.");
		}

		bool success = TryRead("HostDiagnostics.GetBreakpoints", Copy, out breakpoints, out failure, cancellationToken);
		if (!success)
		{
			breakpoints = [];
		}

		return success;

		InspectionStatus Copy(out ImmutableArray<Address> result)
		{
			result = [];
			Address[] buffer = new Address[request.MaximumItems];
			InspectionStatus status = _port.GetBreakpoints(buffer, out int count);
			if (status != InspectionStatus.Success)
			{
				return status;
			}

			if (count < 0 || count > buffer.Length)
			{
				return InspectionStatus.InvalidResult;
			}

			result = ImmutableArray.Create(buffer, 0, count);
			return InspectionStatus.Success;
		}
	}

	public ImmutableArray<Address> GetBreakpoints(InspectionCollectionRequest request,
		CancellationToken cancellationToken = default)
	{
		if (!TryGetBreakpoints(request, out ImmutableArray<Address> breakpoints, out CheatEngineFailure failure,
				cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return breakpoints;
	}

	public bool TryGetDebuggerStarted(out bool started, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default)
	{
		return TryRead("HostDiagnostics.GetDebuggerStarted", _port.GetDebuggerStarted, out started, out failure, cancellationToken);
	}

	public bool GetDebuggerStarted(CancellationToken cancellationToken = default)
	{
		if (!TryGetDebuggerStarted(out bool started, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return started;
	}

	public bool TryGetDebuggerPaused(out bool paused, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default)
	{
		return TryRead("HostDiagnostics.GetDebuggerPaused", _port.GetDebuggerPaused, out paused, out failure, cancellationToken);
	}

	public bool GetDebuggerPaused(CancellationToken cancellationToken = default)
	{
		if (!TryGetDebuggerPaused(out bool paused, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return paused;
	}

	public bool TryGetSpeedFactor(out double factor, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default)
	{
		return TryRead("HostDiagnostics.GetSpeedFactor", _port.GetSpeedFactor, out factor, out failure, cancellationToken);
	}

	public double GetSpeedFactor(CancellationToken cancellationToken = default)
	{
		if (!TryGetSpeedFactor(out double factor, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return factor;
	}

	public bool TryGetDbvmInitialized(out bool initialized, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default)
	{
		return TryRead("HostDiagnostics.GetDbvmInitialized", _port.GetDbvmInitialized, out initialized, out failure, cancellationToken);
	}

	public bool GetDbvmInitialized(CancellationToken cancellationToken = default)
	{
		if (!TryGetDbvmInitialized(out bool initialized, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return initialized;
	}

	private bool TryRead<T>(string operation, ReadValue<T> read, out T value, out CheatEngineFailure failure,
		CancellationToken cancellationToken)
	{
		_lifetime.ThrowIfDispatchRefused(operation);
		value = default!;
		T result = default!;
		InspectionStatus status = InspectionStatus.InvalidResult;
		if (!SdkBoundary.TryInvoke(_dispatcher, operation, () => status = read(out result),
				CheatEngineHostEffect.Unknown, _lifetime, out failure, cancellationToken) ||
			!InspectionClient.TryMap(status, operation, out failure))
		{
			return false;
		}

		value = result;
		return true;
	}
}
