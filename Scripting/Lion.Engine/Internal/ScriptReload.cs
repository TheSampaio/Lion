using System.Collections;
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
	private const BindingFlags StaticFields = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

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
			var carrier = new StateCarrier(retired, pending);
			var migrations = new List<(ulong Id, Instance Retired, Behaviour? Replacement, ScriptType? Type)>();
			foreach (var (id, instance) in Instances)
			{
				if (AssemblyLoadContext.GetLoadContext(instance.Behaviour.GetType().Assembly) != retired) continue;
				discovered.TryGetValue(instance.Behaviour.GetType().FullName!, out var type);
				Behaviour? replacement = type?.Create();
				if (replacement != null)
				{
					replacement.Entity = instance.Behaviour.Entity;
					carrier.Replace(instance.Behaviour, replacement);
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
				carrier.CopyFields(instance.Behaviour, replacement, reset);
				if (reset.Count > 0) Log.Warning($"[C#] Reload: '{name}' could not carry {string.Join(", ", reset)}; they start from their initial values.");
				ulong replacementId = checked(++_nextInstance);
				Instances.Add(replacementId, new Instance(replacement));
				NativeApi.CheckStatus(rebind(context, id, replacementId, type.Callbacks));
			}

			// Static state moves last, so a static naming an instance or object already carried keeps naming it.
			var staticReset = new List<string>();
			carrier.CopyStatics(staticReset);
			if (staticReset.Count > 0) Log.Warning($"[C#] Reload: could not carry static {string.Join(", ", staticReset)}; they start from their initial values.");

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

	// Rebuilds managed state from the retired build in the new one. Every object the game defines is recreated
	// as the new build's type of the same name, collections are rebuilt around carried elements, and delegates
	// are rebound to the matching new methods, so nothing carried keeps the retired context alive. Shared
	// references and cycles survive: each retired object maps to exactly one new object.
	private sealed class StateCarrier(GameContext retired, GameContext pending)
	{
		private readonly Dictionary<object, object> _carried = new(ReferenceEqualityComparer.Instance);
		private readonly Dictionary<Type, Type?> _types = [];

		public void Replace(Behaviour retiredBehaviour, Behaviour replacement) => _carried.Add(retiredBehaviour, replacement);

		// Fields match by declaring type and name, so a field moved to another class or renamed starts over.
		public void CopyFields(object source, object target, List<string> reset, string prefix = "")
		{
			Type stop = source is Behaviour ? typeof(Behaviour) : typeof(object);
			for (Type? type = source.GetType(); type != null && type != stop; type = type.BaseType)
			{
				Type? targetType = FindBase(target.GetType(), type.FullName!);
				foreach (var field in type.GetFields(InstanceFields))
				{
					var destination = targetType?.GetField(field.Name, InstanceFields);
					string name = $"{prefix}{type.Name}.{field.Name}";
					if (destination != null && TryCarry(field.GetValue(source), destination.FieldType, reset, name + ".", out object? value))
						destination.SetValue(target, value);
					else
						reset.Add(name);
				}
			}
		}

		public void CopyStatics(List<string> reset)
		{
			foreach (var assembly in retired.Assemblies)
			{
				foreach (var type in LoadableTypes(assembly))
				{
					// Compiler caches (lambda singletons, cached delegates) are rebuilt by the new build itself.
					if (type.ContainsGenericParameters || type.IsDefined(typeof(CompilerGeneratedAttribute), false)) continue;
					var fields = type.GetFields(StaticFields).Where(field => !field.IsLiteral && !field.IsInitOnly && !field.Name.StartsWith('<')).ToArray();
					if (fields.Length == 0) continue;
					Type? mapped = Map(type);
					if (mapped == null) continue;
					// Its own initializer runs first, or it would later overwrite what was carried.
					RuntimeHelpers.RunClassConstructor(mapped.TypeHandle);
					foreach (var field in fields)
					{
						var destination = mapped.GetField(field.Name, StaticFields);
						string name = $"{type.Name}.{field.Name}";
						if (destination != null && !destination.IsInitOnly && !destination.IsLiteral
							&& TryCarry(field.GetValue(null), destination.FieldType, reset, name + ".", out object? value))
							destination.SetValue(null, value);
						else
							reset.Add(name);
					}
				}
			}
		}

		private bool TryCarry(object? value, Type destination, List<string> reset, string prefix, out object? carried)
		{
			carried = null;
			try { return Carry(value, destination, reset, prefix, out carried); }
			// A game constructor or accessor that throws costs only the value being carried.
			catch (Exception exception) when (exception is not OutOfMemoryException) { return false; }
		}

		private bool Carry(object? value, Type destination, List<string> reset, string prefix, out object? carried)
		{
			carried = null;
			if (value == null) return !destination.IsValueType || Nullable.GetUnderlyingType(destination) != null;
			if (_carried.TryGetValue(value, out var known)) { carried = known; return Accepts(destination, known.GetType()); }

			Type type = value.GetType();
			// An instance whose script no longer exists is gone; another assembly's instance is not ours to copy.
			if (value is Behaviour)
			{
				carried = IsRetired(type) ? null : value;
				return carried != null && Accepts(destination, type);
			}
			if (value is Delegate callback) return CarryDelegate(callback, destination, reset, prefix, out carried);
			if (type.IsEnum)
			{
				Type? target = Map(type);
				if (target == null || !Accepts(destination, target)) return false;
				string? name = Enum.GetName(type, value);
				if (name == null || !Enum.TryParse(target, name, false, out carried)) carried = Enum.ToObject(target, Convert.ToInt64(value));
				return true;
			}
			if (type.IsArray || IsRebuiltCollection(type)) return CarryCollection(value, type, destination, reset, prefix, out carried);
			if (!IsRetired(type))
			{
				carried = value;
				return IsShareable(type) && Accepts(destination, type);
			}

			Type? mapped = Map(type);
			if (mapped == null || !Accepts(destination, mapped)) return false;
			object copy = Instantiate(mapped);
			if (!mapped.IsValueType) _carried.Add(value, copy);
			CopyFields(value, copy, reset, prefix);
			carried = copy;
			return true;
		}

		private bool CarryCollection(object value, Type type, Type destination, List<string> reset, string prefix, out object? carried)
		{
			carried = null;
			Type? mapped = Map(type);
			if (mapped == null || !Accepts(destination, mapped)) return false;

			if (value is Array array)
			{
				if (array.Rank != 1) return false;
				Type element = mapped.GetElementType()!;
				var copy = Array.CreateInstance(element, array.Length);
				_carried.Add(value, copy);
				for (int index = 0; index < array.Length; index++)
				{
					if (!TryCarry(array.GetValue(index), element, reset, $"{prefix}[{index}].", out object? item)) return false;
					copy.SetValue(item, index);
				}
				carried = copy;
				return true;
			}

			object rebuilt = Activator.CreateInstance(mapped)!;
			_carried.Add(value, rebuilt);
			Type[] arguments = mapped.GetGenericArguments();
			if (value is IDictionary dictionary)
			{
				var target = (IDictionary)rebuilt;
				foreach (DictionaryEntry entry in dictionary)
				{
					if (!TryCarry(entry.Key, arguments[0], reset, prefix, out object? key) || key == null
						|| !TryCarry(entry.Value, arguments[1], reset, prefix, out object? item)) return false;
					target.Add(key, item);
				}
			}
			else
			{
				// A stack enumerates from its top, so its items go back in reverse to keep that top.
				Type definition = type.GetGenericTypeDefinition();
				var items = ((IEnumerable)value).Cast<object?>().ToList();
				if (definition == typeof(Stack<>)) items.Reverse();
				string adder = definition == typeof(Queue<>) ? "Enqueue" : definition == typeof(Stack<>) ? "Push"
					: definition == typeof(LinkedList<>) ? "AddLast" : "Add";
				MethodInfo? add = mapped.GetMethod(adder, [arguments[0]]);
				if (add == null) return false;
				foreach (object? item in items)
				{
					if (!TryCarry(item, arguments[0], reset, prefix, out object? element)) return false;
					add.Invoke(rebuilt, [element]);
				}
			}
			carried = rebuilt;
			return true;
		}

		// Each method a delegate invokes is found again by name and mapped signature on the new build's type.
		private bool CarryDelegate(Delegate value, Type destination, List<string> reset, string prefix, out object? carried)
		{
			carried = null;
			Type? delegateType = Map(value.GetType());
			if (delegateType == null || !Accepts(destination, delegateType)) return false;
			Delegate? combined = null;
			foreach (var single in value.GetInvocationList())
			{
				MethodInfo method = single.Method;
				if (method.IsGenericMethod || method.DeclaringType == null) return false;
				Type? owner = Map(method.DeclaringType);
				MethodInfo? target = owner == null ? null : owner == method.DeclaringType ? method : FindMethod(owner, method);
				if (target == null) return false;
				object? receiver = null;
				if (!method.IsStatic && !TryCarry(single.Target, owner!, reset, prefix, out receiver)) return false;
				combined = Delegate.Combine(combined, method.IsStatic
					? Delegate.CreateDelegate(delegateType, target)
					: Delegate.CreateDelegate(delegateType, receiver, target));
			}
			carried = combined;
			return true;
		}

		private MethodInfo? FindMethod(Type owner, MethodInfo method)
		{
			var parameters = method.GetParameters().Select(parameter => Map(parameter.ParameterType)).ToArray();
			if (parameters.Any(parameter => parameter == null)) return null;
			Type? returns = Map(method.ReturnType);
			return owner.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
				.FirstOrDefault(candidate => candidate.Name == method.Name && candidate.ReturnType == returns
					&& candidate.GetParameters().Select(parameter => parameter.ParameterType).SequenceEqual(parameters!));
		}

		// The new build's type standing for 'type': itself when nothing in it comes from the retired build, the
		// same-named type otherwise, or null when the new build no longer has it.
		private Type? Map(Type type)
		{
			if (_types.TryGetValue(type, out var known)) return known;
			Type? mapped;
			if (type.HasElementType)
			{
				Type? element = Map(type.GetElementType()!);
				mapped = element == null ? null : type.IsArray ? (type.GetArrayRank() == 1 ? element.MakeArrayType() : element.MakeArrayType(type.GetArrayRank()))
					: type.IsByRef ? element.MakeByRefType() : type.IsPointer ? element.MakePointerType() : null;
			}
			else if (type.IsGenericType && !type.IsGenericTypeDefinition)
			{
				Type? definition = Map(type.GetGenericTypeDefinition());
				var arguments = type.GetGenericArguments().Select(Map).ToArray();
				mapped = definition == null || arguments.Any(argument => argument == null) ? null : definition.MakeGenericType(arguments!);
			}
			else if (!IsRetired(type)) mapped = type;
			else
			{
				string assemblyName = type.Assembly.GetName().Name!;
				Assembly? assembly = pending.Assemblies.FirstOrDefault(candidate => candidate.GetName().Name == assemblyName);
				try { assembly ??= pending.LoadFromAssemblyName(type.Assembly.GetName()); }
				catch (Exception exception) when (exception is FileNotFoundException or FileLoadException or BadImageFormatException) { }
				mapped = assembly?.GetType(type.FullName!, false);
			}
			_types[type] = mapped;
			return mapped;
		}

		private bool IsRetired(Type type) => AssemblyLoadContext.GetLoadContext(type.Assembly) == retired;

		private static bool Accepts(Type destination, Type type) => (Nullable.GetUnderlyingType(destination) ?? destination).IsAssignableFrom(type);

		// Rebuilt even when the framework defines them: their elements may be game objects, and a carried
		// instance must not share a mutable collection with the instance it replaced.
		private static bool IsRebuiltCollection(Type type)
		{
			if (!type.IsGenericType) return false;
			Type definition = type.GetGenericTypeDefinition();
			return definition == typeof(List<>) || definition == typeof(Dictionary<,>) || definition == typeof(HashSet<>)
				|| definition == typeof(Queue<>) || definition == typeof(Stack<>) || definition == typeof(SortedDictionary<,>)
				|| definition == typeof(SortedSet<>) || definition == typeof(LinkedList<>);
		}

		private static object Instantiate(Type type)
		{
			if (type.IsValueType) return Activator.CreateInstance(type)!;
			// A parameterless constructor gives fields the new build added their initial values.
			var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes);
			return constructor != null ? constructor.Invoke(null) : RuntimeHelpers.GetUninitializedObject(type);
		}

		private static Type? FindBase(Type? type, string fullName)
		{
			for (; type != null; type = type.BaseType)
				if (type.FullName == fullName) return type;
			return null;
		}

		private static IEnumerable<Type> LoadableTypes(Assembly assembly)
		{
			try { return assembly.GetTypes(); }
			catch (ReflectionTypeLoadException exception) { return exception.Types.Where(type => type != null)!; }
		}
	}

	// Types from Lion.Engine or the framework cannot root a game context, unless built over a game type.
	private static bool IsShareable(Type type)
	{
		if (type.Assembly.IsCollectible) return false;
		if (type.HasElementType) return IsShareable(type.GetElementType()!);
		return !type.IsGenericType || type.GetGenericArguments().All(IsShareable);
	}
}
