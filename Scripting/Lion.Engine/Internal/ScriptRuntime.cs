using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Text;

namespace Lion.Engine.Internal;

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ManagedFunctions
{
	internal uint Version;
	internal uint Size;
	internal delegate* unmanaged[Cdecl]<byte*, delegate* unmanaged[Cdecl]<byte*, int>, int> LoadAssembly;
	internal delegate* unmanaged[Cdecl]<ulong, byte*, ulong*, uint*, int> Create;
	internal delegate* unmanaged[Cdecl]<ulong, int, float, int> Invoke;
	internal delegate* unmanaged[Cdecl]<ulong, int> Destroy;
	internal delegate* unmanaged[Cdecl]<int> Shutdown;
	internal delegate* unmanaged[Cdecl]<void*, delegate* unmanaged[Cdecl]<void*, byte*, int>, int> EnumerateTypes;
	internal delegate* unmanaged[Cdecl]<byte*, void*, delegate* unmanaged[Cdecl]<void*, byte*, FieldValue*, int>, int> Describe;
	internal delegate* unmanaged[Cdecl]<ulong, void*, delegate* unmanaged[Cdecl]<void*, byte*, FieldValue*, int>, int> ReadFields;
	internal delegate* unmanaged[Cdecl]<ulong, byte*, FieldValue*, int> WriteField;
	internal delegate* unmanaged[Cdecl]<ulong, ulong, int, int> Contact;
	internal delegate* unmanaged[Cdecl]<ulong, int> PausedUpdates;
	internal delegate* unmanaged[Cdecl]<byte*, byte*, delegate* unmanaged[Cdecl]<byte*, int>, void*,
		delegate* unmanaged[Cdecl]<void*, ulong, ulong, uint, int>, int> Reload;
}

internal static unsafe partial class ScriptRuntime
{
	internal static int CurrentCallback { get; private set; } = -1;
	internal sealed class Instance(Behaviour behaviour)
	{
		internal readonly Behaviour Behaviour = behaviour;
		internal bool Faulted;
	}

	internal sealed class GameContext(string assemblyPath) : AssemblyLoadContext(isCollectible: true)
	{
		private readonly AssemblyDependencyResolver _resolver = new(assemblyPath);
		protected override Assembly? Load(AssemblyName assemblyName)
		{
			var api = typeof(Behaviour).Assembly;
			if (assemblyName.Name == api.GetName().Name)
			{
				if (!AssemblyName.ReferenceMatchesDefinition(assemblyName, api.GetName()))
				{
					throw new FileLoadException("The game references an incompatible Lion.Engine assembly.");
				}
				return api;
			}
			string? path = _resolver.ResolveAssemblyToPath(assemblyName);
			return path == null ? null : LoadFromAssemblyPath(path);
		}
	}

	internal sealed record ScriptType(Func<Behaviour> Create, uint Callbacks, Dictionary<string, FieldMetadata> Fields, GameContext Context);
	private static readonly string[] CallbackNames = ["OnAwake", "OnEnable", "OnDisable", "OnUpdateBegin", "OnUpdate", "OnUpdateEnd"];
	private static readonly string[] ContactNames = [nameof(Behaviour.OnCollision), nameof(Behaviour.OnCollisionEnd),
		nameof(Behaviour.OnTriggerEnter), nameof(Behaviour.OnTriggerExit)];
	private static readonly Dictionary<string, ScriptType> Factories = new(StringComparer.Ordinal);
	private static readonly Dictionary<ulong, Instance> Instances = [];
	private static readonly Dictionary<string, GameContext> Contexts = new(StringComparer.OrdinalIgnoreCase);
	// Unload only requests collection; these let verification prove that nothing still roots a game.
	private static readonly List<WeakReference> UnloadedContexts = [];
	internal static int UnloadedContextTotal { get; private set; }
	private static ulong _nextInstance;
	internal static T? GetBehaviour<T>(ulong id) where T : Behaviour => Instances.TryGetValue(id, out var instance) ? instance.Behaviour as T : null;

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	public static int Initialize(NativeFunctions* native, ManagedFunctions* managed)
	{
		try
		{
			if (managed == null || managed->Version != 9 || managed->Size != sizeof(ManagedFunctions)
				|| !NativeApi.Bind(native))
			{
				return 1;
			}
			managed->LoadAssembly = &LoadAssembly;
			managed->Create = &Create;
			managed->Invoke = &Invoke;
			managed->Destroy = &Destroy;
			managed->Shutdown = &Shutdown;
			managed->EnumerateTypes = &EnumerateTypes;
			managed->Describe = &Describe;
			managed->ReadFields = &ReadFields;
			managed->WriteField = &WriteField;
			managed->Contact = &Contact;
			managed->PausedUpdates = &PausedUpdates;
			managed->Reload = &Reload;
			return 0;
		}
		catch { return 1; }
	}

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	private static int LoadAssembly(byte* path, delegate* unmanaged[Cdecl]<byte*, int> canRegister)
	{
		GameContext? pending = null;
		try
		{
			NativeApi.CheckThread();
			string assemblyPath = Marshal.PtrToStringUTF8((nint)path) ?? throw new ArgumentNullException(nameof(path));
			assemblyPath = Path.GetFullPath(assemblyPath);
			if (Contexts.ContainsKey(assemblyPath))
			{
				throw new InvalidOperationException($"Assembly '{assemblyPath}' is already loaded.");
			}
			pending = new GameContext(assemblyPath);
			var discovered = Discover(pending, pending.LoadFromAssemblyPath(assemblyPath), canRegister, null);
			foreach (var entry in discovered)
			{
				Factories.Add(entry.Key, entry.Value);
			}
			Contexts.Add(assemblyPath, pending);
			pending = null;
			return 0;
		}
		catch (Exception exception) { Unload(pending); return Report(0, "Assembly discovery", exception); }
	}

	// 'replacing' is the context a reload retires: its names may be registered again by the new build.
	private static Dictionary<string, ScriptType> Discover(GameContext context, Assembly assembly,
		delegate* unmanaged[Cdecl]<byte*, int> canRegister, GameContext? replacing)
	{
		var discovered = new Dictionary<string, ScriptType>(StringComparer.Ordinal);
		foreach (var type in assembly.GetTypes())
		{
			if (type.IsAbstract || type.ContainsGenericParameters || !type.IsPublic || !type.IsSubclassOf(typeof(Behaviour)))
			{
				continue;
			}
			var constructor = type.GetConstructor(Type.EmptyTypes)
				?? throw new InvalidOperationException($"Behaviour '{type.FullName}' needs a public parameterless constructor.");
			string name = type.FullName!;
			if (Factories.TryGetValue(name, out var existing) && existing.Context != replacing)
			{
				throw new InvalidOperationException($"Behaviour '{name}' is already registered.");
			}
			fixed (byte* nativeName = Encoding.UTF8.GetBytes(name + '\0'))
			{
				if (canRegister == null || canRegister(nativeName) != 0)
				{
					throw new InvalidOperationException($"Behaviour '{name}' conflicts with an existing native component.");
				}
			}
			uint callbacks = 0;
			for (int index = 0; index < CallbackNames.Length; index++)
			{
				var method = type.GetMethod(CallbackNames[index], index < 3 ? Type.EmptyTypes : [typeof(float)]);
				if (method?.DeclaringType != typeof(Behaviour)) { callbacks |= 1u << index; }
			}
			for (int phase = 0; phase < ContactNames.Length; phase++)
			{
				if (type.GetMethod(ContactNames[phase], [typeof(Entity)])?.DeclaringType != typeof(Behaviour)) callbacks |= 1u << ContactBit(phase);
			}
			if (type.GetMethod(nameof(Behaviour.OnRender), Type.EmptyTypes)?.DeclaringType != typeof(Behaviour)) callbacks |= 1u << 8;
			discovered.Add(name, new ScriptType(Expression.Lambda<Func<Behaviour>>(Expression.New(constructor)).Compile(), callbacks,
				FieldMetadata.Discover(type), context));
		}
		return discovered;
	}

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	private static int Create(ulong entity, byte* name, ulong* result, uint* callbacks)
	{
		try
		{
			NativeApi.CheckThread();
			if (result == null || callbacks == null) { throw new ArgumentNullException(nameof(result)); }
			*result = 0;
			*callbacks = 0;
			string typeName = Marshal.PtrToStringUTF8((nint)name) ?? throw new ArgumentNullException(nameof(name));
			if (!Factories.TryGetValue(typeName, out var factory))
			{
				throw new InvalidOperationException($"Behaviour '{typeName}' was not discovered.");
			}
			NativeApi.CheckStatus(NativeStatus(entity));
			var behaviour = factory.Create();
			behaviour.Entity = new Entity(entity);
			ulong id = checked(++_nextInstance);
			Instances.Add(id, new Instance(behaviour));
			*result = id;
			*callbacks = factory.Callbacks;
			return 0;
		}
		catch (Exception exception) { return Report(entity, "Script creation", exception); }
	}

	private static int NativeStatus(ulong entity) => NativeApi.IsEntityValid(entity) ? 0 : 1;

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	private static int EnumerateTypes(void* context, delegate* unmanaged[Cdecl]<void*, byte*, int> receive)
	{
		try
		{
			NativeApi.CheckThread();
			if (receive == null) { throw new ArgumentNullException(nameof(receive)); }
			foreach (string name in Factories.Keys)
			{
				fixed (byte* text = Encoding.UTF8.GetBytes(name + '\0')) { NativeApi.CheckStatus(receive(context, text)); }
			}
			return 0;
		}
		catch (Exception exception) { return Report(0, "Script catalog", exception); }
	}

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	private static int Describe(byte* name, void* context,
		delegate* unmanaged[Cdecl]<void*, byte*, FieldValue*, int> receive)
	{
		try
		{
			NativeApi.CheckThread();
			var type = Factories[Marshal.PtrToStringUTF8((nint)name)!];
			if (type.Fields.Count == 0) { return 0; }
			var defaults = type.Create();
			foreach (var field in type.Fields.Values) { field.Emit(defaults, context, receive); }
			return 0;
		}
		catch (Exception exception) { return Report(0, "Script field defaults", exception); }
	}

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	private static int ReadFields(ulong id, void* context,
		delegate* unmanaged[Cdecl]<void*, byte*, FieldValue*, int> receive)
	{
		try
		{
			NativeApi.CheckThread();
			var owner = Instances[id].Behaviour;
			foreach (var field in Factories[owner.GetType().FullName!].Fields.Values) { field.Emit(owner, context, receive); }
			return 0;
		}
		catch (Exception exception) { return Report(0, "Script field read", exception); }
	}

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	private static int WriteField(ulong id, byte* name, FieldValue* value)
	{
		try
		{
			NativeApi.CheckThread();
			var owner = Instances[id].Behaviour;
			FieldMetadata.Write(Factories[owner.GetType().FullName!].Fields, owner, Marshal.PtrToStringUTF8((nint)name)!, value);
			return 0;
		}
		catch (Exception exception) { return Report(0, "Script field write", exception); }
	}

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	private static int Invoke(ulong id, int callback, float deltaTime)
	{
		float previousDeltaTime = Time.CallbackDeltaTime;
		int previousCallback = CurrentCallback;
		Instance? instance = null;
		try
		{
			NativeApi.CheckThread();
			if (!Instances.TryGetValue(id, out instance) || instance.Faulted) { return 1; }
			NativeApi.CheckStatus(NativeStatus(instance.Behaviour.Entity.Handle));
			Time.CallbackDeltaTime = callback is >= 3 and <= 5 ? deltaTime : 0;
			CurrentCallback = callback;
			switch (callback)
			{
				case 0: instance.Behaviour.OnAwake(); break;
				case 1: instance.Behaviour.OnEnable(); break;
				case 2: instance.Behaviour.OnDisable(); break;
				case 3: instance.Behaviour.OnUpdateBegin(deltaTime); break;
				case 4: instance.Behaviour.OnUpdate(deltaTime); break;
				case 5: instance.Behaviour.OnUpdateEnd(deltaTime); break;
				case 8: instance.Behaviour.OnRender(); break;
				default: throw new ArgumentOutOfRangeException(nameof(callback));
			}
			return 0;
		}
		catch (Exception exception)
		{
			if (instance != null) { instance.Faulted = true; }
			return Report(instance?.Behaviour.Entity.Handle ?? 0,
				$"{instance?.Behaviour.GetType().FullName}, {CallbackName(callback)}", exception);
		}
		finally { Time.CallbackDeltaTime = previousDeltaTime; CurrentCallback = previousCallback; }
	}

	private static string CallbackName(int callback) => callback switch
	{
		0 => "OnAwake", 1 => "OnEnable", 2 => "OnDisable", 3 => "OnUpdateBegin",
		4 => "OnUpdate", 5 => "OnUpdateEnd", _ => "Unknown callback"
	};

	// Collision begin kept its original bit; later contact phases follow OnRender's bit 8.
	private static int ContactBit(int phase) => phase == 0 ? 6 : 8 + phase;

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	private static int Contact(ulong id, ulong other, int phase)
	{
		int previous = CurrentCallback;
		Instance? instance = null;
		try
		{
			NativeApi.CheckThread();
			if (!Instances.TryGetValue(id, out instance) || instance.Faulted) return 1;
			NativeApi.CheckStatus(NativeStatus(instance.Behaviour.Entity.Handle));
			CurrentCallback = 7;
			var entity = new Entity(other);
			switch (phase)
			{
				case 0: instance.Behaviour.OnCollision(entity); break;
				case 1: instance.Behaviour.OnCollisionEnd(entity); break;
				case 2: instance.Behaviour.OnTriggerEnter(entity); break;
				case 3: instance.Behaviour.OnTriggerExit(entity); break;
				default: throw new ArgumentOutOfRangeException(nameof(phase));
			}
			return 0;
		}
		catch (Exception exception)
		{
			if (instance != null) instance.Faulted = true;
			string callback = phase is >= 0 and < 4 ? ContactNames[phase] : "Unknown contact";
			return Report(instance?.Behaviour.Entity.Handle ?? 0, $"{instance?.Behaviour.GetType().FullName}, {callback}", exception);
		}
		finally { CurrentCallback = previous; }
	}

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	private static int PausedUpdates(ulong id)
	{
		try { NativeApi.CheckThread(); return Instances.TryGetValue(id, out var instance) && !instance.Faulted && instance.Behaviour.UpdatesWhenPaused ? 1 : 0; }
		catch (Exception exception) { Report(0, "UpdatesWhenPaused", exception); return 0; }
	}

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	private static int Destroy(ulong id)
	{
		try { NativeApi.CheckThread(); return DestroyInstance(id); }
		catch (Exception exception) { return Report(0, "Script destruction", exception); }
	}

	private static int DestroyInstance(ulong id) => Instances.Remove(id, out var instance) ? RunDestroy(instance) : 0;

	private static int RunDestroy(Instance instance)
	{
		int previousCallback = CurrentCallback;
		CurrentCallback = 6;
		try { instance.Behaviour.OnDestroy(); return 0; }
		catch (Exception exception)
		{
			return Report(instance.Behaviour.Entity.Handle,
				$"{instance.Behaviour.GetType().FullName}, OnDestroy", exception);
		}
		finally { CurrentCallback = previousCallback; }
	}

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	private static int Shutdown()
	{
		try
		{
			NativeApi.CheckThread();
			bool failed = false;
			foreach (ulong id in Instances.Keys.ToArray()) { failed |= DestroyInstance(id) != 0; }
			Factories.Clear();
			foreach (var context in Contexts.Values) { Unload(context); }
			Contexts.Clear();
			return failed ? 1 : 0;
		}
		catch (Exception exception) { return Report(0, "Runtime shutdown", exception); }
	}

	private static void Unload(GameContext? context)
	{
		if (context == null) return;
		context.Unload();
		UnloadedContexts.Add(new WeakReference(context));
		UnloadedContextTotal++;
	}

	/// <summary>Collects until every unloaded game context is reclaimed or the attempts run out.</summary>
	/// <returns>How many unloaded contexts something still keeps alive.</returns>
	[MethodImpl(MethodImplOptions.NoInlining)]
	internal static int CountLiveUnloadedContexts(int attempts = 10)
	{
		for (int attempt = 0; attempt < attempts && UnloadedContexts.Count > 0; attempt++)
		{
			GC.Collect();
			GC.WaitForPendingFinalizers();
			UnloadedContexts.RemoveAll(context => !context.IsAlive);
		}
		return UnloadedContexts.Count;
	}

	private static int Report(ulong entity, string callback, Exception exception)
	{
		try { NativeApi.ReportError(entity, $"[C#] {callback}: {exception}"); }
		catch { /* Reporting must never unwind into the native host. */ }
		return 1;
	}
}
