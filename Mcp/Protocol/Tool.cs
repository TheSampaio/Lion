using System.Text.Json.Nodes;

namespace Lion.Mcp.Protocol;

/// <summary>One callable tool: its contract as clients see it, and the code that serves it.</summary>
/// <param name="ReadOnly">Never changes files or processes; clients may approve it more freely.</param>
/// <param name="Destructive">May overwrite or delete something the user made.</param>
public sealed record Tool(
	string Name,
	string Title,
	string Description,
	string InputSchema,
	bool ReadOnly,
	bool Destructive,
	Func<ToolArguments, CancellationToken, Task<ToolResult>> Run)
{
	public JsonObject Describe() => new()
	{
		["name"] = Name,
		["title"] = Title,
		["description"] = Description,
		["inputSchema"] = JsonNode.Parse(InputSchema),
		["annotations"] = new JsonObject
		{
			["title"] = Title,
			["readOnlyHint"] = ReadOnly,
			["destructiveHint"] = Destructive,
			["idempotentHint"] = ReadOnly,
			["openWorldHint"] = false,
		},
	};
}

/// <summary>A failure to report to the agent as the tool's answer, not as a protocol error.</summary>
public sealed class ToolException(string message) : Exception(message);

/// <summary>Typed access to a call's arguments, rejecting malformed values with a readable message.</summary>
public sealed class ToolArguments(JsonObject values)
{
	public JsonObject Values { get; } = values;

	public string RequireString(string name) =>
		String(name) is { Length: > 0 } value ? value : throw new ToolException($"'{name}' is required.");

	public string? String(string name) => Values[name] switch
	{
		null => null,
		JsonValue value when value.TryGetValue(out string? text) => text,
		_ => throw new ToolException($"'{name}' must be a string."),
	};

	public bool Bool(string name, bool fallback) => Values[name] switch
	{
		null => fallback,
		JsonValue value when value.TryGetValue(out bool flag) => flag,
		_ => throw new ToolException($"'{name}' must be true or false."),
	};

	public double Number(string name, double fallback) => Values[name] switch
	{
		null => fallback,
		JsonValue value when value.TryGetValue(out double number) => number,
		_ => throw new ToolException($"'{name}' must be a number."),
	};

	public JsonArray? Array(string name) => Values[name] switch
	{
		null => null,
		JsonArray array => array,
		_ => throw new ToolException($"'{name}' must be an array."),
	};

	public JsonNode? Node(string name) => Values[name];

	public string? Choice(string name, params string[] options)
	{
		string? value = String(name);
		if (value is not null && !options.Contains(value, StringComparer.OrdinalIgnoreCase))
			throw new ToolException($"'{name}' must be one of: {string.Join(", ", options)}.");
		return value is null ? null : options.First(option => option.Equals(value, StringComparison.OrdinalIgnoreCase));
	}
}

/// <summary>What a tool answers: text, optionally images, and whether it failed.</summary>
public sealed class ToolResult
{
	readonly JsonArray _content = [];

	public bool IsError { get; private init; }

	public static ToolResult Text(string text) => new ToolResult().AddText(text);

	public static ToolResult Failure(string text)
	{
		var result = new ToolResult { IsError = true };
		return result.AddText(text);
	}

	public ToolResult AddText(string text)
	{
		_content.Add(new JsonObject { ["type"] = "text", ["text"] = text });
		return this;
	}

	public ToolResult AddImage(byte[] png)
	{
		_content.Add(new JsonObject { ["type"] = "image", ["data"] = Convert.ToBase64String(png), ["mimeType"] = "image/png" });
		return this;
	}

	public JsonObject ToJson()
	{
		var json = new JsonObject { ["content"] = _content.DeepClone() };
		if (IsError)
			json["isError"] = true;
		return json;
	}
}
