using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Runtime.InteropServices;

using CheatEngine.Client.Tables;

using ReflectionAssembly = System.Reflection.Assembly;

namespace CheatEngine.Client.Tests.Architecture;

/// <summary>
///     C0 architecture ratchet for ADR-01 ("the SDK is the only native authority") and ADR-06 ("ownership is explicit"):
///     the Client never declares native imports, never references the SDK ABI or Lua interop assemblies, reaches the SDK
///     Lua runtime only through reviewed typed SDK members, and keeps protected script calls in the opt-in client.
/// </summary>
/// <remarks>
///     Scans compiled Client assemblies using System.Reflection.Metadata without running Client code. The exact
///     inventory rejects new uses, unused entries and calls made outside the specified owner.
/// </remarks>
public sealed class ArchitectureRatchetTests
{
	private const string Adr01Guidance =
		"Route native operations through a typed SDK member. Review and document any additions to the inventory.";

	private const string UnsafeLuaClientType = "CheatEngine.Client.Core.Domains.UnsafeLuaClient";

	/// <summary>
	///     The Lua globals the Client may bind itself with <c>[LuaGlobal]</c>. Empty since the table files moved to
	///     CheatEngine.SDK's <c>CheatTableFiles</c>: every Cheat Engine global the Client calls goes through a typed SDK
	///     service. <see cref="FrozenLuaGlobalsStaysEmpty" /> keeps it empty; a new binding is not a registrable exception.
	/// </summary>
	private static readonly string[] FrozenLuaGlobals = [];

	/// <summary>Each permitted typed SDK member, its purpose and any single-owner restriction.</summary>
	private static readonly SanctionedSdkLuaMember[] SanctionedSdkLuaSurface =
	[
		new("CheatEngine.SDK.Engine.Objects.Owned`1::ReleaseWithOutcome()->CheatEngine.SDK.Engine.Targets.TargetReleaseOutcome",
			"Releases the AOB result-list owner that AobScanner.TryScanOutcome hands out, once and without throwing, " +
			"and reports the outcome; OwnershipHandoff and then the match list are the only release authority (F13). " +
			"The 1:1 replacement of Owned`1::Dispose (L11)"),
		new("CheatEngine.SDK.Engine.Objects.Owned`1::get_Value()->!0",
			"Reads the StringList of the AOB result-list owner, the only result shape AobScanner.TryScanOutcome returns"),
		new("CheatEngine.SDK.Engine.Objects.StringList::TryGetCount(int32&)->boolean",
			"Counts the AOB result rows through the SDK's typed StringList"),
		new("CheatEngine.SDK.Engine.Objects.StringList::TryGetItem(int32,string&)->boolean",
			"Reads one AOB result row through the SDK's typed StringList"),
		new("CheatEngine.SDK.Lua.Runtime.LuaRuntime::TryAcquireOperationWithOutcome(CheatEngine.SDK.Lua.Runtime.LuaRuntimeOperation&)->CheatEngine.SDK.Lua.Runtime.LuaAdmissionStatus",
			"The SDK's non-throwing Lua admission with its factual LuaAdmissionStatus; LuaAdmission is its only caller " +
			"and classifies every refusal", "CheatEngine.Client.Core.Infrastructure.LuaAdmission"),
		new("CheatEngine.SDK.Lua.Runtime.LuaRuntime::get_ExternalStateResetDetected()->boolean",
			"The SDK's sticky external Lua state reset fact; SdkBoundary reads it to report a plain " +
			"InvalidOperationException as RuntimeChanged", "CheatEngine.Client.Core.Infrastructure.SdkBoundary"),
		new("CheatEngine.SDK.Lua.Runtime.LuaRuntimeOperation::Dispose()->void",
			"Ends an admission the SDK granted, on the acquiring thread, before control returns to Cheat Engine"),
		new("CheatEngine.SDK.Lua.Runtime.LuaRuntimeOperation::TryExecuteChunk(System.ReadOnlySpan`1<byte>,System.ReadOnlySpan`1<byte>,string&)->CheatEngine.SDK.Lua.Calls.LuaStatus",
			"Only caller-supplied scripts behind EnableUnsafeLuaExecution may enter the protected chunk API",
			UnsafeLuaClientType)
	];

	private static readonly Dictionary<string, string[]> AllowedSdkAssemblyReferences = new(StringComparer.Ordinal)
	{
		["CheatEngine.Client.Abstractions"] = ["CheatEngine.SDK.Engine"],
		["CheatEngine.Client.Fluent"] = ["CheatEngine.SDK.Engine"],
		["CheatEngine.Client.Extensions.DependencyInjection"] = ["CheatEngine.SDK.Engine"],
		["CheatEngine.Client.Core"] =
			["CheatEngine.SDK.Engine", "CheatEngine.SDK.Lua", "CheatEngine.SDK.Annotations", "CheatEngine.SDK.Hosting"],
		["CheatEngine.Client.Hosting"] = ["CheatEngine.SDK.Hosting"],
		["CheatEngine.Client"] = []
	};

	private static readonly string[] ForbiddenRuntimeReferences =
	[
		"CheatEngine.SDK.Abi",
		"CheatEngine.SDK.Lua.Interop",
		"CheatEngine.Client.SourceGenerators.Lua"
	];

	private static readonly string[] ForbiddenInteropAttributes =
	[
		"System.Runtime.InteropServices.DllImportAttribute",
		"System.Runtime.InteropServices.LibraryImportAttribute",
		"System.Runtime.InteropServices.UnmanagedCallersOnlyAttribute"
	];

	[Fact]
	public void ClientAssembliesDeclareNoNativeImports()
	{
		List<string> violations = [];
		foreach (string assembly in ClientAssemblyCatalog.Names)
		{
			violations.AddRange(FindNativeImports(ClientAssemblyCatalog.Load(assembly).Location));
		}

		Assert.True(violations.Count == 0,
			string.Join(Environment.NewLine, violations.Select(static violation => $"{violation} {Adr01Guidance}")));
	}

	[Fact]
	public void NativeImportScanDetectsEveryForbiddenForm()
	{
		string[] violations = FindNativeImports(typeof(NativeImportFixture).Assembly.Location)
			.Where(static violation => violation.Contains(nameof(NativeImportFixture), StringComparison.Ordinal) ||
									   violation.Contains("NativeLibrary", StringComparison.Ordinal))
			.ToArray();

		Assert.Contains(violations, static violation => violation.Contains("P/Invoke", StringComparison.Ordinal));
		Assert.Contains(violations, static violation => violation.Contains("UnmanagedCallersOnly", StringComparison.Ordinal));
		Assert.Contains(violations, static violation => violation.Contains("function pointer", StringComparison.Ordinal));
		Assert.Contains(violations, static violation => violation.Contains("NativeLibrary", StringComparison.Ordinal));
	}

	[Fact]
	public void OnlyCoreAndHostingReferenceSdkRuntimeAssemblies()
	{
		List<string> violations = [];
		foreach (string assembly in ClientAssemblyCatalog.Names)
		{
			HashSet<string> allowed = new(AllowedSdkAssemblyReferences[assembly], StringComparer.Ordinal);
			ClientAssemblyCatalog.ReadMetadata(assembly, (reader, _) =>
			{
				foreach (AssemblyReferenceHandle handle in reader.AssemblyReferences)
				{
					string name = reader.GetString(reader.GetAssemblyReference(handle).Name);
					if (ForbiddenRuntimeReferences.Contains(name, StringComparer.Ordinal))
					{
						violations.Add($"{assembly} references {name} at runtime. {Adr01Guidance}");
					}
					else if (MetadataSurface.IsSdkAssembly(name) && !allowed.Contains(name))
					{
						violations.Add($"{assembly} references {name}; only Core (and Hosting for the plugin base) may " +
									   $"reference SDK runtime assemblies beyond descriptive Engine values. {Adr01Guidance}");
					}
				}
			});
		}

		Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
	}

	/// <summary>
	///     Core stays logger-free (audit ch.24, open issue O3): its diagnostic events go through an internal sink that the
	///     dependency-injection package implements, so Core never references a logging assembly or package.
	/// </summary>
	[Fact]
	public void CoreReferencesNoLoggingAssembly()
	{
		List<string> references = [];
		ClientAssemblyCatalog.ReadMetadata("CheatEngine.Client.Core", (reader, _) =>
		{
			foreach (AssemblyReferenceHandle handle in reader.AssemblyReferences)
			{
				references.Add(reader.GetString(reader.GetAssemblyReference(handle).Name));
			}
		});

		Assert.NotEmpty(references);
		Assert.DoesNotContain(references, static name =>
			name.StartsWith("Microsoft.Extensions.Logging", StringComparison.Ordinal) ||
			name.StartsWith("Microsoft.Extensions.DependencyInjection", StringComparison.Ordinal) ||
			name.Equals("Serilog", StringComparison.Ordinal) || name.StartsWith("NLog", StringComparison.Ordinal));
	}

	[Fact]
	public void LuaGlobalBindingsAreFrozenToTheRegisteredAdr01Exceptions()
	{
		List<string> violations = [];
		foreach (ReflectionAssembly assembly in ClientAssemblyCatalog.LoadAll())
		{
			foreach (Type type in assembly.GetTypes())
			{
				foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
															   BindingFlags.Static | BindingFlags.Instance |
															   BindingFlags.DeclaredOnly))
				{
					foreach (CustomAttributeData attribute in method.GetCustomAttributesData())
					{
						if (attribute.AttributeType.FullName == "CheatEngine.SDK.Annotations.Lua.LuaGlobalAttribute" &&
							attribute.ConstructorArguments[0].Value is string name &&
							!FrozenLuaGlobals.Contains(name, StringComparer.Ordinal))
						{
							violations.Add($"{type.FullName}.{method.Name} declares [LuaGlobal(\"{name}\")]; the Client " +
										   "binds no Cheat Engine global itself. Call the typed CheatEngine.SDK service.");
						}
					}
				}
			}
		}

		Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
	}

	[Fact]
	public void FrozenLuaGlobalsStaysEmpty()
	{
		// The ratchet only shrinks, and it reached zero: a Cheat Engine global that CheatEngine.SDK does not wrap is an
		// SDK issue, never a Client binding.
		Assert.Empty(FrozenLuaGlobals);
	}

	[Fact]
	public void SdkLuaSurfaceUsesOnlyReviewedMembersAndOwners()
	{
		List<LuaSurfaceUse> uses = [.. ClientAssemblyCatalog.Names.SelectMany(LuaUsageScanner.Scan)];
		Dictionary<string, SanctionedSdkLuaMember> sanctioned =
			SanctionedSdkLuaSurface.ToDictionary(static member => member.Member, StringComparer.Ordinal);

		string[] added = [.. uses.Where(use => !sanctioned.ContainsKey(use.Symbol)).Select(static use => use.ToString())];
		string[] unusedSanctioned =
			[.. sanctioned.Keys.Where(member => !uses.Exists(use => use.Symbol == member)).Order(StringComparer.Ordinal)];
		string[] misplaced =
		[
			.. uses.Where(use => sanctioned.TryGetValue(use.Symbol, out SanctionedSdkLuaMember? member) &&
								 member.OnlyIn is { } owner && owner != use.OuterType)
				.Select(static use => use.ToString())
		];

		Assert.True(added.Length == 0,
			"New direct Lua-stack or SDK-owner usage in Client code:" + Environment.NewLine +
			string.Join(Environment.NewLine, added) + Environment.NewLine + Adr01Guidance);
		Assert.True(unusedSanctioned.Length == 0,
			"These sanctioned SDK Lua members are no longer used; shrink SanctionedSdkLuaSurface:" + Environment.NewLine +
			string.Join(Environment.NewLine, unusedSanctioned));
		Assert.True(misplaced.Length == 0,
			"These sanctioned SDK Lua members are used outside their single owner:" + Environment.NewLine +
			string.Join(Environment.NewLine, misplaced));
	}

	[Fact]
	public void LuaInventoryIsOrderedAndEveryMemberHasAReason()
	{
		string[] members = [.. SanctionedSdkLuaSurface.Select(static entry => entry.Member)];
		Assert.All(SanctionedSdkLuaSurface, static entry => Assert.False(string.IsNullOrWhiteSpace(entry.Reason)));
		Assert.Equal(members.Order(StringComparer.Ordinal), members);
		Assert.Equal(members.Length, members.Distinct(StringComparer.Ordinal).Count());
		Assert.Equal(UnsafeLuaClientType,
			Assert.Single(SanctionedSdkLuaSurface, static entry =>
				entry.Member.Contains("::TryExecuteChunk(", StringComparison.Ordinal)).OnlyIn);
	}

	[Fact]
	public void ClientCodeNeverConstructsSdkOwnersOrAdoptsHandles()
	{
		List<string> violations = [];
		foreach (string assembly in ClientAssemblyCatalog.Names)
		{
			ClientAssemblyCatalog.ReadMetadata(assembly, (reader, _) =>
			{
				foreach (MemberReferenceHandle handle in reader.MemberReferences)
				{
					string member = MetadataSurface.DescribeMember(reader, handle,
						out MetadataSurface.TypeIdentity declaringType);
					if (declaringType.IsSdk && IsOwnershipAdoption(member, declaringType.FullName))
					{
						violations.Add($"{assembly} references {member}: only qualified SDK factories may create " +
									   $"owners or adopt handles (ADR-06). {Adr01Guidance}");
					}
				}
			});
		}

		Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
	}

	[Fact]
	public void EveryPublicSdkAbandonMemberIsAForbiddenOwnershipBypass()
	{
		string[] abandonMembers =
		[
			.. ConsumedSdkAssemblies.All.SelectMany(static assembly => assembly.GetExportedTypes())
				.SelectMany(static type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance |
														   BindingFlags.Static | BindingFlags.DeclaredOnly)
					.Where(static method => method.Name.StartsWith("Abandon", StringComparison.Ordinal))
					.Select(method => $"{type.FullName}::{method.Name}()"))
				.Distinct(StringComparer.Ordinal)
				.Order(StringComparer.Ordinal)
		];

		// ADR-06: abandoning an owner leaks its Cheat Engine object on purpose. The Client never does it, including the
		// session-level MemoryScanSession.Abandon of CheatEngine.SDK 2.0.0.
		Assert.Contains("CheatEngine.SDK.Engine.Scanning.Values.MemoryScanSession::Abandon()", abandonMembers);
		Assert.Contains("CheatEngine.SDK.Engine.Objects.Owned`1::Abandon()", abandonMembers);
		Assert.All(abandonMembers, static member =>
			Assert.True(IsOwnershipAdoption(member, member.Split("::", 2)[0]), $"{member} is not forbidden."));
	}

	[Fact]
	public void ClientNeverDrivesTheSdkLifecycleOrFetchesAmbientContext()
	{
		List<string> violations = [];
		foreach (string assembly in ClientAssemblyCatalog.Names)
		{
			ClientAssemblyCatalog.ReadMetadata(assembly, (reader, _) =>
			{
				foreach (MemberReferenceHandle handle in reader.MemberReferences)
				{
					string member = MetadataSurface.DescribeMember(reader, handle,
						out MetadataSurface.TypeIdentity declaringType);
					bool pluginHostMember = declaringType.FullName == "CheatEngine.SDK.Hosting.Bootstrap.PluginHost";
					bool pluginLifecycleCall = declaringType.FullName == "CheatEngine.SDK.Hosting.Plugin.CheatEnginePlugin" &&
											   (member.Contains("::get_Context()", StringComparison.Ordinal) ||
												member.Contains("::OnEnable(", StringComparison.Ordinal) ||
												member.Contains("::OnDisable(", StringComparison.Ordinal));
					if (pluginHostMember || pluginLifecycleCall)
					{
						violations.Add($"{assembly} references {member}; Client must use the supplied context and respect the SDK " +
									   "plugin lifecycle.");
					}
				}
			});
		}

		Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
	}

	[Fact]
	public void ClientAssembliesDeclareNoFinalizers()
	{
		List<string> violations = [];
		foreach (string assembly in ClientAssemblyCatalog.Names)
		{
			ClientAssemblyCatalog.ReadMetadata(assembly, (reader, _) =>
			{
				foreach (MethodDefinitionHandle handle in reader.MethodDefinitions)
				{
					MethodDefinition method = reader.GetMethodDefinition(handle);
					if (reader.GetString(method.Name) == "Finalize" && method.GetParameters().Count == 0 &&
						(method.Attributes & MethodAttributes.Virtual) != 0)
					{
						violations.Add($"{MetadataSurface.ResolveTypeDefinition(reader, method.GetDeclaringType()).FullName} " +
									   "declares a finalizer; a finalizer must never repair a forgotten cleanup by touching " +
									   "Lua or the GUI.");
					}
				}
			});
		}

		Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
	}

	[Fact]
	public void DomainTypesDoNotHoldAServiceProvider()
	{
		const BindingFlags AllMembers = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static |
										BindingFlags.Instance | BindingFlags.DeclaredOnly;
		List<string> violations = [];
		foreach (Type type in ClientAssemblyCatalog.Load("CheatEngine.Client.Core").GetTypes())
		{
			foreach (FieldInfo field in type.GetFields(AllMembers).Where(static field =>
						 typeof(IServiceProvider).IsAssignableFrom(field.FieldType)))
			{
				violations.Add($"{type.FullName} field {field.Name}");
			}

			foreach (PropertyInfo property in type.GetProperties(AllMembers).Where(static property =>
						 typeof(IServiceProvider).IsAssignableFrom(property.PropertyType)))
			{
				violations.Add($"{type.FullName} property {property.Name}");
			}

			foreach (ConstructorInfo constructor in type.GetConstructors(AllMembers))
			{
				violations.AddRange(constructor.GetParameters()
					.Where(static parameter => typeof(IServiceProvider).IsAssignableFrom(parameter.ParameterType))
					.Select(parameter => $"{type.FullName} constructor parameter {parameter.Name}"));
			}
		}

		Assert.True(violations.Count == 0,
			"Core domain types must receive their dependencies explicitly; no service locator inside a domain:" +
			Environment.NewLine + string.Join(Environment.NewLine, violations));
	}

	[Fact]
	public void TableClientExposesNoStreamOrByteLoadPath()
	{
		Type[] forbidden =
		[
			typeof(Stream), typeof(byte[]), typeof(ReadOnlySpan<byte>), typeof(Span<byte>), typeof(ReadOnlyMemory<byte>),
			typeof(Memory<byte>), typeof(IEnumerable<byte>)
		];
		MethodInfo[] methods = typeof(ITableClient).GetMethods();
		List<string> violations = [];
		foreach (MethodInfo method in methods)
		{
			foreach (ParameterInfo parameter in method.GetParameters())
			{
				Type type = parameter.ParameterType.IsByRef ? parameter.ParameterType.GetElementType()! : parameter.ParameterType;
				if (forbidden.Any(candidate => candidate.IsAssignableFrom(type)))
				{
					violations.Add($"{method.Name} parameter {parameter.Name} accepts a raw table payload ({type}).");
				}
			}
		}

		Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
		Assert.All(methods.Where(static method => method.Name.Contains("LoadTrustedTable", StringComparison.Ordinal)),
			static method => Assert.Equal(typeof(TableLoadRequest), method.GetParameters()[0].ParameterType));
		Assert.All(methods.Where(static method => method.Name.Contains("SaveTable", StringComparison.Ordinal)),
			static method => Assert.Equal(typeof(TableSaveRequest), method.GetParameters()[0].ParameterType));
	}

	private static bool IsOwnershipAdoption(string member, string declaringType)
	{
		return (declaringType == "CheatEngine.SDK.Engine.Objects.CEObject" &&
				member.Contains("::.ctor(", StringComparison.Ordinal)) ||
			   (member.Contains("::.ctor(", StringComparison.Ordinal) &&
				member.Contains("CheatEngine.SDK.Engine.Objects.CEObject", StringComparison.Ordinal)) ||
			   member.Contains("::FromHandle(", StringComparison.Ordinal) ||
			   declaringType == "CheatEngine.SDK.Engine.Objects.ICEObject`1" ||
			   (declaringType == "CheatEngine.SDK.Engine.Objects.Owned`1" &&
				member.Contains("::Transfer(", StringComparison.Ordinal)) ||
			   member.Contains("::Abandon", StringComparison.Ordinal) ||
			   member.Contains("::PushUncheckedFunction(", StringComparison.Ordinal);
	}

	private static List<string> FindNativeImports(string assemblyPath)
	{
		List<string> violations = [];
		using FileStream stream = File.OpenRead(assemblyPath);
		using System.Reflection.PortableExecutable.PEReader peReader = new(stream);
		MetadataReader reader = peReader.GetMetadataReader();
		string assembly = reader.GetString(reader.GetAssemblyDefinition().Name);

		for (int row = 1; row <= reader.GetTableRowCount(TableIndex.ModuleRef); row++)
		{
			ModuleReference module = reader.GetModuleReference(MetadataTokens.ModuleReferenceHandle(row));
			violations.Add($"{assembly} imports native module '{reader.GetString(module.Name)}'.");
		}

		foreach (MethodDefinitionHandle handle in reader.MethodDefinitions)
		{
			MethodDefinition method = reader.GetMethodDefinition(handle);
			string owner = $"{MetadataSurface.ResolveTypeDefinition(reader, method.GetDeclaringType()).FullName}." +
						   reader.GetString(method.Name);
			if ((method.Attributes & MethodAttributes.PinvokeImpl) != 0)
			{
				violations.Add($"{assembly}: {owner} is a P/Invoke declaration.");
			}

			foreach (CustomAttributeHandle attributeHandle in method.GetCustomAttributes())
			{
				string attributeType = MetadataSurface.GetAttributeTypeName(reader, reader.GetCustomAttribute(attributeHandle));
				if (ForbiddenInteropAttributes.Contains(attributeType, StringComparer.Ordinal))
				{
					violations.Add($"{assembly}: {owner} carries {attributeType.Split('.')[^1]}.");
				}
			}

			if (DescribeSignature(method).Contains("fnptr(", StringComparison.Ordinal))
			{
				violations.Add($"{assembly}: {owner} exposes a function pointer in its signature.");
			}
		}

		foreach (MemberReferenceHandle handle in reader.MemberReferences)
		{
			string member = MetadataSurface.DescribeMember(reader, handle, out MetadataSurface.TypeIdentity type);
			if (type.FullName == "System.Runtime.InteropServices.NativeLibrary")
			{
				violations.Add($"{assembly} references {member}.");
			}
		}

		return violations;
	}

	private static string DescribeSignature(MethodDefinition method)
	{
		MethodSignature<MetadataSurface.SignatureName> signature =
			method.DecodeSignature(new MetadataSurface.SignatureNameProvider(), null);
		return string.Join(",", signature.ParameterTypes.Select(static parameter => parameter.Display)) + "->" +
			   signature.ReturnType.Display;
	}

	/// <summary>A typed SDK Lua member the Client uses, why, and the single Client type allowed to use it, if any.</summary>
	private sealed record SanctionedSdkLuaMember(string Member, string Reason, string? OnlyIn = null);

	/// <summary>Deliberate native-interop forms proving that the scan is not vacuous. Never called.</summary>
	private static unsafe class NativeImportFixture
	{
		// The ratchet must see a real DllImport; LibraryImport would hide it behind generated code.
#pragma warning disable SYSLIB1054
		[DllImport("kernel32.dll")]
		internal static extern uint GetCurrentThreadId();
#pragma warning restore SYSLIB1054

		[UnmanagedCallersOnly]
		internal static int Callback(int value)
		{
			return value;
		}

		internal static delegate* unmanaged<int, int> GetCallback()
		{
			return &Callback;
		}

		internal static bool Load()
		{
			return NativeLibrary.TryLoad("kernel32.dll", out _);
		}
	}
}
