using CheatEngine.Client.Core.Infrastructure;
using CheatEngine.Client.Results;

namespace CheatEngine.Client.Core.Domains;

/// <summary>One cleanup attempt before a new lease could be published or registered.</summary>
/// <remarks>
///     A release fault must not hide a cancellation or a target change. Keep the primary failure and record
///     that cleanup was unconfirmed. The SDK owner may already be consumed, so never retry here.
/// </remarks>
internal readonly record struct UnpublishedRelease(LeaseReleaseOutcome Outcome, Exception? Fault)
{
	internal static UnpublishedRelease Capture<TOwner>(TOwner owner, Func<TOwner, LeaseReleaseOutcome> release)
	{
		try
		{
			return new UnpublishedRelease(release(owner), null);
		}
		catch (Exception fault) when (SdkBoundary.IsSdkFault(fault))
		{
			return new UnpublishedRelease(
				new LeaseReleaseOutcome(LeaseReleaseKind.CleanupUnconfirmed, CheatEngineHostEffect.Unknown), fault);
		}
	}

	internal CheatEngineFailure Report(CheatEngineFailure primary, string resource)
	{
		return Outcome.IsComplete
			? primary
			: OwnershipHandoff.WithUnconfirmedRelease(primary, resource, Outcome.Kind, Fault);
	}

	internal CheatEngineFailure RegistrationFailed(CoreLifetime lifetime, string operation, Exception registration,
		string resource)
	{
		Exception cause = Fault is null ? registration : new AggregateException(registration, Fault);
		return LeaseRegistration.Refused(lifetime, operation, cause, Outcome, resource);
	}
}
