# CheatEngine.Client.SourceGenerators.Lua.Tests

**[Current Client documentation](https://cheatenginenet.github.io/docs/client/)**

This project runs `CheatEngineLuaGenerator` directly through `CSharpGeneratorDriver`, without an attached Cheat Engine
process. It validates the Client-owned source boundary: generated code keeps raw Lua values inside its implementation and
emits the contracts that Core reserves before mutation.

| Folder | What it proves |
|---|---|
| `EndToEnd/` | C1 execution of the generated module and registrar around the CheatEngine.SDK registration leases (Q16): the test compilation replaces only the generated SDK adapter, whose members are one SDK call each, with one that forwards each call to `FakeLuaGlobals`, a managed double of the SDK admission and registration set, and calls the module's public `Register`/`Unregister`; every decision is the real registrar's. `GeneratedRegistrarMappingTests` proves that the registrar maps every SDK admission status, registration result and release kind, and fails closed. The double compares values by object identity, not by Lua type semantics. A function kept after disable (CRIT-07) runs inside the SDK registration set that the double replaces, so it has no C1 evidence here: `Composition/` and the Q16 host scenario cover it. |
| `Composition/` | CRIT-07: the real CheatEngine.SDK LuaBindings generator built from the pinned submodule (or the reviewed package during production release validation), loaded from the folder the test project passes as assembly metadata, runs next to the Client generator; both outputs must compile together, the module must publish through `LuaRegistrationSet`, and integer results must use the refusing SDK marshallers. |
| `Architecture/` | C0 ratchet of the SDK-imposed registration API: the exact list of CheatEngine.SDK members the generated adapter uses, read from the emitted image, and the proof that only the adapter calls CheatEngine.SDK. |
| `Diagnostics/` | CECLUA1201-1204 shape diagnostics and the catalog check against `AnalyzerReleases.Unshipped.md` and the generator README (linked into the output). |
| `Validation/` | Incremental models (cached on unrelated edits, no Roslyn objects), identifier stability, and the descriptor contract, public projection, registration-call and no-runtime checks kept separate from the golden snapshot. |
| `Snapshots/` | The golden text of one generated module, and the constant text of the registrar and adapter. A formatting-only change updates it (and at most the literal-text checks of `ModuleContractTests`). |
| root | Operation adapters, mapper boundary diagnostics, and dependency-injection composition of generated modules. |

The SDK owns the live Lua 5.3 lifecycle and closure tests. No Lua runtime exists in this repository, so nothing here is a
C2 fixture result, and nothing is host-qualified. Tests that evidence Q16 carry `[Trait("Qualification", "Q16")]`:

```powershell
dotnet test --project tests/CheatEngine.Client.SourceGenerators.Lua.Tests/CheatEngine.Client.SourceGenerators.Lua.Tests.csproj --filter-trait "Qualification=Q16"
```
