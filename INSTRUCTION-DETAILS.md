# Preview bytes and read instruction metadata

Resolve `IInstructionDetailsClient` from the plugin's services. Existing users of `IAssemblyClient` and `IAssemblyCommentClient` can keep their existing calls.

## Preview a supplied buffer

```csharp
using CheatEngine.Client.Assembly;
using CheatEngine.SDK.Engine.Assembly;
using CheatEngine.SDK.Engine.Values;
using Microsoft.Extensions.DependencyInjection;

var reader = services.GetRequiredService<IInstructionDetailsClient>();
string preview = reader.DisassembleBytes([0x90], origin: new Address(0x1000));
```

This example supplies a single x86 NOP. The preview uses CE's current decoder mode. The origin defaults to zero and affects relative operands. The call does not attach to a process or read bytes from the target. The SDK checks that the bytes CE decoded match the start of your buffer. If CE substitutes bytes or omits the byte list, the preview fails. Supply a complete first instruction.

The input limit is the smaller of 65,536 bytes and the configured maximum read size. Empty input and oversized buffers throw before dispatch. Copied text is bounded by the configured maximum string size and the SDK limit of 1 MiB of UTF-8. Oversized results produce `ResultLimitExceeded`.

## Inspect one instruction

With a selected process and a known instruction address, use these three calls independently.

```csharp
static void Inspect(IInstructionDetailsClient reader, Address address)
{
    if (!reader.TryDecodeInstruction(address, out var item, out var failure))
    {
        Console.WriteLine(failure.Kind);
        return;
    }

    Console.WriteLine($"{item.Prefix} {item.Opcode} {item.Parameters}");
    Console.WriteLine(Convert.ToHexString(item.Bytes.AsSpan()));

    string header = reader.GetHeader(address);
    if (header.Length > 0)
    {
        Console.WriteLine(header);
    }

    if (reader.EstimateFunctionRange(address) is { } estimate)
    {
        Console.WriteLine($"Estimated boundaries {estimate.Start} to {estimate.End}");
    }
}
```

The snapshot contains the address, prefix, opcode, parameters, description and instruction bytes. Check `item.Prefix` for `null` when the host omits the field. An empty string means CE explicitly reported no prefix. The SDK creates a dedicated decoder for the call and attempts to destroy it even on failure. Cleanup failure prevents publication of a result. The SDK checks the selected process identifier before and after each successful address-based operation. This cannot detect process identifier reuse or guarantee the same target across several calls.

Headers and line comments are separate annotations. `GetHeader` returns an empty string when CE reports no header. Header editing is unavailable because the installed reference leaves the setter's text argument unspecified. The function range can be absent, and a reported endpoint is an estimate. Avoid assuming that the end is inclusive.

## Direct SDK use

On an enabled plugin thread with a Lua state, call `InstructionDetails.TryDisassembleBytes(bytes, origin, maximumUtf8Bytes, out text)`. For address-based operations obtain a profile first.

```csharp
if (InstructionProfiles.TryObserveCurrent(out var profile) == InstructionOperationStatus.Success &&
    InstructionDetails.TryDecodeInstruction(profile, address, 4096, out var item) ==
        InstructionOperationStatus.Success)
{
    Console.WriteLine(item.Opcode);
}
```

The other SDK methods are `TryGetHeader` and `TryEstimateFunctionRange`. Every Client call has a corresponding `Try` method. Read outputs only on success.

Native Lua fixtures exercise malformed data, cleanup errors, target switches and UTF-8 bounds. The Client tests cover pre-dispatch validation, copy limits and failure mapping. The live `instruction_details` scenario reads an isolated target's scratch allocation and checks a caller-supplied preview without changing bytes or annotations.
