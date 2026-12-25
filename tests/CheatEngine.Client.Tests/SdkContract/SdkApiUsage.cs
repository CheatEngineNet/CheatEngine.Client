using CheatEngine.SDK.Engine.AddressList;
using CheatEngine.SDK.Engine.Allocation;
using CheatEngine.SDK.Engine.Assembly;
using CheatEngine.SDK.Engine.Debugging;
using CheatEngine.SDK.Engine.Enums;
using CheatEngine.SDK.Engine.Errors;
using CheatEngine.SDK.Engine.Events;
using CheatEngine.SDK.Engine.Inspection;
using CheatEngine.SDK.Engine.Memory;
using CheatEngine.SDK.Engine.Objects;
using CheatEngine.SDK.Engine.Processes;
using CheatEngine.SDK.Engine.Runtime;
using CheatEngine.SDK.Engine.Scanning.Aob;
using CheatEngine.SDK.Engine.Scanning.Values;
using CheatEngine.SDK.Engine.Tables;
using CheatEngine.SDK.Engine.Targets;
using CheatEngine.SDK.Engine.Values;
using CheatEngine.SDK.Hosting.Context;
using CheatEngine.SDK.Hosting.Diagnostics;
using CheatEngine.SDK.Hosting.Plugin;
using CheatEngine.SDK.Hosting.Threading;
using CheatEngine.SDK.Lua.Calls;
using CheatEngine.SDK.Lua.Runtime;
using CheatEngine.SDK.Lua.State;

namespace CheatEngine.Client.Tests.SdkContract;

/// <summary>
///     Compile-only map of every member of the consumed CheatEngine.SDK (the pin of <c>eng/CheatEngineSdk.props</c>)
///     that the shipped Client assemblies consume (Q48).
/// </summary>
/// <remarks>
///     <para>
///         <b>Never call these methods.</b> They exist so that a candidate SDK package that renames, removes, or changes the
///         signature of a consumed member fails to <em>compile</em> here, at an exact location, before any Client package
///         is published. <c>SdkConsumerContractTests.SdkApiUsageCoversEveryConsumedSdkMember</c> proves that this map covers
///         the committed inventory in <see cref="ConsumedSdkSurface" />.
///     </para>
///     <para>
///         Excluded: <c>CheatEngine.SDK.Lua.CompilerServices.*</c> helpers. Only code that the SDK LuaBindings generator
///         emits calls them, so a change to them is caught by compiling that code against the candidate package; they
///         would remain in the inventory. The Client declares no <c>[LuaGlobal]</c> binding any more, so none is consumed
///         today.
///     </para>
/// </remarks>
internal static class SdkApiUsage
{
	internal static void AddressListSurface(AddressList list, MemoryRecord record, MemoryRecordId id,
		MemoryRecordId otherId)
	{
		_ = list.TryCreateMemoryRecord(out MemoryRecord created);
		_ = list.TryGetCount(out int count);
		_ = list.TryGetLoadedTableVersion(out _);
		_ = list.TryGetMemoryRecord(count, out _);
		_ = list.TryGetMemoryRecordById(id, out _);
		_ = list.TryGetSelectedRecord(out _);
		_ = list.TryReadMemoryRecordById(id, out _);
		_ = list.TrySetSelectedRecord(created);
		_ = AddressListAccess.TryGetCurrent(out _);
		_ = record.TryGetActive(out _);
		_ = record.TryGetAddressExpression(out _);
		_ = record.TryGetAsync(out _);
		_ = record.TryGetAsyncProcessing(out _);
		_ = record.TryGetChild(0, out _);
		_ = record.TryGetChildCount(out _);
		_ = record.TryGetCurrentAddress(out _);
		_ = record.TryGetDescription(out _);
		_ = record.TryGetGroupKind(out _);
		_ = record.TryGetId(out _);
		_ = record.TryGetIndex(out _);
		_ = record.TryGetOffsetCount(out _);
		_ = record.TryGetScript(out _);
		_ = record.TryGetValue(out _);
		_ = record.TryGetVariableType(out _);
		_ = record.TryReadOffset(0, out _);
		_ = record.TryReadDiagnostics(out _);
		_ = record.TryReadScript(128, out _);
		_ = record.TrySetAddressExpression("expression");
		_ = record.TrySetDescription("description");
		_ = record.TrySetValue("value");
		_ = record.TrySetVariableType(VariableType.Dword);
		_ = id == otherId;
		_ = id.Value;
	}

	internal static void AddressListMutationSurface(MemoryRecordId id, MemoryRecordId? parentId)
	{
		MemoryRecordMutationOutcome deleted = AddressListMutations.Delete(id);
		_ = deleted.Effect;
		_ = deleted.IsCompleted;
		_ = deleted.Problem;
		_ = AddressListMutations.SetParent(id, parentId, new MemoryRecordParentTraversalLimit(1));
		MemoryRecordActivationOutcome activation = AddressListMutations.SetActive(id, true);
		_ = activation.Kind;
		_ = activation.Problem;
	}

	internal static void TableFileSurface()
	{
		_ = CheatTableFiles.TryFindAttachment("notes.txt", out _);
		_ = CheatTableFiles.TryLoad("table.ct", false);
		_ = CheatTableFiles.TrySave("table.ct");
	}

	internal static void ObjectSurface(Owned<StringList> owner, StringList list)
	{
		_ = owner.Value;
		TargetReleaseOutcome released = owner.ReleaseWithOutcome();
		_ = released.Status;
		_ = list.TryGetCount(out _);
		_ = list.TryGetItem(0, out _);
	}

	internal static void InspectionSurface(Address address, ModuleName moduleName, SymbolExpression expression,
		AddressResolutionOptions options, ModuleInfo module, MemorySize size, TargetProcessId processId,
		TargetProcessId otherProcessId)
	{
		ModuleInfo[] modules = [];
		_ = EngineInspection.EnumerateMemoryRegions(Array.Empty<MemoryRegionInfo>(), out _);
		_ = EngineInspection.EnumerateModules(processId, modules, out _);
		_ = EngineInspection.EnumerateModules(modules, out _);
		_ = EngineInspection.EnumerateSections(moduleName, Array.Empty<ModuleSectionInfo>(), out _);
		_ = EngineInspection.GetMemoryRegionInfo(address, out _);
		_ = HostDiagnostics.TryGetBreakpoints(Array.Empty<Address>(), out _);
		_ = HostDiagnostics.TryGetDebuggerStarted(out _);
		_ = HostDiagnostics.TryGetDebuggerPaused(out _);
		_ = HostDiagnostics.TryGetSpeed(out _);
		_ = HostDiagnostics.TryGetDbvmInitialized(out _);
		_ = EngineInspection.GetSymbolInfo(expression, out _);
		_ = EngineInspection.ResolveAddress(expression, options, out _);
		_ = new AddressResolutionOptions(true);
		_ = size.Value;
		_ = module.BaseAddress;
		_ = module.ImageSize;
		_ = module.Name;
		_ = moduleName.Value;
		_ = new ModuleName("module");
		_ = new SymbolExpression("symbol");
		_ = expression.Value;
		_ = new TargetProcessId(1);
		_ = processId.Value;
		_ = processId != otherProcessId;
	}

	internal static void InspectionDetailsSurface(Address address)
	{
		_ = InspectionDetails.TryGetDebuggerObservation(out _);
		_ = InspectionDetails.TryGetModuleMembership(address, out _);
		_ = InspectionDetails.TryGetModulePreferences(Span<string>.Empty, out _);
		_ = InspectionDetails.TryGetRegisteredSymbolLists(Span<RegisteredSymbolListInfo>.Empty, out _);
		_ = InspectionDetails.TryGetRegisteredSymbols(Span<RegisteredSymbolInfo>.Empty, out _);
		_ = InspectionDetails.TryGetSymbolsLoaded(out _);
	}

	internal static void StructureInspectionSurface()
	{
		_ = StructureCatalog.TryGetStructures(Span<StructureInfo>.Empty, out _);
		_ = StructureCatalog.TryReadElements(0, 0, Span<StructureElementInfo>.Empty, out StructureInfo header, out _);
		_ = header.ElementCount;
	}

	internal static void DebuggerSurface(LocalDebuggerSession session)
	{
		_ = LocalDebuggerSession.TryStart(session.ProcessId, out _);
		_ = session.TryGetBreakpoints(Span<Address>.Empty, out _);
		_ = session.TryGetState(out _);
		_ = session.TryPause();
		_ = session.TryResume();
		_ = session.TryDetach();
	}

	internal static void SubscriptionSurface(HostSubscription subscription, MemoryRecordId recordId, Action handler)
	{
		_ = HostSubscription.TryRegisterHotkey([1], handler, out _);
		_ = HostSubscription.TryStartTimer(100, handler, out _);
		_ = HostSubscription.TryWatchRecord(recordId, true, handler, out _);
		_ = subscription.IsDisposed;
		_ = subscription.LastCallbackException;
		_ = subscription.LastCleanupException;
		subscription.Dispose();
	}

	internal static void SymbolRegistrySurface(Address address, SymbolRegistrationLease lease)
	{
		SymbolRegistrationAcquireOutcome outcome = SymbolRegistry.TryRegisterOwned(new SymbolName("symbol"), address,
			new SymbolRegistrationOptions(true));
		_ = outcome.Lease;
		_ = outcome.Status;
		_ = lease.Release().Kind;
		_ = SymbolRegistry.TryGetName(address, out _);
	}

	internal static void MemorySurface(Address address)
	{
		Span<byte> bytes = stackalloc byte[1];
		_ = TargetMemory.TryReadBytes(address, bytes, out int _, out MemoryAccessFailure _);
		_ = TargetMemory.TryReadDouble(address, out _, out _);
		_ = TargetMemory.TryReadInt16(address, out _, out _);
		_ = TargetMemory.TryReadInt32(address, out _, out _);
		_ = TargetMemory.TryReadInt64(address, out _, out _);
		_ = TargetMemory.TryReadInt8(address, out _, out _);
		_ = TargetMemory.TryReadPointer(address, PointerSize.Bit64, out _, out _);
		_ = TargetMemory.TryReadSingle(address, out _, out _);
		_ = TargetMemory.TryReadString(address, 1, false, out _, out _);
		_ = TargetMemory.TryReadUInt16(address, out _, out _);
		_ = TargetMemory.TryReadUInt32(address, out _, out _);
		_ = TargetMemory.TryReadUInt64(address, out _, out _);
		_ = TargetMemory.TryReadUInt8(address, out _, out _);
		_ = TargetMemory.TryWriteBytes(address, ReadOnlySpan<byte>.Empty, out _);
		_ = TargetMemory.TryWriteDouble(address, 0d, out _);
		_ = TargetMemory.TryWriteInt16(address, 0, out _);
		_ = TargetMemory.TryWriteInt32(address, 0, out _);
		_ = TargetMemory.TryWriteInt64(address, 0L, out _);
		_ = TargetMemory.TryWriteInt8(address, 0, out _);
		_ = TargetMemory.TryWritePointer(address, address, PointerSize.Bit64, out _);
		_ = TargetMemory.TryWriteSingle(address, 0f, out _);
		_ = TargetMemory.TryWriteString(address, ReadOnlySpan<char>.Empty, false, out _);
		_ = TargetMemory.TryWriteUInt16(address, 0, out _);
		_ = TargetMemory.TryWriteUInt32(address, 0u, out _);
		_ = TargetMemory.TryWriteUInt64(address, 0ul, out _);
		_ = TargetMemory.TryWriteUInt8(address, 0, out _);
	}

	// The consumer contract checks each SDK operator overload in the compiled IL.
	internal static (bool Equal, bool Unequal, bool Older) HostVersionOperators(CheatEngineVersion left,
		CheatEngineVersion right) => (left == right, left != right, left < right);

	internal static void RuntimeSurface(CheatEngineVersion version, PointerSize pointerSize, RuntimeCapabilityId id,
		RuntimeCapabilities capabilities, RuntimeInfo info, CheatEngineHostObservation host,
		TargetArchitectureObservation target)
	{
		_ = version.Major;
		_ = version.Minor;
		_ = CheatEngineVersion.Ce77010621;
		_ = new CheatEngineVersion(7, 7, 0, 0);
		_ = PointerSize.Bit32;
		_ = PointerSize.Bit64;
		_ = PointerSize.Unknown;
		_ = pointerSize.Bytes;
		_ = pointerSize.IsKnown;
		_ = pointerSize != PointerSize.Bit32;
		_ = pointerSize == PointerSize.Bit32;
		_ = pointerSize == PointerSize.Bit64;
		_ = capabilities.TryGet(id, out RuntimeCapabilityAvailability availability);
		_ = availability.State;
		_ = capabilities.GetState(id);
		_ = RuntimeCapabilityId.CurrentProcess;
		_ = RuntimeCapabilityId.TargetArchitecture;
		_ = info.Capabilities;
		_ = info.Host;
		_ = info.Target;
		_ = new CheatEngineHostObservation(version, CheatEngineArchitecture.X64, true,
			CheatEngineOperatingSystem.Windows);
		_ = host.CheatEngineIs64Bit;
		_ = host.FileVersion;
		_ = host.OperatingSystem;
		_ = host.SystemArchitecture;
		_ = new TargetArchitectureObservation(new TargetProcessId(1), TargetBackend.LocalProcess, pointerSize, true,
			false, false, 0, 8);
		_ = target.Abi;
		_ = target.Architecture;
		_ = target.Backend;
		_ = target.Bitness;
		_ = target.ConfiguredPointerSize;
		_ = target.ConfiguredPointerSizeBytes;
		_ = target.ConfiguredPointerSizeDiffersFromBitness;
		_ = target.IsAndroid;
		_ = target.ProcessId;
	}

	internal static void RuntimeObservationSurface(ProcessOperationStatus status, LuaOperationStatus luaStatus,
		CurrentProcessObservation current, TargetProcessId processId, TargetProcessId otherProcessId)
	{
		_ = RuntimeObservations.TryObserveRuntimeInfo(out _);
		_ = RuntimeHostOperations.ObserveHost(out _);
		_ = RuntimeHostOperations.TryGetCheatEngineFileVersion(out _);
		_ = RuntimeHostOperations.TryGetOperatingSystem(out _);
		_ = RuntimeHostOperations.TryGetSystemArchitecture(out _);
		_ = RuntimeHostOperations.TryIsCheatEngine64Bit(out _);
		_ = RuntimeProcessOperations.ObserveCurrent(out _);
		_ = RuntimeProcessOperations.ObserveTargetArchitecture(out _);
		_ = RuntimeProcessOperations.TryGetConfiguredPointerSize(out _, out _);
		_ = RuntimeProcessOperations.SelectAndObserve(processId, out _);
		_ = ProcessOperationStatus.GlobalUnavailable;
		_ = ProcessOperationStatus.Success;
		_ = ProcessOperationStatus.TargetChanged;
		_ = ProcessOperationStatus.TargetNotAttached;
		_ = status.IsSuccess;
		_ = status.Kind;
		_ = luaStatus.IsSuccess;
		_ = luaStatus.Kind;
		_ = current.Id;
		_ = current.PointerSize;
		_ = processId == otherProcessId;
	}

	internal static void TargetSelectionSurface(TargetProcessIncarnation incarnation, TargetProcessIncarnation other)
	{
		TargetSelectionObservation observation = TargetSelection.ObserveCurrent();
		TargetIdentityCheck check = TargetSelection.ValidateCurrent(incarnation);
		_ = check.Kind;
		_ = check.Observed;
		_ = observation.Backend;
		_ = observation.Incarnation;
		_ = observation.SelectedProcessId;
		_ = observation.Status;
		_ = incarnation.ProcessId;
		_ = incarnation.StartedAtUtcTicks;
		_ = incarnation != other;
		_ = incarnation == other;
	}

	internal static void ScanningAndValueSurface(AobScanOptions options, Address address, Address other,
		ModuleInfo module)
	{
		_ = new AobScanOptions("+X-C-W", FastScanMethod.Aligned, "4");
		AobScanOutcome outcome = AobScanner.TryScanOutcome("90", options, out _, out AobScanTargetContext context);
		_ = outcome.Kind;
		_ = outcome.LuaStatus;
		_ = outcome.ResultCount;
		_ = context.Before;
		_ = context.After;
		_ = new Address(0x1000UL);
		_ = AobScanBounds.TryFromModule(in module, out _);
		_ = AobScanBounds.TryCreate(address, other, out AobScanBounds bounds);
		_ = bounds.Start;
		_ = bounds.Stop;
		AobBoundedScanResult bounded =
			AobScanner.TryScanWithinBounds("90", bounds, options, new Address[2], CancellationToken.None);
		_ = bounded.Kind;
		_ = bounded.Creation.Status;
		_ = bounded.LuaStatus;
		_ = bounded.HostResultCount;
		_ = bounded.Written;
		_ = bounded.RowsRead;
		_ = bounded.UnreadHostRows;
		_ = bounded.BelowStartSkipped;
		_ = bounded.AtOrAfterStopSkipped;
		_ = bounded.IsMaterializationLimitReached;
		_ = bounded.HostErrorText;
		_ = bounded.IsHostErrorTextTruncated;
		_ = bounded.IsHostErrorTextUnreadable;
		_ = bounded.HostScanElapsed;
		_ = bounded.CopyElapsed;
		MemoryScanReleaseOutcome release = bounded.Release;
		_ = release.FoundList;
		_ = release.MemScan;
		_ = release.Termination;
		_ = Address.FromUInt64(0);
		_ = Address.TryParse("400000", out _);
		_ = address.Value;
		_ = Address.Zero;
		_ = address + 1L;
		_ = address != other;
		_ = address < other;
		_ = address <= other;
		_ = address >= other;
	}

	internal static void HostingSurface(PluginContext context)
	{
		_ = context.Epoch;
		_ = context.IsCurrent;
		_ = context.IsMainThread;
		_ = context.ShutdownToken;
		_ = MainThread.Invoke(static (int state) => state, 1);
		_ = MainThread.IsMainThread;
		_ = new CompileOnlyPlugin();
		_ = HostLog.IsEnabled(HostLogLevel.Trace);
		HostLog.Write(HostLogLevel.Error, string.Empty, null);
	}

	internal static void AutoAssemblerSurface(AutoAssemblerApplyOutcome applied, AutoAssemblerCheckOutcome checkedScript,
		AutoAssemblerPatch patch, TargetReleaseOutcome release)
	{
		AutoAssemblerOptions options = new()
		{
			CaptureHostText = true,
			MaxHostTextBytes = 1,
			MaxDisableInfoEntries = 1,
			MaxDisableInfoNameBytes = 1
		};
		_ = AutoAssemblerPatcher.TryApplyWithOutcome("[ENABLE]", options, out _);
		_ = AutoAssemblerPatcher.TryCheck("[ENABLE]", true, options);
		_ = applied.Compensation;
		_ = applied.Effect;
		_ = applied.HostText;
		_ = applied.HostTextTruncated;
		_ = applied.HostWarnings;
		_ = applied.HostWarningsTruncated;
		_ = applied.Kind;
		_ = applied.LuaStatus;
		_ = checkedScript.HostText;
		_ = checkedScript.HostTextTruncated;
		_ = checkedScript.Kind;
		_ = checkedScript.LuaStatus;
		_ = patch.IsDisposed;
		_ = patch.IsEnabled;
		_ = patch.LastReleaseOutcome;
		_ = patch.RequiresManualRecovery;
		_ = patch.TargetIncarnation;
		_ = patch.ReleaseWithTargetOutcome();
		_ = release.Status;
	}

	internal static void InstructionSurface(InstructionTargetProfile target, InstructionAssembly assembly,
		InstructionDisassembly disassembly)
	{
		_ = InstructionProfiles.TryObserveCurrent(out _);
		_ = target.Target;
		_ = target.Profile.Architecture;
		_ = target.Profile.AddressWidth;
		_ = InstructionAssembler.TryAssemble(target, "nop", Address.Zero, AssemblePreference.None, false,
			Span<byte>.Empty, out _);
		_ = assembly.Written;
		_ = assembly.RequiredLength;
		_ = InstructionDisassembler.TryDisassemble(target, Address.Zero, 1, out _, out _);
		_ = InstructionDetails.TryDecodeInstruction(target, Address.Zero, 128, out DecodedInstruction decoded);
		_ = decoded.Address;
		_ = decoded.Bytes;
		_ = InstructionDetails.TryDisassembleBytes([0x90], null, 128, out _);
		_ = InstructionDetails.TryEstimateFunctionRange(target, Address.Zero, out _);
		_ = InstructionDetails.TryGetHeader(target, Address.Zero, 128, out _);
		_ = InstructionComments.TryGet(target, Address.Zero, 128, out _, out _);
		_ = InstructionComments.TrySet(target, Address.Zero, "note", out _);
		_ = InstructionComments.TryClear(target, Address.Zero, out _);
		_ = disassembly.AddressText;
		_ = disassembly.Opcode;
		_ = disassembly.Extra;
		_ = InstructionNavigator.TryGetLength(target, Address.Zero, out _);
		_ = InstructionNavigator.TryGetPrevious(target, Address.Zero, out _);
	}

	internal static void LuaSurface(LuaState state, LuaStatus status)
	{
		LuaError error = LuaError.FromStack(state, status);
		_ = error.Message;
		_ = status.IsOk;
		_ = LuaRuntime.TryAcquireOperationWithOutcome(out LuaRuntimeOperation operation);
		_ = LuaRuntime.ExternalStateResetDetected;
		_ = operation.State;
		operation.Dispose();
		using LuaFrame frame = new(state);
		_ = state.TryExecute(ReadOnlySpan<byte>.Empty, 0, ReadOnlySpan<byte>.Empty);
		_ = new EngineMarshallingException("operation", EngineMarshallingDirection.Result, "expected", "actual");
	}

	internal static void FailureSurface(EngineException engineFailure, MemoryScanException scanFailure)
	{
		_ = engineFailure.Kind;
		_ = scanFailure.FailureKind;
	}

	internal static void ValueScanSurface(MemoryScanSession session, MemoryScanCreationOutcome creation,
		MemoryScanReleaseOutcome release, MemoryScanResult result, TargetReleaseOutcome target, Address address,
		Address other)
	{
		FirstScanRequest first = new(ScanOption.ExactValue, VariableType.Dword, RoundingType.Rounded, "1",
			string.Empty, new Address(0UL), address, string.Empty, FastScanMethod.NotAligned, string.Empty, false,
			false, false, false);
		NextScanRequest next = new(ScanOption.Changed, RoundingType.Rounded, string.Empty, string.Empty, false, false,
			false, false, false, null);
		Span<MemoryScanResult> page = new MemoryScanResult[1];
		_ = MemoryScanSessions.TryCreateWithOutcome(out _);
		_ = creation.Status;
		_ = creation.TargetObservation;
		session.StartFirstScanCancellable(in first, CancellationToken.None);
		session.StartNextScanCancellable(in next, CancellationToken.None);
		session.WaitForCompletionCancellable(CancellationToken.None);
		session.ResetCancellable(CancellationToken.None);
		_ = session.TryCopyResultsPageCancellable(0, page, out _, out _, CancellationToken.None);
		_ = session.TryGetHostErrorText(out _, out _);
		_ = session.ResultCount;
		_ = session.State;
		_ = session.InvalidationReason;
		_ = session.LastCancellationMilestone;
		_ = session.ReleaseWithOutcome();
		_ = release.FoundList;
		_ = release.MemScan;
		_ = release.Termination;
		_ = target.Status;
		_ = result.Address;
		_ = result.Value;
		_ = address > other;
	}

	internal static void ValueScanDetailsSurface(MemoryScanSession session)
	{
		MemoryScanProgress progress = session.GetProgress();
		_ = progress.CurrentlyScanned;
		_ = progress.ResultsFound;
		_ = progress.TotalAddressesToScan;
		MemoryScanSummary summary = session.GetSummary();
		_ = summary.FoundCount;
		_ = summary.LastScanType;
		_ = summary.LastScanValue;
		_ = summary.LastScanWasRegionScan;
		_ = summary.ValueTruncated;
		_ = MemoryScanSession.IsValidResultName("baseline");
		_ = session.TrySaveResults("baseline", CancellationToken.None);
		_ = session.GetSavedResults();
	}

	internal static void AllocationSurface(TargetAllocationAcquireOutcome outcome, AllocatedRegion region,
		Address address)
	{
		TargetAllocationRequest request = new(new TargetAllocationSize(16), address, MemoryProtection.ReadWrite);
		_ = new TargetMemoryAllocator().TryAllocate(request, out _);
		_ = outcome.Allocation.Operation.Kind;
		_ = outcome.Allocation.Address;
		_ = outcome.Effect;
		_ = outcome.Compensation;
		_ = outcome.HasOwner;
		_ = region.ReleaseWithTargetOutcome();
		_ = region.IsDisposed;
		_ = region.LastReleaseOutcome;
		_ = region.TargetIncarnation;
		_ = address.IsZero;
	}

	private sealed class CompileOnlyPlugin : CheatEnginePlugin
	{
		internal static void RollBackFailedEnable()
		{
			BeginFailedEnableRollback();
		}

		protected override void OnEnable(PluginContext context)
		{
		}

		protected override void OnDisable(PluginContext context)
		{
		}
	}
}
