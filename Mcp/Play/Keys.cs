using System.Text.Json.Nodes;

namespace Lion.Mcp.Play;

/// <summary>
/// Key names an agent can hold, as Lion's KeyCode spells them, mapped to the GLFW codes the engine reads.
/// A project's input actions resolve to their first keyboard or mouse binding, so an agent can press
/// "Jump" without knowing which key the designer chose.
/// </summary>
public sealed class Keys
{
	static readonly Dictionary<string, int> Named = BuildNames();

	readonly Dictionary<string, (bool Mouse, int Code)> _actions = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Reads the project's action map; a map that cannot be read leaves only key names.</summary>
	public Keys(string? inputMapJson)
	{
		if (inputMapJson is null)
			return;
		try
		{
			foreach (JsonNode? action in JsonNode.Parse(inputMapJson)?["actions"]?.AsArray() ?? [])
			{
				string? name = action?["name"]?.GetValue<string>();
				JsonNode? binding = action?["bindings"]?.AsArray().FirstOrDefault(b => b?["device"]?.GetValue<string>() is "keyboard" or "mouse_button");
				if (name is not null && binding is not null)
					_actions[name] = (binding["device"]!.GetValue<string>() == "mouse_button", binding["code"]!.GetValue<int>());
			}
		}
		catch (Exception exception) when (exception is System.Text.Json.JsonException or InvalidOperationException)
		{
			_actions.Clear();
		}
	}

	/// <summary>"Confirm=Enter, Pause=P" — the actions an agent can press by name.</summary>
	public string DescribeActions() => _actions.Count == 0 ? "none" :
		string.Join(", ", _actions.Select(action => $"{action.Key}={(action.Value.Mouse ? "Mouse" + action.Value.Code : NameOf(action.Value.Code))}"));

	/// <summary>A key, mouse button or action; numbers pass through as raw GLFW key codes.</summary>
	public (bool Mouse, int Code) Resolve(string name)
	{
		if (Named.TryGetValue(name, out int code))
			return (false, code);
		if (_actions.TryGetValue(name, out var action))
			return action;
		if (name.StartsWith("Mouse", StringComparison.OrdinalIgnoreCase) && int.TryParse(name.AsSpan(5), out int button) && button is >= 0 and < 8)
			return (true, button);
		if (int.TryParse(name, out int raw) && raw > 9)
			return (false, raw);
		throw new Protocol.ToolException($"Unknown key or action '{name}'. Keys: A-Z, 0-9, F1-F12, Up, Down, Left, Right, Space, Enter, Escape, Tab, Backspace, Shift, Control, Alt, Mouse0-2. Actions: {DescribeActions()}.");
	}

	static string NameOf(int code) => Named.FirstOrDefault(entry => entry.Value == code).Key ?? code.ToString(System.Globalization.CultureInfo.InvariantCulture);

	static Dictionary<string, int> BuildNames()
	{
		var names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		for (char letter = 'A'; letter <= 'Z'; letter++)
			names[letter.ToString()] = letter;
		for (int digit = 0; digit <= 9; digit++)
		{
			names[digit.ToString(System.Globalization.CultureInfo.InvariantCulture)] = 48 + digit;
			names[$"Alpha{digit}"] = 48 + digit;
			names[$"Num{digit}"] = 320 + digit;
		}
		for (int key = 1; key <= 12; key++)
			names[$"F{key}"] = 289 + key;

		(string, int)[] others =
		[
			("Space", 32), ("Apostrophe", 39), ("Comma", 44), ("Minus", 45), ("Period", 46), ("Slash", 47),
			("Semicolon", 59), ("Equal", 61), ("LeftBracket", 91), ("Backslash", 92), ("RightBracket", 93), ("GraveAccent", 96),
			("Escape", 256), ("Enter", 257), ("Return", 257), ("Tab", 258), ("Backspace", 259), ("Insert", 260), ("Delete", 261),
			("Right", 262), ("Left", 263), ("Down", 264), ("Up", 265), ("PageUp", 266), ("PageDown", 267), ("Home", 268), ("End", 269),
			("CapsLock", 280), ("ScrollLock", 281), ("NumLock", 282), ("Pause", 284),
			("Shift", 340), ("Control", 341), ("Ctrl", 341), ("Alt", 342), ("Super", 343),
			("RightShift", 344), ("RightControl", 345), ("RightAlt", 346), ("Menu", 348),
			("NumDecimal", 330), ("NumDivide", 331), ("NumMultiply", 332), ("NumSubtract", 333), ("NumAdd", 334), ("NumEnter", 335),
		];
		foreach ((string name, int code) in others)
			names[name] = code;
		return names;
	}
}
