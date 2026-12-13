using CheatEngine.Client.Assembly;
using CheatEngine.Client.Results;
using CheatEngine.SDK.Engine.Assembly;
using CheatEngine.SDK.Engine.Values;

namespace LivePlugin.Qualification;

internal static partial class QualificationScenarios
{
	/// <summary>Reads the authorized scratch slot. The scenario does not edit target bytes or annotations.</summary>
	internal static string InstructionDetails(string symbolName)
	{
		return RunMutating("instruction_details", (observation, active, processId) =>
		{
			if (!TryResolveDeclaredScratch(observation, active, symbolName, processId, out Address scratch))
			{
				return observation.Complete();
			}

			if (active.Services.GetService(typeof(IInstructionDetailsClient)) is not IInstructionDetailsClient details)
			{
				return observation.Boolean("ok", false).String("refusal", "NoInstructionDetailsService").Complete();
			}

			bool buffer = details.TryDisassembleBytes([0x90], scratch, out string preview, out CheatEngineFailure bufferFailure) &&
				preview.Contains("nop", StringComparison.OrdinalIgnoreCase);
			bool header = details.TryGetHeader(scratch, out _, out CheatEngineFailure headerFailure);
			bool range = details.TryEstimateFunctionRange(scratch, out EstimatedFunctionRange? estimate,
				out CheatEngineFailure rangeFailure) && (!estimate.HasValue || estimate.Value.Start.Value <= estimate.Value.End.Value);
			bool decoded = details.TryDecodeInstruction(scratch, out DecodedInstruction result,
				out CheatEngineFailure decodeFailure) && result.Address == scratch && result.Opcode.Length > 0 &&
				!result.Bytes.IsDefaultOrEmpty;
			observation.Boolean("ok", buffer && header && range && decoded).Boolean("buffer", buffer)
				.Boolean("header", header).Boolean("range", range).Boolean("decoded", decoded);
			WriteInspectionFailure(observation, "bufferFailure", bufferFailure);
			WriteInspectionFailure(observation, "headerFailure", headerFailure);
			WriteInspectionFailure(observation, "rangeFailure", rangeFailure);
			WriteInspectionFailure(observation, "decodeFailure", decodeFailure);
			return observation.Complete();
		});
	}
}
