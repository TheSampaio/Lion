using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

namespace Lion.Engine.Internal;

// In-place gameplay reload: the native scene, its entities, components and physics stay alive while every
// managed instance of the retired game assembly is recreated from the new build, without OnAwake, and
// receives the field values it can safely carry across the two load contexts.
internal static unsafe partial class ScriptRuntime
{
	private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	private static int Reload(byte* previous, byte* path, delegate* unmanaged[Cdecl]<byte*, int> canRegister,
		void* context, delegate* unmanaged[Cdecl]<void*, ulong, ulong, uint, int> rebind)
	{
		GameContext? pending = null;
		try
		{
			NativeApi.CheckThread();
			if (rebind == null) throw new ArgumentNullException(nameof(rebind));
			string retiredPath = Path.GetFullPath(Marshal.PtrToStringUTF8((nint)previous) ?? throw new ArgumentNullException(nameof(previous)));
			string assemblyPath = Path.GetFullPath(Marshal.PtrToStringUTF8((nint)path) ?? throw new ArgumentNullException(nameof(path)));
			if (!Contexts.TryGetValue(retiredPath, out var retired)) throw new InvalidOperationException($"Assembly '{retiredPath}' is not loaded.");
			if (Contexts.ContainsKey(assemblyPath)) throw new InvalidOperationException($"Assembly '{assemblyPath}' is already loaded.");

			pending = new GameContext(assemblyPath);
			var discovered = Discover(pending, pending.LoadFromAssemblyPath(assemblyPath), canRegister, retired);

			// Construct every replacement before changing anything, so a throwing constructor leaves the
			// running game exactly as it was.
			var replacements = new Dictionary<Behaviour, Behaviour>(ReferenceEqualityComparer.Instance);
			var migrations = new List<(ulong Id, Instance Retired, Behaviour? Replacement, ScriptType? Type)>();
			foreach (var (id, instance) in Instances)
			{
				if (AssemblyLoadContext.GetLoadContext(instance.Behaviour.GetType().Assembly) != retired) continue;
				discovered.TryGetValue(instance.Behaviour.GetType().FullName!, out var type);
				Behaviour? replacement = type?.Create();
				if (replacement != null)
				{
					replacement.Entity = instance.Behaviour.Entity;
					replacements.Add(instance.Behaviour, replacement);
				}
				migrations.Add((id, instance, replacement, type));
			}

			foreach (var (id, instance, replacement, type) in migrations)
			{
				Instances.Remove(id);
				string name = instance.Behaviour.GetType().FullName!;
				if (replacement == null || type == null)
				{
					Log.Warning($"[C#] Reload: '{name}' no longer exists; its instance was destroyed.");
					RunDestroy(instance);
					NativeApi.CheckStatus(rebind(context, id, 0, 0));
					continue;
				}
				var reset = new List<string>();
				CopyFields(instance.Behaviour, replacement, retired, replacements, reset);
				if (reset.Count > 0) Log.Warning($"[C#] Reload: '{name}' could not carry {string.Join(", ", reset)}; they start from their initial values.");
				ulong replacementId = checked(++_nextInstance);
				Instances.Add(replacementId, new Instance(replacement));
				NativeApi.CheckStatus(rebind(context, id, replacementId, type.Callbacks));
			}

			foreach (string name in Factories.Where(entry => entry.Value.Context == retired).Select(entry => entry.Key).ToArray()) Factories.Remove(name);
			foreach (var entry in discovered) Factories.Add(entry.Key, entry.Value);
			Contexts.Remove(retiredPath);
			Unload(retired);
			Contexts.Add(assemblyPath, pending);
			pending = null;
			return 0;
		}
		catch (Exception exception) { Unload(pending); return Report(0, "Script reload", exception); }
	}

	// Fields match by declaring type and name, so a field moved to another class or renamed starts over.
	private static void CopyFields(object source, object target, GameContext retired,
		Dictionary<Behaviour, Behaviour> replacements, List<string> reset)
	{
		Type stop = source is Behaviour ? typeof(Behaviour) : typeof(object);
		for (Type? type = source.GetType(); type != null && type != stop; type = type.BaseType)
		{
			Type? targetType = FindType(target.GetType(), type.FullName!);
			foreach (var field in type.GetFields(InstanceFields))
			{
				var destination = targetType?.GetField(field.Name, InstanceFields);
				if (destination != null && TryCarry(field.GetValue(source), destination.FieldType, retired, replacements, out object? value))
					destination.SetValue(target, value);
				else
					reset.Add($"{type.Name}.{field.Name}");
			}
		}
	}

	private static Type? FindType(Type? type, string fullName)
	{
		for (; type != null; type = type.BaseType)
			if (type.FullName == fullName) return type;
		return null;
	}

	// Carries a value into the new build without letting it keep the retired load context alive.
	private static bool TryCarry(object? value, Type destination, GameContext retired,
		Dictionary<Behaviour, Behaviour> replacements, out object? carried)
	{
		carried = null;
		if (value == null) return !destination.IsValueType || Nullable.GetUnderlyingType(destination) != null;
		Type type = value.GetType();
		if (value is Behaviour behaviour)
		{
			carried = replacements.TryGetValue(behaviour, out var replacement) ? replacement
				: AssemblyLoadContext.GetLoadContext(behaviour.GetType().Assembly) == retired ? null : behaviour;
			return carried != null && destination.IsInstanceOfType(carried);
		}
		if (type.IsEnum && destination.IsEnum)
		{
			string? name = Enum.GetName(type, value);
			if (name != null && Enum.TryParse(destination, name, false, out carried)) return true;
			carried = Enum.ToObject(destination, Convert.ToInt64(value));
			return true;
		}
		// A delegate's target is arbitrary game code, and would root the retired context.
		if (value is Delegate) return false;
		if (IsShareable(type)) { carried = value; return destination.IsAssignableFrom(type); }
		// A struct the game defines is plain data: rebuild it field by field in the new build's type.
		if (type.IsValueType && destination.IsValueType && type.FullName == destination.FullName)
		{
			object copy = RuntimeHelpers.GetUninitializedObject(destination);
			var nested = new List<string>();
			CopyFields(value, copy, retired, replacements, nested);
			carried = copy;
			return nested.Count == 0;
		}
		return false;
	}

	// Types from Lion.Engine or the framework cannot root a game context, unless built over a game type.
	private static bool IsShareable(Type type)
	{
		if (type.Assembly.IsCollectible) return false;
		if (type.HasElementType) return IsShareable(type.GetElementType()!);
		return !type.IsGenericType || type.GetGenericArguments().All(IsShareable);
	}
}
