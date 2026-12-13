using System.Runtime.Versioning;

namespace CheatEngine.Client.Tests.LiveQualification;

/// <summary>CE 7.7 Settings actions for the disabled rows staged by the private user-state scope.</summary>
[SupportedOSPlatform("windows")]
internal static class PluginChecklist
{
	internal static string FileName(SessionBundle bundle)
	{
		return bundle switch
		{
			SessionBundle.Harness => PluginBundleBuilder.HarnessAssemblyName + ".dll",
			SessionBundle.PluginA or SessionBundle.PluginB => PluginBundleBuilder.CoexistenceAssemblyName(bundle) + ".dll",
			_ => throw new ArgumentOutOfRangeException(nameof(bundle))
		};
	}

	internal static LuaDriverStep Enable(string step, SessionBundle bundle, string global)
	{
		return Change(step, bundle, global, "enable");
	}

	internal static LuaDriverStep Disable(string step, SessionBundle bundle, string global)
	{
		return Change(step, bundle, global, "disable");
	}

	internal static LuaDriverStep FailEnable(string step, string path, string global)
	{
		// In S2 the only staged DLL is the disabled harness. CE retries its enable in-place.
		// loadPlugin returns nil on failure without a modal dialog. Q06 also requires the
		// next activation to report the Configure fault, ruling out an unrelated loader error.
		return LuaDriverSteps.Lua(step, $$"""
			local exported = {{LuaLiteral.String(global)}}
			assert(_G[exported] == nil, "fixture was not disabled")
			local id = loadPlugin({{LuaLiteral.String(path)}})
			assert(id == nil and _G[exported] == nil, "expected enable failure was not observed")
			return "enable-failed"
			""");
	}

	private static LuaDriverStep Change(string step, SessionBundle bundle, string global, string action)
	{
		return LuaDriverSteps.Lua(step,
			$"return changeFixture({LuaLiteral.String(FileName(bundle))}, {LuaLiteral.String(global)}, {LuaLiteral.String(action)})");
	}

	internal const string Driver = """
		local function changeFixture(dll, exported, action)
		  local form = assert(getSettingsForm())
		  form.findComponentByName("pcSetting").ActivePage = assert(form.findComponentByName("Plugins"))
		  local list = assert(form.findComponentByName("clbPlugins"))
		  local index, prefix = nil, dll .. ":"
		  for i = 0, list.Items.Count - 1 do
		    if tostring(list.Items[i]):sub(1, #prefix) == prefix then
		      assert(index == nil, "duplicate fixture row")
		      index = i
		    end
		  end
		  assert(index ~= nil and list.Handle and list.Handle ~= 0, "missing fixture row")
		  local enable = action ~= "disable"
		  assert(list.Checked[index] ~= enable, "unexpected initial checkbox state")
		  assert((type(_G[exported]) == "function") ~= enable, "unexpected initial export state")
		  list.ItemIndex = index
		  list.Checked[index] = enable
		  assert(list.Checked[index] == enable, "fixture checkbox did not change")
		  form.findComponentByName("btnOK").doClick()
		  assert(list.Checked[index] == enable, "fixture checkbox was rolled back")
		  if enable then
		    assert(type(_G[exported]) == "function", "fixture export did not appear")
		    return "enabled"
		  end
		  assert(_G[exported] == nil, "fixture export survived disable")
		  return "disabled"
		end

		""";
}
