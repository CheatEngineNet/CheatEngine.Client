using System.Collections.Immutable;

using CheatEngine.Client.Debugging;
using CheatEngine.Client.Events;
using CheatEngine.Client.Inspection;
using CheatEngine.Client.Results;
using CheatEngine.Client.Tables;

using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Values;

using LivePlugin.Qualification.Harness;

namespace LivePlugin.Qualification;

internal static partial class QualificationScenarios
{
	private static IPluginSubscription? s_timer;
	private static IPluginSubscription? s_hotkey;
	private static IPluginSubscription? s_record;
	private static int s_ticks;
	private static int s_changes;
	private static int s_polls;

	internal static string PluginEvents(string step)
	{
		return RunMutating("plugin_events", (observation, active, processId) =>
		{
			if (step == "start")
			{
				if (active.Services.GetService(typeof(IPluginEventsClient)) is not IPluginEventsClient events ||
					!active.Client.Tables.TryGetRecordAt(0, out MemoryRecordSnapshot record, out CheatEngineFailure failure) ||
					!string.Equals(record.Content.Description, RecordDescription, StringComparison.Ordinal))
				{
					return observation.Boolean("ok", false).String("refusal", "MissingFixture").Complete();
				}

				s_polls = 0;
				s_ticks = 0;
				s_changes = 0;
				bool timer = events.TryStartTimer(50, static () => Interlocked.Increment(ref s_ticks), out s_timer, out failure);
				bool shortcut = events.TryRegisterHotkey([17, 16, 135], static () => { }, out s_hotkey, out failure);
				bool watch = events.TryWatchRecord(record.Id, false, static () => Interlocked.Increment(ref s_changes),
					out s_record, out failure);
				return observation.Boolean("ok", timer && shortcut && watch)
					.Boolean("registeredTimer", timer).Boolean("registeredKey", shortcut).Boolean("registeredRecord", watch).Complete();
			}

			bool ticked = Volatile.Read(ref s_ticks) > 0;
			bool changed = Volatile.Read(ref s_changes) > 0;
			if (step == "finish" && (!ticked || !changed) && ++s_polls < 10)
			{
				return observation.Boolean("pending", true).Complete();
			}

			bool key = s_hotkey is not null;
			bool recordReleased = s_record?.Release().IsComplete == true;
			bool hotkeyReleased = s_hotkey?.Release().IsComplete == true;
			bool timerReleased = s_timer?.Release().IsComplete == true;
			bool released = recordReleased && hotkeyReleased && timerReleased;
			s_record = null;
			s_hotkey = null;
			s_timer = null;
			return observation.Boolean("ok", ticked && changed && key && released).Boolean("timer", ticked)
				.Boolean("hotkey", key).Boolean("record", changed).Boolean("released", released).Complete();
		});
	}

	internal static string LocalDebugger()
	{
		return RunMutating("local_debugger", static (observation, active, processId) =>
		{
			if (active.Services.GetService(typeof(ILocalDebuggerClient)) is not ILocalDebuggerClient service ||
				!service.TryStart(processId, out ILocalDebuggerSession? session, out _))
			{
				return observation.Boolean("ok", false).Boolean("started", false).Complete();
			}

			bool started;
			bool points;
			bool paused;
			bool resumed;
			LeaseReleaseOutcome detached;
			try
			{
				started = session.TryGetState(out DebuggerObservation initial, out _) && initial.IsDebugging && initial.InterfaceCode == 1;
				points = session.TryGetBreakpoints(new InspectionCollectionRequest(16), out ImmutableArray<Address> list, out CheatEngineFailure failure)
					? list.IsEmpty
					: failure.Kind == CheatEngineFailureKind.NotFound;
				paused = session.TryPause(out _) && session.TryGetState(out DebuggerObservation stopped, out _) && stopped.IsPaused;
				resumed = session.TryResumeExecution(out _) && session.TryGetState(out DebuggerObservation running, out _) && !running.IsPaused;
			}
			finally
			{
				detached = session.Detach();
			}

			return observation.Boolean("ok", started && points && paused && resumed && detached.IsComplete)
				.Boolean("started", started).Boolean("breakpoints", points).Boolean("paused", paused)
				.Boolean("resumed", resumed).Boolean("detached", detached.IsComplete).Complete();
		});
	}
}
