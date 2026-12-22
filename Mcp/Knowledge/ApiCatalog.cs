using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Lion.Mcp.Knowledge;

/// <summary>
/// The public C# gameplay API, read from the Lion.Engine.dll and XML documentation packaged beside the
/// editor, so it always matches the SDK a game compiles against. Signatures are rendered as compact C#.
/// </summary>
public sealed partial class ApiCatalog
{
	public sealed record Member(string Name, string Signature, string Summary, string Remarks);
	public sealed record TypeEntry(string Name, string FullName, string Kind, string Summary, string Remarks, IReadOnlyList<Member> Members);

	public IReadOnlyList<TypeEntry> Types { get; }

	ApiCatalog(IReadOnlyList<TypeEntry> types) => Types = types;

	public static ApiCatalog Load(string assemblyPath)
	{
		var docs = LoadDocumentation(Path.ChangeExtension(assemblyPath, ".xml"));

		// A collectible context keeps the engine assembly out of the server's own, and reflection over it
		// runs none of its code.
		var context = new AssemblyLoadContext("lion-api", isCollectible: true);
		try
		{
			Assembly assembly = context.LoadFromAssemblyPath(assemblyPath);
			var types = assembly.GetExportedTypes()
				.Where(type => type.Namespace is not null && !type.Namespace.Contains(".Internal", StringComparison.Ordinal))
				.OrderBy(type => type.Name, StringComparer.Ordinal)
				.Select(type => Describe(type, docs))
				.ToList();
			return new ApiCatalog(types);
		}
		finally
		{
			context.Unload();
		}
	}

	static TypeEntry Describe(Type type, IReadOnlyDictionary<string, (string Summary, string Remarks)> docs)
	{
		var members = new List<Member>();
		const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

		if (type.IsEnum)
		{
			string values = string.Join(", ", Enum.GetNames(type).Zip(Enum.GetValuesAsUnderlyingType(type).Cast<object>(), (name, value) => $"{name}={value}"));
			members.Add(new Member("values", values, "", ""));
		}
		else if (!typeof(Delegate).IsAssignableFrom(type))
		{
			foreach (MemberInfo member in type.GetMembers(flags).OrderBy(Order).ThenBy(member => member.Name, StringComparer.Ordinal))
			{
				string? signature = Signature(type, member);
				if (signature is null)
					continue;
				(string summary, string remarks) = docs.GetValueOrDefault(DocumentationId(member));
				members.Add(new Member(member is ConstructorInfo ? WithoutArity(type.Name) : member.Name, signature, summary ?? "", remarks ?? ""));
			}
		}

		(string typeSummary, string typeRemarks) = docs.GetValueOrDefault("T:" + TypeId(type));
		return new TypeEntry(WithoutArity(type.Name), type.IsGenericType ? $"{type.Namespace}.{TypeName(type)}" : type.FullName ?? type.Name, Kind(type), typeSummary ?? "", typeRemarks ?? "", members);
	}

	static int Order(MemberInfo member) => member switch
	{
		FieldInfo => 0,
		ConstructorInfo => 1,
		PropertyInfo => 2,
		EventInfo => 3,
		_ => 4,
	};

	static string Kind(Type type)
	{
		if (type.IsEnum) return "enum";
		if (type.IsInterface) return "interface";
		if (typeof(Delegate).IsAssignableFrom(type)) return "delegate";
		if (type.IsValueType) return type.IsDefined(typeof(System.Runtime.CompilerServices.IsReadOnlyAttribute)) ? "readonly struct" : "struct";
		if (type.IsAbstract && type.IsSealed) return "static class";
		string kind = type.IsAbstract ? "abstract class" : type.IsSealed ? "sealed class" : "class";
		return type.BaseType is { } baseType && baseType != typeof(object) ? $"{kind} : {TypeName(baseType)}" : kind;
	}

	static bool Visible(MethodBase? method) => method is not null && (method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly);

	static string? Signature(Type owner, MemberInfo member)
	{
		switch (member)
		{
			case FieldInfo field when field.IsPublic || field.IsFamily:
				if (field.IsSpecialName) return null;
				string modifier = field.IsLiteral ? "const " : field.IsStatic ? (field.IsInitOnly ? "static readonly " : "static ") : field.IsInitOnly ? "readonly " : "";
				string value = field.IsLiteral ? $" = {field.GetRawConstantValue()}" : "";
				return $"{modifier}{TypeName(field.FieldType)} {field.Name}{value}";

			case PropertyInfo property:
				MethodInfo? getter = property.GetMethod, setter = property.SetMethod;
				if (!Visible(getter) && !Visible(setter)) return null;
				MethodInfo accessor = Visible(getter) ? getter! : setter!;
				string accessors = (Visible(getter) ? "get; " : "") + (Visible(setter) ? (IsInit(setter!) ? "init; " : "set; ") : "");
				string indexer = property.GetIndexParameters() is { Length: > 0 } index ? $"this[{Parameters(index)}]" : property.Name;
				return $"{Modifiers(accessor, owner)}{TypeName(property.PropertyType)} {indexer} {{ {accessors}}}";

			case EventInfo @event when Visible(@event.AddMethod):
				return $"{Modifiers(@event.AddMethod!, owner)}event {TypeName(@event.EventHandlerType!)} {@event.Name}";

			case ConstructorInfo constructor when Visible(constructor) && !constructor.IsStatic && !(owner.IsValueType && constructor.GetParameters().Length == 0):
				return $"{WithoutArity(owner.Name)}({Parameters(constructor.GetParameters())})";

			case MethodInfo method when Visible(method) && !method.IsSpecialName || method is { IsSpecialName: true } && method.Name.StartsWith("op_", StringComparison.Ordinal) && method.IsPublic:
				MethodInfo m = (MethodInfo)member;
				if (m.Name is "Equals" or "GetHashCode" or "ToString" or "Finalize" or "Deconstruct" or "<Clone>$" or "PrintMembers")
					return null;
				string generic = m.IsGenericMethodDefinition ? $"<{string.Join(", ", m.GetGenericArguments().Select(a => a.Name))}>" : "";
				string constraints = m.IsGenericMethodDefinition ? Constraints(m.GetGenericArguments()) : "";
				return $"{Modifiers(m, owner)}{TypeName(m.ReturnType)} {m.Name}{generic}({Parameters(m.GetParameters())}){constraints}";

			default:
				return null;
		}
	}

	static bool IsInit(MethodInfo setter) =>
		setter.ReturnParameter.GetRequiredCustomModifiers().Any(modifier => modifier.Name == "IsExternalInit");

	static string Modifiers(MethodInfo method, Type owner)
	{
		var text = new StringBuilder();
		if (method.IsFamily) text.Append("protected ");
		if (method.IsStatic && !(owner.IsAbstract && owner.IsSealed)) text.Append("static ");
		if (method.IsAbstract && !owner.IsInterface) text.Append("abstract ");
		else if (method.IsVirtual && !method.IsFinal && method.GetBaseDefinition() == method && !owner.IsInterface) text.Append("virtual ");
		else if (method.GetBaseDefinition() != method) text.Append("override ");
		return text.ToString();
	}

	static string Constraints(Type[] arguments)
	{
		var parts = arguments
			.Select(argument => (argument, constraints: argument.GetGenericParameterConstraints().Where(c => c != typeof(ValueType)).Select(TypeName).ToList(),
				attributes: argument.GenericParameterAttributes))
			.Select(item =>
			{
				var list = new List<string>();
				if (item.attributes.HasFlag(GenericParameterAttributes.NotNullableValueTypeConstraint)) list.Add("struct");
				else if (item.attributes.HasFlag(GenericParameterAttributes.ReferenceTypeConstraint)) list.Add("class");
				list.AddRange(item.constraints);
				if (item.attributes.HasFlag(GenericParameterAttributes.DefaultConstructorConstraint)
					&& !item.attributes.HasFlag(GenericParameterAttributes.NotNullableValueTypeConstraint)) list.Add("new()");
				return list.Count == 0 ? null : $" where {item.argument.Name} : {string.Join(", ", list)}";
			})
			.Where(part => part is not null);
		return string.Concat(parts);
	}

	static string Parameters(ParameterInfo[] parameters) => string.Join(", ", parameters.Select(parameter =>
	{
		Type type = parameter.ParameterType;
		string prefix = type.IsByRef ? (parameter.IsOut ? "out " : parameter.IsIn ? "in " : "ref ") : "";
		if (type.IsByRef) type = type.GetElementType()!;
		if (parameter.IsDefined(typeof(ParamArrayAttribute))) prefix = "params ";
		string defaultValue = parameter.HasDefaultValue
			? " = " + (parameter.DefaultValue switch { null => type.IsValueType && Nullable.GetUnderlyingType(type) is null ? "default" : "null", string s => $"\"{s}\"", bool b => b ? "true" : "false", float f => f.ToString(System.Globalization.CultureInfo.InvariantCulture) + "f", var other => Convert.ToString(other, System.Globalization.CultureInfo.InvariantCulture) })
			: "";
		return $"{prefix}{TypeName(type)} {parameter.Name}{defaultValue}";
	}));

	static readonly Dictionary<string, string> Aliases = new()
	{
		["System.Void"] = "void", ["System.Boolean"] = "bool", ["System.Byte"] = "byte", ["System.SByte"] = "sbyte",
		["System.Int16"] = "short", ["System.UInt16"] = "ushort", ["System.Int32"] = "int", ["System.UInt32"] = "uint",
		["System.Int64"] = "long", ["System.UInt64"] = "ulong", ["System.Single"] = "float", ["System.Double"] = "double",
		["System.String"] = "string", ["System.Object"] = "object", ["System.Char"] = "char", ["System.Decimal"] = "decimal",
	};

	static string TypeName(Type type)
	{
		if (type.IsByRef) return TypeName(type.GetElementType()!);
		if (type.IsArray) return TypeName(type.GetElementType()!) + "[" + new string(',', type.GetArrayRank() - 1) + "]";
		if (type.IsPointer) return TypeName(type.GetElementType()!) + "*";
		if (type.IsGenericParameter) return type.Name;
		if (Nullable.GetUnderlyingType(type) is { } underlying) return TypeName(underlying) + "?";
		if (type.FullName is { } full && Aliases.TryGetValue(full, out string? alias)) return alias;
		if (type.IsGenericType)
		{
			string name = WithoutArity(type.Name);
			return $"{name}<{string.Join(", ", type.GetGenericArguments().Select(TypeName))}>";
		}
		return type.Name;
	}

	// The documentation comment ID of a member, as the C# compiler writes it into the XML file.
	static string DocumentationId(MemberInfo member)
	{
		string owner = TypeId(member.DeclaringType!);
		return member switch
		{
			FieldInfo => $"F:{owner}.{member.Name}",
			PropertyInfo property => $"P:{owner}.{member.Name}" + (property.GetIndexParameters() is { Length: > 0 } index ? $"({string.Join(",", index.Select(p => ParameterId(p.ParameterType)))})" : ""),
			EventInfo => $"E:{owner}.{member.Name}",
			MethodBase method => $"M:{owner}.{(method is ConstructorInfo ? "#ctor" : method.Name)}"
				+ (method.IsGenericMethodDefinition ? $"``{method.GetGenericArguments().Length}" : "")
				+ (method.GetParameters() is { Length: > 0 } parameters ? $"({string.Join(",", parameters.Select(p => ParameterId(p.ParameterType)))})" : ""),
			_ => "",
		};
	}

	static string TypeId(Type type) => (type.FullName ?? type.Name).Replace('+', '.');

	static string ParameterId(Type type)
	{
		if (type.IsByRef) return ParameterId(type.GetElementType()!) + "@";
		if (type.IsArray) return ParameterId(type.GetElementType()!) + "[]";
		if (type.IsPointer) return ParameterId(type.GetElementType()!) + "*";
		if (type.IsGenericParameter) return (type.DeclaringMethod is null ? "`" : "``") + type.GenericParameterPosition;
		if (type.IsGenericType)
		{
			Type definition = type.GetGenericTypeDefinition();
			string name = (definition.FullName ?? definition.Name).Replace('+', '.');
			name = WithoutArity(name);
			return $"{name}{{{string.Join(",", type.GetGenericArguments().Select(ParameterId))}}}";
		}
		return TypeId(type);
	}

	// A type nested in a generic type is generic too, yet its own name carries no `N arity suffix.
	static string WithoutArity(string name)
	{
		int tick = name.IndexOf('`', StringComparison.Ordinal);
		return tick < 0 ? name : name[..tick];
	}

	[GeneratedRegex(@"\s+")]
	private static partial Regex Whitespace();

	static Dictionary<string, (string Summary, string Remarks)> LoadDocumentation(string path)
	{
		var docs = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
		if (!File.Exists(path))
			return docs;

		foreach (XElement member in XDocument.Load(path).Descendants("member"))
		{
			string? name = member.Attribute("name")?.Value;
			if (name is not null)
				docs[name] = (Flatten(member.Element("summary")), Flatten(member.Element("remarks")));
		}
		return docs;
	}

	// Documentation text with cross-references reduced to their names.
	static string Flatten(XElement? element)
	{
		if (element is null)
			return "";
		var text = new StringBuilder();
		foreach (XNode node in element.Nodes())
		{
			text.Append(node switch
			{
				XText value => value.Value,
				XElement { Name.LocalName: "see" or "seealso" } reference =>
					reference.Attribute("langword")?.Value ?? reference.Attribute("cref")?.Value.Split('.', ':').Last() ?? reference.Value,
				XElement { Name.LocalName: "paramref" or "typeparamref" } reference => reference.Attribute("name")?.Value ?? "",
				XElement other => Flatten(other),
				_ => "",
			});
		}
		return Whitespace().Replace(text.ToString(), " ").Trim();
	}
}
