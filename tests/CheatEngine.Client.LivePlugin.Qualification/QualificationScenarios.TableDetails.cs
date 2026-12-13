using System.Collections.Immutable;

using CheatEngine.Client.Results;
using CheatEngine.Client.Tables;
using CheatEngine.SDK.Engine.AddressList;
using CheatEngine.SDK.Engine.Tables;

using LivePlugin.Qualification.Harness;

namespace LivePlugin.Qualification;

internal static partial class QualificationScenarios
{
	/// <summary>Reads the isolated driver's record and attachment through the current activation.</summary>
	internal static string TableDetails()
	{
		return Guarded("table_details", static observation =>
		{
			if (!QualificationSession.TryGetActive(out QualificationSession.ActiveClient? active))
			{
				return Inactive(observation);
			}

			if (active.Services.GetService(typeof(ITableDetailsClient)) is not ITableDetailsClient details)
			{
				return observation.Boolean("ok", false).String("refusal", "NoTableDetailsService").Complete();
			}

			if (!active.Client.Tables.TryGetRecordAt(0, out MemoryRecordSnapshot record, out CheatEngineFailure failure))
			{
				return observation.Boolean("ok", false).Failure("failure", failure).Complete();
			}

			if (!string.Equals(record.Content.Description, RecordDescription, StringComparison.Ordinal))
			{
				return observation.Boolean("ok", false).String("refusal", "UnexpectedRecord").Complete();
			}

			bool count = details.TryGetChildCount(record.Id, out int children, out _) && children == 0;
			bool script = details.TryGetScript(record.Id, 64, out string? text, out _) && text is null;
			bool format = details.TryGetLoadedTableVersion(out int version, out _) && version >= 0;
			bool offsets = details.TryGetOffsets(record.Id, new MemoryRecordCollectionRequest(2),
				out ImmutableArray<MemoryRecordOffset> items, out _) && items.Length == 1 && items[0].Value == 16 &&
				!string.IsNullOrEmpty(items[0].Expression);
			bool group = details.TryGetGroupKind(record.Id, out MemoryRecordGrouping kind, out _) &&
						 kind == MemoryRecordGrouping.Record;
			bool recordStatus = details.TryGetDiagnostics(record.Id, out MemoryRecordDiagnostics state, out _) &&
						  state.ProcessingMilliseconds is null;

			const string FileName = "client_probe.txt";
			bool file = details.TryFindAttachment(FileName, out TableAttachmentInfo attachment, out _) &&
						string.Equals(attachment.Name, FileName, StringComparison.Ordinal) &&
						!details.TryFindAttachment(NamePrefix + "absent.txt", out _, out failure) &&
						failure.Kind == CheatEngineFailureKind.NotFound;
			return observation.Boolean("ok", count && script && format && offsets && group && recordStatus && file)
				.Boolean("childCount", count).Boolean("scriptStatus", script).Boolean("tableVersion", format)
				.Boolean("offsets", offsets).Boolean("groupKind", group).Boolean("recordStatus", recordStatus)
				.Boolean("attachment", file).Complete();
		});
	}
}
