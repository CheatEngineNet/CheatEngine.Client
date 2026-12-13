using CheatEngine.Client.Assembly;
using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Dispatching;
using CheatEngine.Client.Memory;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Assembly;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Core.Domains.Assembly;

/// <summary>One protected admission per request. Only an address-based operation requires a selected process.</summary>
internal sealed class InstructionDetailsClient : IInstructionDetailsClient
{
	private readonly ICheatEngineDispatcher _dispatcher;
	private readonly CoreLifetime _lifetime;
	private readonly IInstructionDetailsPort _port;
	private readonly int _textLimit;
	private readonly int _readLimit;

	internal InstructionDetailsClient(ICheatEngineDispatcher dispatcher, CoreLifetime lifetime, MemoryResourceLimits limits,
		IInstructionDetailsPort port)
	{
		_dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
		_lifetime = lifetime ?? throw new ArgumentNullException(nameof(lifetime));
		_port = port ?? throw new ArgumentNullException(nameof(port));
		MemoryResourceLimits validated = MemoryResourceLimitsCopy.CreateValidated(limits);
		_textLimit = Math.Min(validated.MaximumStringBytes, InstructionDetails.MaximumUtf8Bytes);
		_readLimit = Math.Min(validated.MaximumReadBytes, InstructionDetails.MaximumInputBytes);
	}

	private delegate InstructionOperationStatus ReadValue<T>(InstructionProfileObservation profile, out T value);

	public bool TryDisassembleBytes(ReadOnlySpan<byte> bytes, Address? origin, out string text,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		if (bytes.IsEmpty || bytes.Length > _readLimit)
		{
			throw new ArgumentOutOfRangeException(nameof(bytes), bytes.Length,
				$"A preview must contain between 1 and {_readLimit} bytes.");
		}

		byte[] copy = bytes.ToArray();
		return TryRead("InstructionDetails.DisassembleBytes", null, Read, string.Empty, out text,
			out failure, cancellationToken);

		InstructionOperationStatus Read(InstructionProfileObservation _, out string result)
		{
			return _port.DisassembleBytes(copy, origin, _textLimit, out result);
		}
	}

	public string DisassembleBytes(ReadOnlySpan<byte> bytes, Address? origin = null,
		CancellationToken cancellationToken = default)
	{
		if (!TryDisassembleBytes(bytes, origin, out string text, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return text;
	}

	public bool TryGetHeader(Address address, out string header,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		return TryRead("InstructionDetails.GetHeader", address, Read, string.Empty, out header,
			out failure, cancellationToken);

		InstructionOperationStatus Read(InstructionProfileObservation profile, out string result)
		{
			return _port.GetHeader(profile, address, _textLimit, out result);
		}
	}

	public string GetHeader(Address address, CancellationToken cancellationToken = default)
	{
		if (!TryGetHeader(address, out string header, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return header;
	}

	public bool TryEstimateFunctionRange(Address address, out EstimatedFunctionRange? range,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		return TryRead("InstructionDetails.EstimateFunctionRange", address, Read, null, out range,
			out failure, cancellationToken);

		InstructionOperationStatus Read(InstructionProfileObservation profile, out EstimatedFunctionRange? result)
		{
			return _port.EstimateFunctionRange(profile, address, out result);
		}
	}

	public EstimatedFunctionRange? EstimateFunctionRange(Address address, CancellationToken cancellationToken = default)
	{
		if (!TryEstimateFunctionRange(address, out EstimatedFunctionRange? range, out CheatEngineFailure failure,
				cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return range;
	}

	public bool TryDecodeInstruction(Address address, out DecodedInstruction instruction,
		out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		return TryRead("InstructionDetails.DecodeInstruction", address, Read, default, out instruction,
			out failure, cancellationToken);

		InstructionOperationStatus Read(InstructionProfileObservation profile, out DecodedInstruction result)
		{
			InstructionOperationStatus status = _port.DecodeInstruction(profile, address, _textLimit, out result);
			if (status != InstructionOperationStatus.Success)
			{
				return status;
			}

			if (result.Address != address || result.Bytes.IsDefaultOrEmpty)
			{
				return InstructionOperationStatus.InvalidResult;
			}

			return result.Bytes.Length > _readLimit ? InstructionOperationStatus.OutputTooLong : status;
		}
	}

	public DecodedInstruction DecodeInstruction(Address address, CancellationToken cancellationToken = default)
	{
		if (!TryDecodeInstruction(address, out DecodedInstruction instruction, out CheatEngineFailure failure,
				cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return instruction;
	}

	private bool TryRead<T>(string operation, Address? address, ReadValue<T> read, T empty, out T result,
		out CheatEngineFailure failure, CancellationToken cancellationToken)
	{
		result = empty;
		_lifetime.ThrowIfDispatchRefused(operation);
		T captured = empty;
		CheatEngineFailure? rejection = null;
		if (!SdkBoundary.TryInvoke(_dispatcher, operation, () =>
			{
				if (!_port.TryRunAdmitted(operation, Run, out CheatEngineFailure denied))
				{
					rejection = denied;
				}
			}, CheatEngineHostEffect.Unknown, _lifetime, out failure, cancellationToken))
		{
			return false;
		}

		if (rejection is { } refused)
		{
			failure = refused;
			return false;
		}

		result = captured;
		return true;

		void Run()
		{
			InstructionProfileObservation profile = default;
			if (address.HasValue)
			{
				rejection = InstructionMapping.ToFailure(operation, _port.ObserveProfile(out profile),
					InstructionCallPhase.ProfileObservation);
				if (rejection.HasValue)
				{
					return;
				}

				if (!profile.Accepts(address.Value))
				{
					rejection = InstructionMapping.AddressOutsideProfile(operation);
					return;
				}
			}

			rejection = InstructionMapping.ToFailure(operation, read(profile, out captured), InstructionCallPhase.Operation);
		}
	}
}
