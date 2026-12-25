using System.Collections.Immutable;

using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Dispatching;
using CheatEngine.Client.Inspection;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Inspection;

namespace CheatEngine.Client.Core.Domains;

/// <summary>Shares the bounded copy, cancellation and dispatch rules of read-only inspection services.</summary>
internal sealed class InspectionReader(ICheatEngineDispatcher dispatcher, CoreLifetime lifetime)
{
	private const int MaximumItems = 65_536;
	private readonly ICheatEngineDispatcher _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
	private readonly CoreLifetime _lifetime = lifetime ?? throw new ArgumentNullException(nameof(lifetime));

	internal delegate InspectionStatus ReadValue<T>(out T value);
	internal delegate InspectionStatus CopyItems<T>(Span<T> destination, out int count);

	internal static void ValidateRequest(InspectionCollectionRequest request)
	{
		if (request.MaximumItems is < 1 or > MaximumItems)
		{
			throw new ArgumentOutOfRangeException(nameof(request), request.MaximumItems,
				"The item limit must be between 1 and 65,536.");
		}
	}

	internal bool TryCopy<T>(string operation, InspectionCollectionRequest request, CopyItems<T> copy,
		out ImmutableArray<T> items, out CheatEngineFailure failure, CancellationToken cancellationToken)
	{
		ValidateRequest(request);

		bool success = TryRead(operation, Read, out items, out failure, cancellationToken);
		if (!success)
		{
			items = [];
		}

		return success;

		InspectionStatus Read(out ImmutableArray<T> result)
		{
			result = [];
			T[] buffer = new T[request.MaximumItems];
			InspectionStatus status = copy(buffer, out int count);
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

	internal bool TryRead<T>(string operation, ReadValue<T> read, out T value, out CheatEngineFailure failure,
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
