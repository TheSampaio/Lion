using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Lion.Mcp.Engine;
using Lion.Mcp.Knowledge;
using Lion.Mcp.Play;
using Lion.Mcp.Protocol;

namespace Lion.Mcp.Tools;

/// <summary>Creating, compiling, reading and exporting projects.</summary>
public static class ProjectTools
{
	static readonly string[] AssetExtensions = [".lnscene", ".lnassembly", ".lninput", ".lnproject"];

	public static Tool Create(LionContext context) => new(
		"lion_project_create", "Create a Lion project",
		"Scaffold a new project folder <location>/<name> exactly as the editor does. Template 'csharp' (default) adds a " +
		"starter Main behaviour that moves a square with the arrow keys, its scene and a 1x1 white texture; 'empty' adds nothing.",
		"""{"type":"object","properties":{"location":{"type":"string","description":"Existing parent folder inside the workspace."},"name":{"type":"string","description":"Project name: letters, digits, spaces, - and _."},"template":{"type":"string","enum":["csharp","empty"]}},"required":["location","name"]}""",
		ReadOnly: false, Destructive: false,
		async (args, cancellation) =>
		{
			string location = context.Workspace.Resolve(args.RequireString("location"));
			string name = args.RequireString("name");
			string template = args.Choice("template", "csharp", "empty") ?? "csharp";
			Directory.CreateDirectory(location);

			ProcessOutput output = await context.Editor.CreateProjectAsync(location, name, cancellation);
			if (output.ExitCode != 0)
				return ToolResult.Failure(BuildReport.Tail(output.Output, 3));

			string project = Path.Combine(location, name);
			var files = new List<string> { $"{name}.lnproject", "Assets/Scenes/Main.lnscene", "Assets/Config/Input.lninput" };
			if (template == "csharp")
			{
				WriteStarter(project);
				files.AddRange(["Assets/Scripts/Main.cs", "Assets/Art/Pixel.png"]);
			}

			return ToolResult.Text($"Created {context.Workspace.Display(project)}: {string.Join(", ", files)}. " +
				"Input actions: player_up/down/left/right (WASD, arrows), player_launch (Space), player_reset (R). " +
				"Next: lion_build, then lion_run.");
		});

	static void WriteStarter(string project)
	{
		Directory.CreateDirectory(Path.Combine(project, "Assets", "Scripts"));
		Directory.CreateDirectory(Path.Combine(project, "Assets", "Art"));
		File.WriteAllText(Path.Combine(project, "Assets", "Scripts", "Main.cs"), StarterScript);
		File.WriteAllText(Path.Combine(project, "Assets", "Scenes", "Main.lnscene"), StarterScene);
		File.WriteAllBytes(Path.Combine(project, "Assets", "Art", "Pixel.png"), Png.Encode([255, 255, 255], 1, 1));
	}

	const string StarterScene = """
		{
		  "gravity": [0, 0],
		  "entities": [
		    { "name": "Camera", "components": [{ "type": "Camera2D" }] },
		    { "name": "Game", "components": [{ "type": "Game.Main", "Speed": 360 }] }
		  ]
		}

		""";

	const string StarterScript = """
		using System.Numerics;
		using Lion.Engine;

		namespace Game;

		/// <summary>The game's entry behaviour: it builds a square and moves it with the project's actions.</summary>
		public sealed class Main : Behaviour
		{
			[Editable] public float Speed = 360;

			Transform? _player;
			InputAction _left, _right, _up, _down;

			public override void OnAwake()
			{
				_left = Input.Action("player_left");
				_right = Input.Action("player_right");
				_up = Input.Action("player_up");
				_down = Input.Action("player_down");

				Entity player = Entity.Scene.CreateEntity("Player");
				player.AddComponent<SpriteRenderer>(sprite =>
				{
					sprite.Texture = TextureAsset.FromPath("Art/Pixel.png");
					sprite.SetRegion(Vector2.Zero, Vector2.One, new Vector2(64, 64));
					sprite.SetColor(new Vector3(1.0f, 0.6f, 0.2f));
				});
				_player = player.Transform;
			}

			public override void OnUpdate(float deltaTime)
			{
				if (_player is null)
					return;
				var direction = new Vector2(_right.Strength - _left.Strength, _up.Strength - _down.Strength);
				_player.Position += direction * Speed * deltaTime;
			}
		}

		""";

	public static Tool Build(LionContext context) => new(
		"lion_build", "Compile a Lion project",
		"Compile the project's C# scripts (and native module, if any) the way the editor's Compile does. " +
		"Returns only distinct errors and warnings as path:line:column CODE message.",
		"""{"type":"object","properties":{"project":{"type":"string","description":"Project folder or .lnproject file."},"configuration":{"type":"string","enum":["Debug","Release"]}},"required":["project"]}""",
		ReadOnly: false, Destructive: false,
		async (args, cancellation) =>
		{
			string project = context.ResolveProject(args.RequireString("project"));
			string configuration = args.Choice("configuration", "Debug", "Release") ?? context.Engine.DefaultPlayConfiguration;
			ProcessOutput output = await context.Editor.CompileAsync(project, configuration, cancellation);
			if (output.TimedOut)
				return ToolResult.Failure("The build timed out after 10 minutes.\n" + BuildReport.Tail(output.Output, 15));

			bool succeeded = output.ExitCode == 0;
			string report = $"{BuildReport.Summarize(output.Output, project, succeeded)} {configuration}, {output.Elapsed.TotalSeconds:0.0} s.";
			return succeeded ? ToolResult.Text(report) : ToolResult.Failure(report);
		});

	public static Tool Scene(LionContext context) => new(
		"lion_scene", "Outline or unseal a scene",
		"Outline a .lnscene/.lnassembly as an entity tree, showing transforms and only the component fields that differ " +
		"from their defaults. Reads sealed files. unseal=true rewrites a sealed file as plain JSON so it can be edited " +
		"(the engine loads both; the editor seals it again on save). raw=true returns the full JSON instead.",
		"""{"type":"object","properties":{"path":{"type":"string"},"unseal":{"type":"boolean"},"raw":{"type":"boolean"}},"required":["path"]}""",
		ReadOnly: false, Destructive: false,
		async (args, cancellation) =>
		{
			string file = context.Workspace.Resolve(args.RequireString("path"));
			if (!File.Exists(file) || !AssetExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
				throw new ToolException($"'{args.String("path")}' is not an existing {string.Join("/", AssetExtensions)} file.");
			if (new FileInfo(file).Length > 16 << 20)
				throw new ToolException("The file is larger than 16 MB.");

			string raw = await File.ReadAllTextAsync(file, cancellation);
			bool sealedFile = !raw.TrimStart().StartsWith('{');
			string text = sealedFile ? await context.Editor.ReadAssetTextAsync(file, cancellation) : raw;
			JsonNode document = JsonNode.Parse(text) ?? throw new ToolException("The file holds no JSON.");

			string note = "";
			if (sealedFile && args.Bool("unseal", false))
			{
				await File.WriteAllTextAsync(file, document.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n", cancellation);
				note = " Unsealed in place.";
			}

			if (args.Bool("raw", false) || Path.GetExtension(file) is ".lninput" or ".lnproject")
				return ToolResult.Text(KnowledgeTools.Cap($"{context.Workspace.Display(file)}{(sealedFile ? " (sealed)" : "")}:{note}\n{CompactJson.Write(document)}"));

			JsonObject components = await context.Components.LoadAsync(cancellation);
			return ToolResult.Text(KnowledgeTools.Cap(Outline(context.Workspace.Display(file), sealedFile, document, components) + note));
		});

	static string Outline(string name, bool sealedFile, JsonNode document, JsonObject catalog)
	{
		JsonArray entities = document["entities"] as JsonArray ?? (document["entities"] is null && document["components"] is not null ? [document.DeepClone()] : []);
		var text = new StringBuilder($"{name}{(sealedFile ? " (sealed)" : "")}: {entities.Count} entities");
		if (document["gravity"] is JsonArray gravity)
			text.Append(", gravity ").Append(CompactJson.Write(gravity));
		if (document["assembly"] is JsonNode assembly)
			text.Append(", assembly ").Append(CompactJson.Write(assembly));

		var depth = new int[entities.Count];
		for (int index = 0; index < entities.Count; index++)
		{
			JsonNode? entity = entities[index];
			int parent = entity?["parent"]?.GetValue<int>() ?? -1;
			depth[index] = parent >= 0 && parent < index ? depth[parent] + 1 : 0;

			// A linked Assembly instance stores only its source and placement; the rest comes from the Assembly.
			string label = entity?["name"]?.GetValue<string>() ?? (entity?["assembly"] is JsonNode source ? $"<assembly {source.GetValue<string>()}>" : "?");
			text.Append('\n').Append(new string(' ', depth[index] * 2)).Append("- ").Append(label);
			if (entity?["enabled"]?.GetValue<bool>() == false) text.Append(" (disabled)");
			if (entity?["visible"]?.GetValue<bool>() == false) text.Append(" (hidden)");
			if (entity?["folder"]?.GetValue<bool>() == true) text.Append(" (folder)");
			text.Append(Transform(entity?["transform"] ?? entity?["placement"]));

			var parts = new List<string>();
			foreach (JsonNode? component in entity?["components"] as JsonArray ?? [])
			{
				if (component is not JsonObject fields)
					continue;
				string type = fields["type"]?.GetValue<string>() ?? "?";
				JsonObject changed = Changed(fields, catalog[type]?["defaults"] as JsonObject);
				parts.Add(changed.Count == 0 ? type : type + CompactJson.Write(changed));
			}
			if (parts.Count > 0)
				text.Append(" [").Append(string.Join(", ", parts)).Append(']');
		}
		return text.ToString();
	}

	/// <summary>The fields of a component that differ from its defaults; a script's, with none known, all.</summary>
	internal static JsonObject Changed(JsonObject fields, JsonObject? defaults)
	{
		var changed = new JsonObject();
		foreach (var (key, value) in fields)
		{
			if (key == "type")
				continue;
			if (defaults is not null && defaults[key] is { } fallback && CompactJson.Write(fallback) == CompactJson.Write(value))
				continue;
			changed[key] = value?.DeepClone();
		}
		return changed;
	}

	static string Transform(JsonNode? transform)
	{
		if (transform is null)
			return "";
		var text = new StringBuilder();
		if (transform["position"] is JsonArray position && CompactJson.Write(position) is var p && p != "[0,0]")
			text.Append(" @").Append(p);
		if (transform["rotation"] is JsonNode rotation && CompactJson.Write(rotation) is var r && r != "0")
			text.Append(" rot ").Append(r);
		if (transform["scale"] is JsonArray scale && CompactJson.Write(scale) is var s && s != "[1,1]")
			text.Append(" scale ").Append(s);
		return text.ToString();
	}

	public static Tool Export(LionContext context) => new(
		"lion_export", "Export a Windows game",
		"Package the project as a Shipping Windows player in <destination>/<project name> (sealed assets, app-local .NET). " +
		"The destination must be outside the project; an existing export there is never overwritten.",
		"""{"type":"object","properties":{"project":{"type":"string"},"destination":{"type":"string","description":"Folder inside the workspace, outside the project."}},"required":["project","destination"]}""",
		ReadOnly: false, Destructive: false,
		async (args, cancellation) =>
		{
			string project = context.ResolveProject(args.RequireString("project"));
			string destination = context.Workspace.Resolve(args.RequireString("destination"));
			ProcessOutput output = await context.Editor.ExportAsync(project, destination, "Shipping", cancellation);
			string report = $"{BuildReport.Summarize(output.Output, project, output.ExitCode == 0)}\n{BuildReport.Tail(output.Output, 1)}";
			return output.ExitCode == 0 ? ToolResult.Text(report) : ToolResult.Failure(report);
		});
}
