using System.Text;

using CheatEngine.Client.Assembly;
using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Dispatching;
using CheatEngine.Client.Memory;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Assembly;
using CheatEngine.SDK.Engine.Values;

namespace CheatEngine.Client.Core.Domains.Assembly;

/// <summary>One admission covers profile observation and comment access. No edit is retried.</summary>
internal sealed class AssemblyCommentClient : IAssemblyCommentClient
{
	private const string Read = "AssemblyComments.GetComment";
	private const string Replace = "AssemblyComments.SetComment";
	private const string Remove = "AssemblyComments.ClearComment";
	private static readonly UTF8Encoding StrictUtf8 = new(false, true);

	private readonly ICheatEngineDispatcher _dispatcher;
	private readonly CoreLifetime _lifetime;
	private readonly IAssemblyCommentPort _port;
	private readonly int _limit;

	internal AssemblyCommentClient(ICheatEngineDispatcher dispatcher, CoreLifetime lifetime, MemoryResourceLimits limits,
		IAssemblyCommentPort port)
	{
		_dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
		_lifetime = lifetime ?? throw new ArgumentNullException(nameof(lifetime));
		_port = port ?? throw new ArgumentNullException(nameof(port));
		_limit = Math.Min(InstructionComments.MaximumUtf8Bytes,
			MemoryResourceLimitsCopy.CreateValidated(limits).MaximumStringBytes);
	}

	public bool TryGetComment(Address address, out string comment, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default)
	{
		return TryRun(Read, address, null, out comment, out failure, cancellationToken);
	}

	public string GetComment(Address address, CancellationToken cancellationToken = default)
	{
		if (!TryGetComment(address, out string comment, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}

		return comment;
	}

	public bool TrySetComment(Address address, string comment, out CheatEngineFailure failure,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(comment);
		if (comment.Length > _limit || comment.Contains('\0') || StrictUtf8.GetByteCount(comment) > _limit)
		{
			throw new ArgumentException($"A comment must fit in {_limit} UTF-8 bytes and contain no NUL.", nameof(comment));
		}

		return TryRun(Replace, address, comment, out _, out failure, cancellationToken);
	}

	public void SetComment(Address address, string comment, CancellationToken cancellationToken = default)
	{
		if (!TrySetComment(address, comment, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}
	}

	public bool TryClearComment(Address address, out CheatEngineFailure failure, CancellationToken cancellationToken = default)
	{
		return TryRun(Remove, address, string.Empty, out _, out failure, cancellationToken);
	}

	public void ClearComment(Address address, CancellationToken cancellationToken = default)
	{
		if (!TryClearComment(address, out CheatEngineFailure failure, cancellationToken))
		{
			failure.Throw(cancellationToken);
		}
	}

	private bool TryRun(string operation, Address address, string? replacement, out string comment,
		out CheatEngineFailure failure, CancellationToken cancellationToken)
	{
		comment = string.Empty;
		_lifetime.ThrowIfDispatchRefused(operation);
		string result = string.Empty;
		CheatEngineFailure? rejection = null;
		if (!SdkBoundary.TryInvoke(_dispatcher, operation, () =>
			{
				if (!_port.TryRunAdmitted(operation,
						() => rejection = Access(operation, address, replacement, out result),
						out CheatEngineFailure denied))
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

		comment = result;
		return true;
	}

	private CheatEngineFailure? Access(string operation, Address address, string? replacement, out string comment)
	{
		comment = string.Empty;
		InstructionOperationStatus status = _port.ObserveProfile(out InstructionProfileObservation profile);
		if (status != InstructionOperationStatus.Success)
		{
			return InstructionMapping.ToFailure(operation, status, InstructionCallPhase.ProfileObservation);
		}

		if (!profile.Accepts(address))
		{
			return InstructionMapping.AddressOutsideProfile(operation);
		}

		bool attempted = false;
		status = replacement is null
			? _port.ReadComment(profile, address, _limit, out comment)
			: _port.WriteComment(profile, address, replacement, out attempted);
		if (status == InstructionOperationStatus.Success)
		{
			return null;
		}

		CheatEngineHostEffect effect = (replacement, attempted) switch
		{
			(null, _) => InstructionMapping.ToHostEffect(status, InstructionCallPhase.Operation),
			(_, true) => CheatEngineHostEffect.Unknown,
			_ => CheatEngineHostEffect.NotStarted
		};
		return new CheatEngineFailure(InstructionMapping.ToFailureKind(status), operation,
			$"Cheat Engine comment access returned '{status}'.", hostEffect: effect);
	}
}
