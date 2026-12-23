using System.Collections;
using System.Globalization;
using System.Linq.Expressions;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace Lion.Engine.Internal;

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct FieldValue
{
	internal int Kind;
	internal int ElementKind;
	internal float Number;
	internal int Integer;
	internal float X;
	internal float Y;
	internal ulong Handle;
	internal byte* Text;
	internal byte* Options;
}

// An editable field's metadata. Kinds: 0 float, 1 int, 2 bool, 3 string, 4 Vector2, 5 enum by name, 6 list, and 7 a
// link to an Entity, a Behaviour or a native component, which crosses as its entity's handle. A list crosses as a
// header followed by one value per element named "Name[index]".
internal sealed unsafe class FieldMetadata
{
	private const int ListKind = 6;
	private const int MaxListLength = 4096;

	internal readonly string Name;
	private readonly Type _type;
	private readonly ValueCodec _codec;
	private readonly bool _isList;
	private readonly Func<Behaviour, object?> _get;
	private readonly Action<Behaviour, object?> _set;

	private FieldMetadata(FieldInfo field, ValueCodec codec, bool isList)
	{
		Name = field.Name;
		_type = field.FieldType;
		_codec = codec;
		_isList = isList;
		var owner = Expression.Parameter(typeof(Behaviour));
		var value = Expression.Parameter(typeof(object));
		var member = Expression.Field(Expression.Convert(owner, field.DeclaringType!), field);
		_get = Expression.Lambda<Func<Behaviour, object?>>(Expression.Convert(member, typeof(object)), owner).Compile();
		_set = Expression.Lambda<Action<Behaviour, object?>>(
			Expression.Assign(member, Expression.Convert(value, field.FieldType)), owner, value).Compile();
	}

	internal static Dictionary<string, FieldMetadata> Discover(Type type)
	{
		var fields = new Dictionary<string, FieldMetadata>(StringComparer.Ordinal);
		for (Type? current = type; current != typeof(Behaviour) && current != null; current = current.BaseType)
		{
			foreach (var field in current.GetFields(BindingFlags.Instance | BindingFlags.Static
				| BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
			{
				if (!field.IsDefined(typeof(EditableAttribute))) { continue; }
				Type? element = ElementType(field.FieldType);
				ValueCodec? codec = ValueCodec.For(element ?? field.FieldType);
				if (field.IsStatic || field.IsInitOnly || codec == null || fields.ContainsKey(field.Name))
				{
					throw new InvalidOperationException($"Editable field '{type.FullName}.{field.Name}' must have a unique name, be mutable and use a supported instance-field type.");
				}
				fields.Add(field.Name, new FieldMetadata(field, codec, element != null));
			}
		}
		return fields;
	}

	// The element type of an editable array or List; null for anything else.
	private static Type? ElementType(Type type)
	{
		if (type.IsArray) return type.GetArrayRank() == 1 ? type.GetElementType() : null;
		return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>) ? type.GetGenericArguments()[0] : null;
	}

	internal void Emit(Behaviour owner, void* context, delegate* unmanaged[Cdecl]<void*, byte*, FieldValue*, int> receive)
	{
		object? value = _get(owner);
		if (!_isList)
		{
			_codec.Send(Name, value, context, receive);
			return;
		}
		var list = (IList?)value;
		int count = list?.Count ?? 0;
		var header = new FieldValue { Kind = ListKind, ElementKind = _codec.Kind, Integer = count };
		ValueCodec.Send(Name, header, "", _codec.Options, context, receive);
		for (int index = 0; index < count; index++) _codec.Send($"{Name}[{index}]", list![index], context, receive);
	}

	// Applies a value the native side wrote: a whole field, a list's new count, or one element ("Name[index]").
	internal static void Write(Dictionary<string, FieldMetadata> fields, Behaviour owner, string name, FieldValue* state)
	{
		if (state == null) { throw new ArgumentNullException(nameof(state)); }
		if (fields.TryGetValue(name, out var field))
		{
			field.Apply(owner, state);
			return;
		}
		int open = name.LastIndexOf('[');
		if (open > 0 && name.EndsWith(']') && int.TryParse(name.AsSpan(open + 1, name.Length - open - 2), out int index)
			&& fields.TryGetValue(name[..open], out field) && field._isList)
		{
			if ((IList?)field._get(owner) is not { } list || index < 0 || index >= list.Count)
				throw new InvalidOperationException($"Editable list '{field.Name}' has no element {index}.");
			list[index] = field._codec.Read(state, name);
			return;
		}
		throw new KeyNotFoundException($"'{owner.GetType().FullName}' has no editable field '{name}'.");
	}

	private void Apply(Behaviour owner, FieldValue* state)
	{
		if (!_isList)
		{
			_set(owner, _codec.Read(state, Name));
			return;
		}
		if (state->Kind != ListKind || state->Integer < 0 || state->Integer > MaxListLength)
		{
			throw new InvalidOperationException($"Editable list '{Name}' has an incompatible type or size.");
		}
		int count = state->Integer;
		var current = (IList?)_get(owner);
		if (_type.IsArray)
		{
			if (current != null && current.Count == count) { return; }
			var resized = Array.CreateInstance(_type.GetElementType()!, count);
			for (int index = 0; index < count; index++) resized.SetValue(index < (current?.Count ?? 0) ? current![index] : _codec.Default, index);
			_set(owner, resized);
			return;
		}
		if (current == null) { current = (IList)Activator.CreateInstance(_type)!; _set(owner, current); }
		while (current.Count > count) current.RemoveAt(current.Count - 1);
		while (current.Count < count) current.Add(_codec.Default);
	}

	// How one value of a supported type crosses the boundary, alone or as a list element.
	private sealed class ValueCodec
	{
		internal readonly int Kind;
		internal readonly byte[]? Options;
		private readonly Type _type;
		private readonly Func<Entity, object?>? _resolve;

		private ValueCodec(int kind, Type type, string? options = null, Func<Entity, object?>? resolve = null)
		{
			Kind = kind;
			_type = type;
			Options = options == null ? null : Encoding.UTF8.GetBytes(options + '\0');
			_resolve = resolve;
		}

		internal static ValueCodec? For(Type type)
		{
			if (type == typeof(float)) return new(0, type);
			if (type == typeof(int)) return new(1, type);
			if (type == typeof(bool)) return new(2, type);
			if (type == typeof(string)) return new(3, type);
			if (type == typeof(Vector2)) return new(4, type);
			// Flags combine names, and an enum without names has nothing to choose from, so neither is a choice.
			if (type.IsEnum) return type.IsDefined(typeof(FlagsAttribute), false) || Enum.GetNames(type).Length == 0
				? null : new(5, type, string.Join('\n', Enum.GetNames(type)));
			if (type == typeof(Entity)) return new(7, type, "", entity => entity);
			// A Behaviour is required by its script's registered name, a native component by its SDK kind.
			if (typeof(Behaviour).IsAssignableFrom(type)) return new(7, type, type.FullName, Resolver(type, nameof(Entity.GetBehaviour)));
			if (typeof(Component).IsAssignableFrom(type) && !type.IsAbstract)
			{
				int kind = (int)typeof(ComponentType<>).MakeGenericType(type).GetField("Kind", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
				return new(7, type, "#" + kind.ToString(CultureInfo.InvariantCulture), Resolver(type, nameof(Entity.GetComponent)));
			}
			return null;
		}

		// Entity.GetBehaviour<T> or Entity.GetComponent<T>, compiled once per field type.
		private static Func<Entity, object?> Resolver(Type type, string method)
		{
			var entity = Expression.Parameter(typeof(Entity));
			var generic = typeof(Entity).GetMethods().Single(candidate => candidate.Name == method
				&& candidate.IsGenericMethodDefinition && candidate.GetParameters().Length == 0);
			var call = Expression.Call(entity, generic.MakeGenericMethod(type));
			return Expression.Lambda<Func<Entity, object?>>(Expression.Convert(call, typeof(object)), entity).Compile();
		}

		internal object? Default => Kind == 3 ? "" : Kind == 5 ? Enum.GetValues(_type).GetValue(0)
			: _type.IsValueType ? Activator.CreateInstance(_type) : null;

		internal void Send(string name, object? value, void* context, delegate* unmanaged[Cdecl]<void*, byte*, FieldValue*, int> receive)
		{
			var state = new FieldValue { Kind = Kind };
			switch (Kind)
			{
				case 0: state.Number = (float)value!; break;
				case 1: state.Integer = (int)value!; break;
				case 2: state.Integer = (bool)value! ? 1 : 0; break;
				case 4: var vector = (Vector2)value!; state.X = vector.X; state.Y = vector.Y; break;
				case 7: state.Handle = value switch { Entity entity => entity.Handle, Behaviour behaviour => behaviour.Entity.Handle, Component component => component.Entity.Handle, _ => 0 }; break;
			}
			string text = Kind == 3 ? (string?)value ?? ""
				: Kind == 5 ? Enum.GetName(_type, value!) ?? throw new InvalidOperationException($"Editable enum '{name}' holds the unnamed value {value}.")
				: "";
			Send(name, state, text, Options, context, receive);
		}

		internal static void Send(string name, FieldValue state, string text, byte[]? options, void* context,
			delegate* unmanaged[Cdecl]<void*, byte*, FieldValue*, int> receive)
		{
			if (text.Contains('\0')) { throw new InvalidOperationException($"Editable string '{name}' cannot contain null characters."); }
			fixed (byte* field = Encoding.UTF8.GetBytes(name + '\0'))
			fixed (byte* content = Encoding.UTF8.GetBytes(text + '\0'))
			fixed (byte* choices = options)
			{
				state.Text = content;
				state.Options = choices;
				NativeApi.CheckStatus(receive(context, field, &state));
			}
		}

		internal object? Read(FieldValue* state, string name)
		{
			if (state->Kind != Kind) { throw new InvalidOperationException($"Editable field '{name}' has an incompatible type."); }
			if (!float.IsFinite(state->Number) || !float.IsFinite(state->X) || !float.IsFinite(state->Y))
			{
				throw new InvalidOperationException($"Editable field '{name}' must contain finite values.");
			}
			string? text = Marshal.PtrToStringUTF8((nint)state->Text);
			return Kind switch
			{
				0 => state->Number, 1 => state->Integer, 2 => state->Integer != 0,
				3 => text ?? "",
				4 => new Vector2(state->X, state->Y),
				5 => Enum.TryParse(_type, text, false, out object? choice) && Enum.IsDefined(_type, choice!)
					? choice! : throw new InvalidOperationException($"Editable enum '{name}' has no option named '{text}'."),
				// A link to a destroyed entity, or to one without the required component, reads as none.
				7 => state->Handle == 0 ? Default : new Entity(state->Handle) is { IsValid: true } entity ? _resolve!(entity) : Default,
				_ => throw new InvalidOperationException("Unknown field kind.")
			};
		}
	}
}
