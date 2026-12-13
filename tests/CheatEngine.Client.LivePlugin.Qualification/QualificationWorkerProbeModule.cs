using CheatEngine.Client.Lua;
using CheatEngine.SDK.Annotations.Lua;

namespace LivePlugin.Qualification;

/// <summary>
///     The Q19 probe module. It is never added to the activation: <c>worker_admission("start")</c> calls its generated
///     <see cref="ILuaModule.Register" /> directly from a worker thread, where CheatEngine.SDK must refuse the Lua
///     admission, so its global must never exist in a qualification run.
/// </summary>
[CheatEngineLuaModule(typeof(QualificationWorkerProbeFunctions), "client_qualification_worker_probe")]
internal sealed partial class QualificationWorkerProbeModule : ILuaModule;
