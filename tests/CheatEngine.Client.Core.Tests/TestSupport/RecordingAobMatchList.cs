using System.Diagnostics.CodeAnalysis;

using CheatEngine.Client.Core.Domains;
using CheatEngine.SDK.Engine.Targets;

namespace CheatEngine.Client.Core.Tests.TestSupport;

/// <summary>An in-memory AOB result list that records its reads and its single release.</summary>
internal sealed class RecordingAobMatchList(IReadOnlyList<string> items) : IAobMatchList
{
	internal int Count => items.Count;

	internal Action<int>? OnTryGetItem
	{
		get;
		init;
	}

	/// <summary>Gets the SDK status the release reports; <see cref="TargetReleaseStatus.Released" /> by default.</summary>
	internal TargetReleaseStatus ReleaseStatus
	{
		get;
		init;
	} = TargetReleaseStatus.Released;

	/// <summary>Gets an exception the release throws, breaking the port contract.</summary>
	internal Exception? ReleaseFailure
	{
		get;
		init;
	}

	internal int? ReportedCount
	{
		get;
		init;
	}

	internal bool CountAvailable
	{
		get;
		init;
	} = true;

	internal int CountCalls
	{
		get;
		private set;
	}

	internal int ItemCalls
	{
		get;
		private set;
	}

	internal int ReleaseCount
	{
		get;
		private set;
	}

	internal int? ReleaseThreadId
	{
		get;
		private set;
	}

	internal bool IsReleased => ReleaseCount > 0;

	public bool TryGetCount(out int count)
	{
		CountCalls++;
		count = ReportedCount ?? items.Count;
		return CountAvailable;
	}

	public bool TryGetItem(int index, [NotNullWhen(true)] out string? value)
	{
		ItemCalls++;
		OnTryGetItem?.Invoke(index);
		if ((uint) index >= items.Count)
		{
			value = null;
			return false;
		}

		value = items[index];
		return true;
	}

	public TargetReleaseStatus Release()
	{
		ReleaseCount++;
		ReleaseThreadId = Environment.CurrentManagedThreadId;
		if (ReleaseFailure is not null)
		{
			throw ReleaseFailure;
		}

		return ReleaseStatus;
	}
}
