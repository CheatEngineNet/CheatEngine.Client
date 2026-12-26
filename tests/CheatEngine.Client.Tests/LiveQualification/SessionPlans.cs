using System.Runtime.Versioning;

using LivePlugin.Qualification.Harness;

namespace CheatEngine.Client.Tests.LiveQualification;

/// <summary>A plugin bundle a session loads, built from the packed packages (<see cref="PluginBundleBuilder" />).</summary>
internal enum SessionBundle
{
	/// <summary>The qualification harness.</summary>
	Harness,

	/// <summary>Coexistence Plugin A.</summary>
	PluginA,

	/// <summary>Coexistence Plugin B.</summary>
	PluginB,

	/// <summary>The coexistence contender that exports Plugin A's collision global.</summary>
	PluginCollision,

	/// <summary>The plain CheatEngine.SDK 1.x neighbour, generated at run time (<see cref="NeighbourPluginSource" />).</summary>
	SdkNeighbour,

	/// <summary>The packed Templates package, instantiated as <c>QualTemplatePlugin</c>.</summary>
	Template
}

/// <summary>A disposable target a session starts from the sandbox.</summary>
/// <param name="Role">The target's role in the session's steps (<c>A</c>, <c>B</c>).</param>
/// <param name="Executable">The target image of the profile, for example <see cref="CheatEngineProfile.Target64" />.</param>
internal sealed record SessionTarget(string Role, string Executable);

/// <summary>What a session needs before its driver runs.</summary>
/// <param name="Targets">The targets to start.</param>
/// <param name="AuthorizedRole">The target the authorization manifest names, or <see langword="null" /> for none.</param>
/// <param name="Bundles">The bundles to build.</param>
/// <param name="EnableAutoAssembler">Whether the harness composes the Auto Assembler opt-in (Q35).</param>
/// <param name="TableRoot">Whether the harness gets a table root below the session directory (Q34).</param>
/// <param name="LifecycleSink">Whether the harness writes the lifecycle receipt sink (Q43).</param>
/// <param name="Fault">The harness fault switch of the session's first enable.</param>
/// <param name="FileAsProcessCopy">Whether the session opens a copy of the x64 target as a file (S3).</param>
internal sealed record SessionSetup(
	IReadOnlyList<SessionTarget> Targets,
	string? AuthorizedRole,
	IReadOnlyList<SessionBundle> Bundles,
	bool EnableAutoAssembler = false,
	bool TableRoot = false,
	bool LifecycleSink = false,
	FaultStage Fault = FaultStage.None,
	bool FileAsProcessCopy = false);

/// <summary>The run-time values a session's driver needs.</summary>
/// <param name="TranscriptPath">Where the driver writes its transcript.</param>
/// <param name="ProcessIds">The started targets, by role.</param>
/// <param name="PluginPaths">The plugin assemblies, by bundle.</param>
/// <param name="TargetModule">The file name of the module the module-scoped scans use.</param>
/// <param name="ModuleHeaderPattern">The first 8 bytes of that module's file, as an AOB pattern (Q27, Q28).</param>
/// <param name="AbsentPattern">A random 16-byte pattern (Q27, Q28).</param>
/// <param name="FirstMarker">The value-scan marker of the first scan (Q25).</param>
/// <param name="NextMarker">The value-scan marker of the next scan (Q26).</param>
/// <param name="FileAsProcessPath">The target copy S3 opens as a file, or <see langword="null" />.</param>
/// <param name="TemplateStatusGlobal">The Lua global the instantiated template exports (S6).</param>
internal sealed record SessionContext(
	string TranscriptPath,
	IReadOnlyDictionary<string, int> ProcessIds,
	IReadOnlyDictionary<SessionBundle, string> PluginPaths,
	string TargetModule,
	string ModuleHeaderPattern,
	string AbsentPattern,
	int FirstMarker,
	int NextMarker,
	string? FileAsProcessPath,
	string TemplateStatusGlobal)
{
	/// <summary>The process id of the target in <paramref name="role" />.</summary>
	internal int ProcessId(string role)
	{
		return ProcessIds.TryGetValue(role, out int processId)
			? processId
			: throw new InvalidOperationException($"The session started no target '{role}'.");
	}

	/// <summary>The plugin assembly of <paramref name="bundle" />.</summary>
	internal string PluginPath(SessionBundle bundle)
	{
		return PluginPaths.TryGetValue(bundle, out string? path)
			? path
			: throw new InvalidOperationException($"The session built no {bundle} bundle.");
	}
}

/// <summary>One session of the live qualification: its setup, its driver and its checks.</summary>
/// <param name="Session">The session id (S1 to S6; S5a and S5b are the two load orders of S5).</param>
/// <param name="Title">What the session establishes.</param>
/// <param name="Setup">What the runner prepares.</param>
/// <param name="Driver">The driver steps, from the run-time values.</param>
[SupportedOSPlatform("windows")]
internal sealed record QualificationSessionPlan(
	string Session,
	string Title,
	SessionSetup Setup,
	Func<SessionContext, IReadOnlyList<LuaDriverStep>> Driver)
{
	/// <summary>The checks the evaluators run on this session's evidence.</summary>
	internal IReadOnlyList<QualificationCheck> Checks => [.. ScenarioEvaluators.Checks.Where(check => check.Session == Session)];

	/// <summary>The value of the <c>Session</c> trait of the live fact that runs this session.</summary>
	internal string Trait => Session[..2];

	/// <summary>Only these fixtures need disabled Settings rows before the isolated host starts.</summary>
	internal IReadOnlyList<SessionBundle> Checklist => Session switch
	{
		"S2" => [SessionBundle.Harness],
		"S5a" or "S5b" => [SessionBundle.PluginA, SessionBundle.PluginB],
		_ => []
	};
}

/// <summary>
///     The sessions S1 to S6 of the live qualification (runner specification). Every Cheat Engine-level setup (opening
///     a target, allocating the scratch region, changing the pointer size, opening a file as a process, loading a
///     plugin) is a reviewed driver step; the Client work runs in the plugins. S2 and S5 apply Settings changes to private
///     fixture rows and verify the corresponding exported functions before recording a successful transition.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class SessionPlans
{
	/// <summary>The scratch symbol the driver allocates and registers in the authorized target.</summary>
	internal const string ScratchSymbol = LuaDriverScript.HarnessFunctionPrefix + "scratch";

	/// <summary>The Lua global the driver keeps a harness function in, to call it after a disable (Q16, CRIT-07).</summary>
	internal const string KeptFunctionGlobal = LuaDriverScript.HarnessFunctionPrefix + "driver_kept";

	/// <summary>The allocation names of S1 and S3.</summary>
	internal const string AllocationName = LuaDriverScript.HarnessFunctionPrefix + "allocation";

	internal const string SecondAllocationName = AllocationName + "_second";

	/// <summary>The symbol the harness registers for Q16.b.</summary>
	internal const string LeasedSymbol = LuaDriverScript.HarnessFunctionPrefix + "leased_symbol";

	/// <summary>The table files of Q34, below the session's table root.</summary>
	internal const string TableFile = LuaDriverScript.HarnessFunctionPrefix + "table.CT";

	internal const string OutsideTableFile = LuaDriverScript.HarnessFunctionPrefix + "table_outside.CT";

	/// <summary>The harness function whose presence tells the driver that the harness is enabled.</summary>
	internal const string HarnessStatus = LuaDriverScript.HarnessFunctionPrefix + "status";

	/// <summary>The coexistence globals the S5 steps call.</summary>
	internal const string AIdentity = "cheatengine_client_coexistence_a_identity";

	internal const string APing = "cheatengine_client_coexistence_a_ping";
	internal const string ACollision = "cheatengine_client_coexistence_a_collision";
	internal const string BIdentity = "cheatengine_client_coexistence_b_identity";
	internal const string BPing = "cheatengine_client_coexistence_b_ping";

	/// <summary>S1: the x64 core on gtutorial-x86_64, with the Auto Assembler opt-in, a table root and the sink.</summary>
	internal static QualificationSessionPlan S1
	{
		get;
	} = new("S1", "x64 core on gtutorial-x86_64",
		new SessionSetup([new SessionTarget("A", CheatEngineProfile.Target64)], "A", [SessionBundle.Harness],
			EnableAutoAssembler: true, TableRoot: true, LifecycleSink: true),
		static context =>
		[
			LuaDriverSteps.MainForm(),
			.. LuaDriverSteps.OpenProcess("open-process", context.ProcessId("A")),
			ScratchAllocation(),
			.. LoadHarness(context),
			LuaDriverSteps.Call("status", "status"),
			LuaDriverSteps.Call("runtime", "runtime"),
			ScratchDigest("scratch-digest-before"),
			LuaDriverSteps.Call("capabilities-probe", "capabilities", LuaLiteral.Integer(1)),
			ScratchDigest("scratch-digest-after"),
			LuaDriverSteps.Call("target-declare", "target_declare", LuaLiteral.String(ScratchSymbol)),
			.. RoundTrips("bytes-with-nul", "utf8-multibyte", "utf16-text", "utf16-with-nul", "int32-minus-one", "uint32-max",
				"int64-limits", "address-above-4gib"),
			LuaDriverSteps.Call("batch-partial", "memory_batch_partial", LuaLiteral.String(ScratchSymbol),
				LuaLiteral.Integer(0x10)),
			LuaDriverSteps.Lua("pointer-size-4", "setPointerSize(4)\nreturn \"4\""),
			LuaDriverSteps.Call("runtime-pointer-4", "runtime"),
			LuaDriverSteps.Call("pointer-width-refusal", "memory_roundtrip", LuaLiteral.String("address-above-4gib"),
				LuaLiteral.String(ScratchSymbol)),
			LuaDriverSteps.Lua("pointer-size-8", "setPointerSize(8)\nreturn \"8\""),
			LuaDriverSteps.Call("runtime-pointer-8", "runtime"),
			LuaDriverSteps.Call("assembly-comments", "assembly_comments", LuaLiteral.String(ScratchSymbol)),
			LuaDriverSteps.Call("host-status", "host_status"),
			LuaDriverSteps.Call("instruction-details", "instruction_details", LuaLiteral.String(ScratchSymbol)),
			LuaDriverSteps.Call("inspection-details", "inspection_details"),
			LuaDriverSteps.Lua("structure-inspection", """
				local inspect=assert(_G["cheatengine_client_qualification_structure_inspection"])
				assert(getStructureCount()==0,"expected an empty global structure list")
				local s=assert(createStructure('ClientInspectionFixture'))
				local listed=false
				local ok,result=pcall(function()
				  local a=assert(s.addElement())
				  a.Name='Counter'
				  a.Offset=0
				  a.Vartype=vtDword
				  local b=assert(s.addElement())
				  b.Name='Flag'
				  b.Offset=8
				  b.Vartype=vtByte
				  s.addToGlobalStructureList()
				  listed=true
				  return inspect()
				end)
				if listed then s.removeFromGlobalStructureList() end
				s.destroy()
				assert(ok,result)
				return result
				"""),
			LuaDriverSteps.Lua("structure-cleanup", "return getStructureCount()==0"),
			LuaDriverSteps.Call("instructions", "instructions", LuaLiteral.String(ScratchSymbol)),
			.. AobSteps(context),
			LuaDriverSteps.Call("value-scan-first", "value_scan", LuaLiteral.String("first"),
				LuaLiteral.String(ScratchSymbol), LuaLiteral.Integer(context.FirstMarker)),
			LuaDriverSteps.Call("value-scan-next", "value_scan", LuaLiteral.String("next"),
				LuaLiteral.String(ScratchSymbol), LuaLiteral.Integer(context.NextMarker)),
			LuaDriverSteps.Call("value-scan-reset", "value_scan", LuaLiteral.String("reset"),
				LuaLiteral.String(ScratchSymbol), LuaLiteral.Integer(0)),
			LuaDriverSteps.Call("value-scan-release", "value_scan", LuaLiteral.String("release"), LuaLiteral.String(""),
				LuaLiteral.Integer(0)),
			LuaDriverSteps.Call("value-scan-decimals", "value_scan", LuaLiteral.String("decimals"),
				LuaLiteral.String(ScratchSymbol), LuaLiteral.Integer(0)),
			LuaDriverSteps.Call("scan-details", "scan_details", LuaLiteral.String(ScratchSymbol)),
			Allocation("allocation-allocate", "allocate", AllocationName, 64),
			Allocation("allocation-state", "state", AllocationName, 0),
			Allocation("allocation-release", "release", AllocationName, 0),
			Patch("aa-check", "check", "benign"),
			Patch("aa-apply", "apply", "benign"),
			Patch("aa-release", "release", ""),
			Patch("aa-apply-failing", "apply", "failing"),
			LuaDriverSteps.Call("table-create", "table_create", LuaLiteral.String(ScratchSymbol)),
			LuaDriverSteps.Lua("table-destroy-record", """
				local record = getAddressList().getMemoryRecordByDescription("cheatengine_client_qualification_record")
				if record == nil then error("no harness record") end
				record.destroy()
				return "destroyed"
				"""),
			LuaDriverSteps.Call("table-probe-destroyed", "table_probe"),
			LuaDriverSteps.Call("table-create-again", "table_create", LuaLiteral.String(ScratchSymbol)),
			LuaDriverSteps.Call("table-save", "table_save", LuaLiteral.String(TableFile), LuaLiteral.Integer(0)),
			// Leave the old id live, but make a no-op load distinguishable from a real replacement.
			LuaDriverSteps.Lua("table-mark-unsaved", """
				local list = assert(getAddressList())
				assert(list.Count == 1, "unexpected test address list size")
				local record = assert(list.getMemoryRecord(0))
				assert(record.Description == "cheatengine_client_qualification_record", "unexpected test record")
				record.Description = "cheatengine_client_qualification_unsaved"
				return record.Description == "cheatengine_client_qualification_unsaved"
				"""),
			LuaDriverSteps.Call("table-load", "table_load", LuaLiteral.String(TableFile)),
			LuaDriverSteps.Call("table-probe-loaded", "table_probe"),
			LuaDriverSteps.Lua("table-verify-restored", """
				local list = assert(getAddressList())
				return list.Count == 1 and list.getMemoryRecord(0).Description == "cheatengine_client_qualification_record"
				"""),
			LuaDriverSteps.Call("table-save-outside", "table_save", LuaLiteral.String(OutsideTableFile),
				LuaLiteral.Integer(1)),
			LuaDriverSteps.Lua("table-details-setup", """
				local r=assert(getAddressList().getMemoryRecord(0))
				r.OffsetCount=1
				r.Offset[0]=16
				assert(createTableFile('client_probe.txt'))
				return true
				"""),
			LuaDriverSteps.Call("table-details", "table_details"),
			LuaDriverSteps.Lua("table-details-cleanup", """
				getAddressList().getMemoryRecord(0).OffsetCount=0
				local f=findTableFile('client_probe.txt')
				if f then f.delete() end
				return true
				"""),
			LuaDriverSteps.Call("plugin-events-start", "plugin_events", LuaLiteral.String("start")),
			LuaDriverSteps.Lua("plugin-events-change", """
				local r=assert(getAddressList().getMemoryRecord(0))
				assert(r.Description=='cheatengine_client_qualification_record')
				assert(r.CurrentAddress==getAddress('cheatengine_client_qualification_scratch'))
				local before=r.Value
				r.Value=before=='42' and '41' or '42'
				-- F24 alone avoids pressing any modifiers. Always release it, even on a failed hold.
				assert(not isKeyPressed(135))
				local sent,err=pcall(function() keyDown(135) sleep(180) end)
				keyUp(135)
				assert(sent,err)
				return r.Value~=before
				"""),
			LuaDriverSteps.Poll("plugin-events", "plugin_events", LuaDriverScript.ShortAttempts, LuaLiteral.String("finish")),
			LuaDriverSteps.Lua("plugin-events-removed", """
				local r=assert(getAddressList().getMemoryRecord(0))
				return r.OnValueChanged==nil
				"""),
			LuaDriverSteps.Call("symbol-register", "symbol_register", LuaLiteral.String(LeasedSymbol),
				LuaLiteral.String(ScratchSymbol)),
			LuaDriverSteps.Call("symbol-state-registered", "symbol_state", LuaLiteral.String(LeasedSymbol)),
			LuaDriverSteps.Call("symbol-release", "symbol_release", LuaLiteral.String(LeasedSymbol)),
			LuaDriverSteps.Call("symbol-state-released", "symbol_state", LuaLiteral.String(LeasedSymbol)),
			LuaDriverSteps.Call("worker-start", "worker_admission", LuaLiteral.String("start")),
			LuaDriverSteps.Poll("worker-result", "worker_admission", LuaDriverScript.ShortAttempts,
				LuaLiteral.String("result")),
			LuaDriverSteps.Lua("worker-probe-global",
				"return tostring(type(_G[\"cheatengine_client_qualification_worker_probe\"]))"),
			LuaDriverSteps.Call("integer-exact", "integer_echo", "9007199254740993"),
			LuaDriverSteps.Call("integer-float-below", "integer_echo", "9007199254740991.0"),
			LuaDriverSteps.Call("integer-float-2p53", "integer_echo", "2^53"),
			LuaDriverSteps.Call("address-exact", "address_echo", "0x7FFFFFFFFFFF"),
			LuaDriverSteps.Call("address-float-2p53", "address_echo", "2^53"),
			ObserveBreakpoint(context.ProcessId("A")),
			// Allow the 20-second removal deadline and a final tick for pause, resume and detach.
			LuaDriverSteps.Poll("local-debugger", "local_debugger", (2 * LuaDriverScript.ShortAttempts) + 1,
				LuaLiteral.String("finish"), LuaLiteral.String(ScratchSymbol)),
			LuaDriverSteps.Lua("check-removed", "local list=debug_getBreakpointList() return list==nil or next(list)==nil"),
			LuaDriverSteps.Call("logs", "logs"),
			LuaDriverSteps.SettingsProbe(),
			LuaDriverSteps.ClearAddressList()
		]);

	/// <summary>
	///     S2: lifecycle and faults, without the Auto Assembler opt-in and with the <c>ModuleOnDisabling</c> fault; the
	///     disable at <c>closeCE</c> reaches the lifecycle sink.
	/// </summary>
	internal static QualificationSessionPlan S2
	{
		get;
	} = new("S2", "lifecycle and faults",
		new SessionSetup([new SessionTarget("A", CheatEngineProfile.Target64)], "A", [SessionBundle.Harness],
			LifecycleSink: true, Fault: FaultStage.ModuleOnDisabling),
		static context =>
		[
			LuaDriverSteps.MainForm(),
			.. LuaDriverSteps.OpenProcess("open-process", context.ProcessId("A")),
			PluginChecklist.Enable("load-plugin", SessionBundle.Harness, HarnessStatus),
			LuaDriverSteps.GlobalReady("harness-ready", HarnessStatus),
			LuaDriverSteps.Call("status", "status"),
			LuaDriverSteps.Call("capabilities-policy", "capabilities", LuaLiteral.Integer(0)),
			Patch("aa-apply-refused", "apply", "benign"),
			LuaDriverSteps.Lua("keep-function",
				$"{KeptFunctionGlobal} = assert(_G[\"cheatengine_client_qualification_status\"])\nreturn \"kept\""),
			PluginChecklist.Disable("toggle-disable", SessionBundle.Harness, HarnessStatus),
			LuaDriverSteps.Lua("kept-function-after-disable", $"return {KeptFunctionGlobal}()"),
			PluginChecklist.Enable("toggle-enable", SessionBundle.Harness, HarnessStatus),
			LuaDriverSteps.Call("status-after-reenable", "status"),
			LuaDriverSteps.Lua("write-configure-fault", WriteFaultSwitch(context, FaultStage.Configure)),
			PluginChecklist.Disable("toggle-disable-for-fault", SessionBundle.Harness, HarnessStatus),
			PluginChecklist.FailEnable("toggle-enable-faulted", context.PluginPath(SessionBundle.Harness), HarnessStatus),
			LuaDriverSteps.Lua("restore-disabling-fault", WriteFaultSwitch(context, FaultStage.ModuleOnDisabling)),
			PluginChecklist.Enable("toggle-enable-after-fault", SessionBundle.Harness, HarnessStatus),
			LuaDriverSteps.Call("status-after-fault", "status"),
			LuaDriverSteps.Call("logs", "logs"),
			LuaDriverSteps.ClearAddressList()
		]);

	/// <summary>
	///     S3: target identity on two gtutorial-x86_64 instances: the leases made on A after Cheat Engine selects B, back
	///     on A, and on a copy opened as a file.
	/// </summary>
	internal static QualificationSessionPlan S3
	{
		get;
	} = new("S3", "target identity",
		new SessionSetup(
			[new SessionTarget("A", CheatEngineProfile.Target64), new SessionTarget("B", CheatEngineProfile.Target64)], "A",
			[SessionBundle.Harness], EnableAutoAssembler: true, FileAsProcessCopy: true),
		static context =>
		[
			LuaDriverSteps.MainForm(),
			.. LuaDriverSteps.OpenProcess("open-process-a", context.ProcessId("A")),
			ScratchAllocation(),
			.. LoadHarness(context),
			LuaDriverSteps.Call("target-declare", "target_declare", LuaLiteral.String(ScratchSymbol)),
			LuaDriverSteps.Call("runtime-on-a", "runtime"),
			Allocation("allocation-allocate", "allocate", AllocationName, 64),
			LuaDriverSteps.Call("value-scan-first", "value_scan", LuaLiteral.String("first"),
				LuaLiteral.String(ScratchSymbol), LuaLiteral.Integer(context.FirstMarker)),
			Patch("aa-apply", "apply", "benign"),
			.. LuaDriverSteps.OpenProcess("open-process-b", context.ProcessId("B")),
			LuaDriverSteps.Call("runtime-on-b", "runtime"),
			Allocation("allocation-state-on-b", "state", AllocationName, 0),
			Allocation("allocation-release-on-b", "release", AllocationName, 0),
			LuaDriverSteps.Call("value-scan-state-on-b", "value_scan", LuaLiteral.String("state"), LuaLiteral.String(""),
				LuaLiteral.Integer(0)),
			LuaDriverSteps.Call("value-scan-release-on-b", "value_scan", LuaLiteral.String("release"),
				LuaLiteral.String(""), LuaLiteral.Integer(0)),
			Patch("aa-state-on-b", "state", ""),
			Patch("aa-release-on-b", "release", ""),
			.. LuaDriverSteps.OpenProcess("open-process-a-again", context.ProcessId("A")),
			LuaDriverSteps.Call("runtime-back-on-a", "runtime"),
			Allocation("allocation-state-back-on-a", "state", AllocationName, 0),
			Allocation("allocation-allocate-new", "allocate", SecondAllocationName, 64),
			Allocation("allocation-release-new", "release", SecondAllocationName, 0),
			LuaDriverSteps.Lua("open-file-as-process",
				$"return openFileAsProcess({LuaLiteral.String(context.FileAsProcessPath ?? string.Empty)}, true)"),
			LuaDriverSteps.Call("runtime-file-as-process", "runtime"),
			Allocation("allocation-unidentified", "allocate-unidentified", AllocationName + "_file", 16),
			LuaDriverSteps.Call("value-scan-unidentified", "value_scan", LuaLiteral.String("create-unidentified"),
				LuaLiteral.String(""), LuaLiteral.Integer(0)),
			LuaDriverSteps.Call("aob-range-unidentified", "aob", LuaLiteral.String(context.ModuleHeaderPattern),
				LuaLiteral.String("@file-header"), LuaLiteral.Integer(100_000), LuaLiteral.Integer(0)),
			LuaDriverSteps.ClearAddressList()
		]);

	/// <summary>S4: the x86 target gtutorial-i386.</summary>
	internal static QualificationSessionPlan S4
	{
		get;
	} = new("S4", "x86 target on gtutorial-i386",
		new SessionSetup([new SessionTarget("A", CheatEngineProfile.Target32)], "A", [SessionBundle.Harness]),
		static context =>
		[
			LuaDriverSteps.MainForm(),
			.. LuaDriverSteps.OpenProcess("open-process", context.ProcessId("A")),
			ScratchAllocation(),
			.. LoadHarness(context),
			LuaDriverSteps.Call("target-declare", "target_declare", LuaLiteral.String(ScratchSymbol)),
			LuaDriverSteps.Call("runtime", "runtime"),
			.. RoundTrips("int64-limits", "address-above-4gib"),
			LuaDriverSteps.Call("aob-module", "aob", LuaLiteral.String(context.ModuleHeaderPattern),
				LuaLiteral.String(context.TargetModule), LuaLiteral.Integer(100_000), LuaLiteral.Integer(0)),
			LuaDriverSteps.Call("aob-module-absent", "aob", LuaLiteral.String(context.AbsentPattern),
				LuaLiteral.String(context.TargetModule), LuaLiteral.Integer(100_000), LuaLiteral.Integer(0)),
			LuaDriverSteps.Call("instructions", "instructions", LuaLiteral.String(ScratchSymbol)),
			LuaDriverSteps.ClearAddressList()
		]);

	/// <summary>S5a: coexistence in the order Plugin A, the SDK 1.x neighbour, Plugin B.</summary>
	internal static QualificationSessionPlan S5a
	{
		get;
	} = new("S5a", "coexistence: A, SDK 1.x neighbour, B", CoexistenceSetup(),
		static context => Coexistence(context, neighbourFirst: false));

	/// <summary>S5b: coexistence in the order the SDK 1.x neighbour, Plugin A, Plugin B.</summary>
	internal static QualificationSessionPlan S5b
	{
		get;
	} = new("S5b", "coexistence: SDK 1.x neighbour, A, B", CoexistenceSetup(),
		static context => Coexistence(context, neighbourFirst: true));

	/// <summary>S6: the template, instantiated from the packed Templates package and loaded (Q40).</summary>
	internal static QualificationSessionPlan S6
	{
		get;
	} = new("S6", "template clean install",
		new SessionSetup([], null, [SessionBundle.Template]),
		static context =>
		[
			LuaDriverSteps.MainForm(),
			LuaDriverSteps.LoadPlugin("load-template", context.PluginPath(SessionBundle.Template)),
			LuaDriverSteps.GlobalReady("template-ready", context.TemplateStatusGlobal),
			LuaDriverSteps.CallGlobal("template-status", context.TemplateStatusGlobal),
			LuaDriverSteps.ClearAddressList()
		]);

	/// <summary>Every session, in run order.</summary>
	internal static IReadOnlyList<QualificationSessionPlan> All => [S1, S2, S3, S4, S5a, S5b, S6];

	/// <summary>The plan of one session.</summary>
	internal static QualificationSessionPlan Get(string session)
	{
		return All.SingleOrDefault(plan => plan.Session == session) ??
			   throw new ArgumentException($"No session '{session}'.", nameof(session));
	}

	private static LuaDriverStep ObserveBreakpoint(int processId)
	{
		// Only the declared, harness-owned scratch allocation on the disposable tutorial is eligible.
		// A one-byte hardware watch observes a list entry without editing code or triggering a stop.
		return LuaDriverSteps.Lua("observe-breakpoint", $$"""
			local probe=_G["cheatengine_client_qualification_local_debugger"]
			local symbol={{LuaLiteral.String(ScratchSymbol)}}
			local scratch=assert(getAddressSafe(symbol))
			local function onTarget()
			  return getOpenedProcessID()=={{LuaLiteral.Integer(processId)}} and getAddressSafe(symbol)==scratch
			end
			assert(onTarget())
			local ready=probe('start',symbol)
			local installed,id=false,nil
			local function inspect()
			  if not ready:find('"ok":true',1,true) or not onTarget() then return end
			  installed,id=debug_setBreakpoint(scratch,1,bptWrite,bpmDebugRegister)
			  if installed then probe('observe',symbol) end
			end
			local ran,err=pcall(inspect)
			local removed
			if installed and onTarget() then
			  if id and debug_removeBreakpointByID then
			    removed=debug_removeBreakpointByID(id)
			  else
			    removed=debug_removeBreakpoint(scratch)
			  end
			end
			assert(ran,err)
			return installed and removed==true
			""");
	}

	private static LuaDriverStep ScratchAllocation()
	{
		string script = $"alloc({ScratchSymbol},4096)\nregistersymbol({ScratchSymbol})";
		return LuaDriverSteps.Lua("scratch-allocation", $"return tostring(autoAssemble({LuaLiteral.String(script)}))");
	}

	private static IEnumerable<LuaDriverStep> LoadHarness(SessionContext context)
	{
		yield return LuaDriverSteps.LoadPlugin("load-plugin", context.PluginPath(SessionBundle.Harness));
		yield return LuaDriverSteps.GlobalReady("harness-ready", LuaDriverScript.HarnessFunctionPrefix + "status");
	}

	/// <summary>
	///     Reads the whole scratch region through Cheat Engine (not the Client) and folds it into one number, with the
	///     opened process id, so Q45 can compare it around the capability probe.
	/// </summary>
	private static LuaDriverStep ScratchDigest(string step)
	{
		return LuaDriverSteps.Lua(step, $$"""
			local bytes = readBytes({{LuaLiteral.String(ScratchSymbol)}}, 4096, true)
			if bytes == nil then error("the scratch region is not readable") end
			local sum = 0
			for index = 1, #bytes do sum = (sum * 31 + bytes[index]) % 2147483647 end
			return getOpenedProcessID() .. ":" .. #bytes .. ":" .. sum
			""");
	}

	private static IEnumerable<LuaDriverStep> RoundTrips(params string[] kinds)
	{
		foreach (string kind in kinds)
		{
			yield return LuaDriverSteps.Call("roundtrip-" + kind, "memory_roundtrip", LuaLiteral.String(kind),
				LuaLiteral.String(ScratchSymbol));
		}
	}

	private static IEnumerable<LuaDriverStep> AobSteps(SessionContext context)
	{
		string header = LuaLiteral.String(context.ModuleHeaderPattern);
		string absent = LuaLiteral.String(context.AbsentPattern);
		string module = LuaLiteral.String(context.TargetModule);
		string none = LuaLiteral.String(string.Empty);
		yield return LuaDriverSteps.Call("aob-known", "aob", header, none, LuaLiteral.Integer(100), LuaLiteral.Integer(0));
		yield return LuaDriverSteps.Call("aob-absent", "aob", absent, none, LuaLiteral.Integer(100), LuaLiteral.Integer(0));
		yield return LuaDriverSteps.Call("aob-module", "aob", header, module, LuaLiteral.Integer(100_000),
			LuaLiteral.Integer(0));
		yield return LuaDriverSteps.Call("aob-module-absent", "aob", absent, module, LuaLiteral.Integer(100_000),
			LuaLiteral.Integer(0));
		yield return LuaDriverSteps.Call("aob-limit", "aob", header, none, LuaLiteral.Integer(1), LuaLiteral.Integer(0));
		yield return LuaDriverSteps.Call("aob-cancel", "aob", header, none, LuaLiteral.Integer(100), LuaLiteral.Integer(1));
	}

	private static LuaDriverStep Allocation(string step, string action, string name, long size)
	{
		return LuaDriverSteps.Call(step, "allocation", LuaLiteral.String(action), LuaLiteral.String(name),
			LuaLiteral.Integer(size));
	}

	private static LuaDriverStep Patch(string step, string action, string variant)
	{
		return LuaDriverSteps.Call(step, "aa_patch", LuaLiteral.String(action), LuaLiteral.String(variant));
	}

	/// <summary>
	///     Writes the harness fault switch the next enable reads: <c>Configure</c> for the enable that must fail (Q06),
	///     then S2's own <c>ModuleOnDisabling</c> again, so the enables after it keep the fault whose disable Q43 reads.
	/// </summary>
	private static string WriteFaultSwitch(SessionContext context, FaultStage stage)
	{
		string directory = Path.GetDirectoryName(context.PluginPath(SessionBundle.Harness)) ?? string.Empty;
		string path = LuaLiteral.String(Path.Combine(directory, QualificationFaultSwitch.FileName));
		string content = LuaLiteral.String(
			$$"""{ "schema": "{{QualificationFaultSwitch.Schema}}", "throwIn": "{{stage}}" }""");
		return $"""
			local file = assert(io.open({path}, "wb"))
			file:write({content})
			file:close()
			return "written"
			""";
	}

	private static SessionSetup CoexistenceSetup()
	{
		return new SessionSetup([], null,
			[SessionBundle.PluginA, SessionBundle.PluginB, SessionBundle.PluginCollision, SessionBundle.SdkNeighbour]);
	}

	private static IReadOnlyList<LuaDriverStep> Coexistence(SessionContext context, bool neighbourFirst)
	{
		LuaDriverStep[] neighbour =
		[
			LuaDriverSteps.LoadPlugin("load-neighbour", context.PluginPath(SessionBundle.SdkNeighbour)),
			LuaDriverSteps.GlobalReady("neighbour-ready", NeighbourPluginSource.IdentityGlobal)
		];
		LuaDriverStep[] pluginA =
		[
			PluginChecklist.Enable("load-plugin-a", SessionBundle.PluginA, AIdentity),
			LuaDriverSteps.GlobalReady("a-ready", AIdentity)
		];
		return
		[
			LuaDriverSteps.MainForm(),
			.. neighbourFirst ? neighbour : pluginA,
			.. neighbourFirst ? pluginA : neighbour,
			PluginChecklist.Enable("load-plugin-b", SessionBundle.PluginB, BIdentity),
			LuaDriverSteps.GlobalReady("b-ready", BIdentity),
			LuaDriverSteps.CallGlobal("a-identity", AIdentity),
			LuaDriverSteps.CallGlobal("b-identity", BIdentity),
			LuaDriverSteps.CallGlobal("neighbour-identity", NeighbourPluginSource.IdentityGlobal),
			LuaDriverSteps.CallGlobal("a-ping", APing),
			LuaDriverSteps.CallGlobal("b-ping", BPing),
			LuaDriverSteps.CallGlobal("a-collision-before", ACollision),
			LuaDriverSteps.LoadPlugin("load-collision", context.PluginPath(SessionBundle.PluginCollision)),
			LuaDriverSteps.CallGlobal("a-collision-after", ACollision),
			LuaDriverSteps.Lua("third-party-replace", $$"""
				cheatengine_client_coexistence_q16_third_party = function() return "ThirdParty=Q16" end
				{{APing}} = cheatengine_client_coexistence_q16_third_party
				return "replaced"
				"""),
			PluginChecklist.Disable("toggle-disable-a", SessionBundle.PluginA, AIdentity),
			LuaDriverSteps.Lua("third-party-survives", $$"""
				return tostring({{APing}} == cheatengine_client_coexistence_q16_third_party and {{AIdentity}} == nil and type({{BIdentity}}) == "function")
				"""),
			LuaDriverSteps.CallGlobal("b-ping-after-a-disabled", BPing),
			PluginChecklist.Disable("toggle-disable-b", SessionBundle.PluginB, BIdentity),
			LuaDriverSteps.ClearAddressList()
		];
	}
}
