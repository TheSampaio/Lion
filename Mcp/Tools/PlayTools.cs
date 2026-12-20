using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Lion.Mcp.Knowledge;
using Lion.Mcp.Play;
using Lion.Mcp.Protocol;

namespace Lion.Mcp.Tools;

/// <summary>Running a development player and playing it: input in, state, log and frames out.</summary>
public static class PlayTools
{
	static readonly TimeSpan QuickRequest = TimeSpan.FromSeconds(15);
	const string ObserveSchema = """
		{"type":"object","description":"What to report after the actions.","properties":{
		"entities":{"description":"true for all (max 50), or a filter.","oneOf":[{"type":"boolean"},{"type":"object","properties":{"name":{"type":"string","description":"Case-insensitive substring."},"component":{"type":"string","description":"Exact type, e.g. RigidBody2D or Game.Player."},"fields":{"type":"boolean","description":"Include live component and script field values."},"limit":{"type":"integer"}}}]},
		"screenshot":{"description":"true, or options.","oneOf":[{"type":"boolean"},{"type":"object","properties":{"scale":{"type":"number","description":"0.1-1, default 0.5."},"region":{"type":"array","items":{"type":"number"},"description":"[x0,y0,x1,y1] corners in game coordinates."},"save":{"type":"string","description":"Also write the PNG to this workspace path."}}}]},
		"log":{"type":"string","enum":["none","error","warning","info"],"description":"New log entries at or above this level since the last call. Default warning."}}}
		""";

	public static Tool Run(LionContext context) => new(
		"lion_run", "Run a game",
		"Compile and export a development player of the project, start it with test automation, and return a session id. " +
		"Replaces this project's previous session. The window opens without taking keyboard focus; input is injected, never typed.",
		"""{"type":"object","properties":{"project":{"type":"string"},"configuration":{"type":"string","enum":["Debug","Release"]},"observe":""" + ObserveSchema + """},"required":["project"]}""",
		ReadOnly: false, Destructive: false,
		async (args, cancellation) =>
		{
			string project = context.ResolveProject(args.RequireString("project"));
			string configuration = args.Choice("configuration", "Debug", "Release") ?? context.Engine.DefaultPlayConfiguration;
			if (context.Engine.EditorFor(configuration) is null)
				throw new ToolException($"No {configuration} engine build exists; development players need Debug or Release.");

			var (session, buildReport) = await context.Sessions.StartAsync(project, configuration, cancellation);
			if (session is null)
				return ToolResult.Failure(buildReport);

			var (hello, _) = await session.RequestAsync(new JsonObject { ["op"] = "wait", ["frames"] = 2 }, QuickRequest, cancellation);
			(hello, _) = await session.RequestAsync(new JsonObject { ["op"] = "hello" }, QuickRequest, cancellation);
			var text = new StringBuilder()
				.Append($"Session {session.Id}: {session.Title} ({configuration}) on {hello["scene"]}, {Size(hello)}, frame {hello["frame"]}.")
				.Append($"\nActions: {session.Keys.DescribeActions()}.");
			if (buildReport.Contains("warning", StringComparison.Ordinal))
				text.Append('\n').Append(buildReport);

			byte[]? image = await ObserveAsync(context, session, args.Node("observe") ?? new JsonObject(), text, cancellation);
			return Answer(text, image);
		});

	public static Tool Game(LionContext context) => new(
		"lion_game", "Play a running game",
		"Drive a running session: run the actions in order, then observe. Actions (objects, one verb each): " +
		"{\"press\":\"Left\"|[...]} hold keys/actions, {\"release\":...}, {\"releaseAll\":true}, " +
		"{\"tap\":\"Space\"} press for 2 frames then release, {\"hold\":\"Right\",\"seconds\":0.5}, {\"wait\":seconds}, {\"waitFrames\":n}, " +
		"{\"pointer\":[x,y]} move the pointer, {\"click\":[x,y],\"button\":0}. Keys are names (A, 0, F1, Up, Space, Enter, Escape, Shift, Mouse0) " +
		"or the project's input action names. Players run uncapped, often thousands of frames per second, so time things in seconds. " +
		"stop=true quits the game and ends the session.",
		"""{"type":"object","properties":{"session":{"type":"string","description":"Defaults to the latest."},"actions":{"type":"array","items":{"type":"object"}},"observe":""" + ObserveSchema + ""","stop":{"type":"boolean"}}}""",
		ReadOnly: false, Destructive: false,
		async (args, cancellation) =>
		{
			GameSession session = context.Sessions.Get(args.String("session"));

			if (args.Bool("stop", false))
			{
				string tail = Problems(session.ConsoleTail(200));
				int code = await context.Sessions.StopAsync(session, cancellation);
				return ToolResult.Text($"Stopped {session.Id} ({session.Title}), exit code {code}.{(tail.Length > 0 ? "\n" + tail : "")}");
			}

			if (session.HasExited)
			{
				string tail = session.ConsoleTail(40);
				int code = session.ExitCode;
				context.Sessions.Discard(session);
				return ToolResult.Failure($"{session.Title} has exited (code {code}); the session is closed.\n{tail}");
			}

			var text = new StringBuilder();
			long frame = 0;
			foreach (JsonNode? action in args.Array("actions") ?? [])
				frame = await PerformAsync(session, action as JsonObject ?? throw new ToolException("Each action must be an object."), cancellation);

			var (hello, _) = await session.RequestAsync(new JsonObject { ["op"] = "hello" }, QuickRequest, cancellation);
			text.Append($"{session.Id} frame {hello["frame"]}{(frame > 0 ? $" (actions ended at {frame})" : "")}, scene {hello["scene"]}{(hello["paused"]?.GetValue<bool>() == true ? ", paused" : "")}.");

			byte[]? image = await ObserveAsync(context, session, args.Node("observe") ?? new JsonObject(), text, cancellation);
			return Answer(text, image);
		});

	static async Task<long> PerformAsync(GameSession session, JsonObject action, CancellationToken cancellation)
	{
		JsonObject? Input(string? down, string? up, JsonNode? names)
		{
			var keys = new JsonArray();
			var buttons = new JsonArray();
			foreach (string name in Names(names))
			{
				var (mouse, code) = session.Keys.Resolve(name);
				(mouse ? buttons : keys).Add(code);
			}
			var request = new JsonObject { ["op"] = "input" };
			if (down is not null) { request[down] = keys; request["buttonsDown"] = buttons; }
			if (up is not null) { request[up] = keys; request["buttonsUp"] = buttons; }
			return request;
		}

		async Task<long> Send(JsonObject request, TimeSpan? timeout = null)
		{
			var (response, _) = await session.RequestAsync(request, timeout ?? QuickRequest, cancellation);
			return response["frame"]?.GetValue<long>() ?? 0;
		}

		Task<long> Wait(int frames, int milliseconds = 0) => Send(
			new JsonObject { ["op"] = "wait", ["frames"] = frames, ["ms"] = milliseconds },
			TimeSpan.FromSeconds(15 + frames / 20.0 + milliseconds / 1000.0));

		if (action["press"] is JsonNode press)
			return await Send(Input("down", null, press)!);
		if (action["release"] is JsonNode release)
			return await Send(Input(null, "up", release)!);
		if (action["releaseAll"] is not null)
			return await Send(new JsonObject { ["op"] = "input", ["releaseAll"] = true });
		if (action["tap"] is JsonNode tap)
		{
			await Send(Input("down", null, tap)!);
			await Wait(Math.Clamp(Int(action["frames"], 2), 1, 3600));
			await Send(Input(null, "up", tap)!);
			return await Wait(1);
		}
		if (action["hold"] is JsonNode hold)
		{
			await Send(Input("down", null, hold)!);
			await Wait(1, Milliseconds(action["seconds"] ?? JsonValue.Create(0.25)));
			await Send(Input(null, "up", hold)!);
			return await Wait(1);
		}
		if (action["wait"] is JsonNode wait)
			return await Wait(1, Milliseconds(wait));
		if (action["waitFrames"] is JsonNode waitFrames)
			return await Wait(Math.Clamp(Int(waitFrames, 1), 0, 36000));
		if (action["pointer"] is JsonArray pointer)
			return await Send(new JsonObject { ["op"] = "input", ["pointer"] = Point(pointer) });
		if (action["click"] is JsonArray click)
		{
			int button = Math.Clamp(Int(action["button"], 0), 0, 7);
			await Send(new JsonObject { ["op"] = "input", ["pointer"] = Point(click), ["buttonsDown"] = new JsonArray(button) });
			await Wait(2);
			await Send(new JsonObject { ["op"] = "input", ["buttonsUp"] = new JsonArray(button) });
			return await Wait(1);
		}
		throw new ToolException($"Unknown action {CompactJson.Write(action)}. Use press, release, releaseAll, tap, hold, wait, waitFrames, pointer or click.");
	}

	static int Milliseconds(JsonNode seconds) => (int)Math.Clamp(Number(seconds) * 1000.0, 0, 120000);

	static IEnumerable<string> Names(JsonNode? node) => node switch
	{
		JsonArray array => array.Select(item => item?.ToString() ?? ""),
		null => [],
		_ => [node.ToString()],
	};

	static JsonArray Point(JsonArray point) => point.Count == 2
		? new JsonArray(Number(point[0]), Number(point[1]))
		: throw new ToolException("A point is [x, y] in game coordinates.");

	static int Int(JsonNode? node, int fallback) => node is JsonValue value && value.TryGetValue(out double number) ? (int)number : fallback;
	static double Number(JsonNode? node) => node is JsonValue value && value.TryGetValue(out double number) ? number : throw new ToolException("Coordinates must be numbers.");

	static ToolResult Answer(StringBuilder text, byte[]? image)
	{
		ToolResult result = ToolResult.Text(text.ToString().TrimEnd());
		return image is null ? result : result.AddImage(image);
	}

	// Appends the requested observations to 'text' and returns the screenshot, if one was asked for.
	static async Task<byte[]?> ObserveAsync(LionContext context, GameSession session, JsonNode observe, StringBuilder text, CancellationToken cancellation)
	{
		byte[]? image = null;
		if (observe["entities"] is JsonNode entities && !(entities is JsonValue flag && flag.TryGetValue(out bool on) && !on))
		{
			JsonObject catalog = await context.Components.LoadAsync(cancellation);
			text.Append('\n').Append(await EntitiesAsync(session, entities as JsonObject ?? [], catalog, cancellation));
		}

		string level = observe["log"]?.GetValue<string>() ?? "warning";
		if (level != "none")
			text.Append(await LogAsync(session, level, cancellation));

		if (observe["screenshot"] is JsonNode screenshot && !(screenshot is JsonValue shot && shot.TryGetValue(out bool take) && !take))
		{
			var (png, description) = await CaptureAsync(context, session, screenshot as JsonObject ?? [], cancellation);
			text.Append('\n').Append(description);
			image = png;
		}

		if (session.HasExited)
			text.Append($"\nThe game exited (code {session.ExitCode}).");
		return image;
	}

	static async Task<string> EntitiesAsync(GameSession session, JsonObject filter, JsonObject catalog, CancellationToken cancellation)
	{
		var request = new JsonObject { ["op"] = "query", ["limit"] = Math.Clamp(Int(filter["limit"], 50), 1, 500), ["fields"] = filter["fields"]?.GetValue<bool>() ?? false };
		if (filter["name"]?.GetValue<string>() is { } name) request["name"] = name;
		if (filter["component"]?.GetValue<string>() is { } component) request["component"] = component;

		var (response, _) = await session.RequestAsync(request, QuickRequest, cancellation);
		var list = response["entities"]!.AsArray();
		long matched = response["matched"]!.GetValue<long>();
		var text = new StringBuilder($"entities {list.Count}/{matched}:");
		foreach (JsonNode? entity in list)
		{
			text.Append("\n").Append(entity!["name"]).Append(" #").Append(entity["id"]);
			if (entity["active"]?.GetValue<bool>() == false) text.Append(" (inactive)");
			if (entity["visible"]?.GetValue<bool>() == false) text.Append(" (hidden)");
			if (entity["parent"] is JsonNode parent) text.Append(" in ").Append(parent);
			text.Append(" @").Append(CompactJson.Write(entity["position"]));
			if (CompactJson.Write(entity["rotation"]) is var rotation && rotation != "0") text.Append(" rot ").Append(rotation);
			if (CompactJson.Write(entity["scale"]) is var scale && scale != "[1,1]") text.Append(" scale ").Append(scale);
			text.Append(" [").Append(string.Join(", ", entity["components"]!.AsArray().Select(c => c!.GetValue<string>()))).Append(']');
			if (entity["fields"] is JsonObject fields)
				foreach (var (type, values) in fields)
					if (values is JsonObject all && ProjectTools.Changed(all, catalog[type]?["defaults"] as JsonObject) is { Count: > 0 } changed)
						text.Append("\n  ").Append(type).Append(' ').Append(CompactJson.Write(changed));
		}
		return text.ToString();
	}

	static async Task<string> LogAsync(GameSession session, string level, CancellationToken cancellation)
	{
		var (response, _) = await session.RequestAsync(
			new JsonObject { ["op"] = "log", ["after"] = session.LogCursor, ["level"] = level, ["limit"] = 60 }, QuickRequest, cancellation);
		session.LogCursor = response["last"]!.GetValue<long>();
		var entries = response["entries"]!.AsArray();
		if (entries.Count == 0)
			return "";

		var text = new StringBuilder("\nlog:");
		string? previous = null;
		int repeats = 0;
		void Flush()
		{
			if (previous is not null)
				text.Append('\n').Append(previous).Append(repeats > 1 ? $" (x{repeats})" : "");
		}
		foreach (JsonNode? entry in entries)
		{
			string line = $"[{entry!["level"]}] {entry["message"]}";
			if (line == previous) { repeats++; continue; }
			Flush();
			previous = line;
			repeats = 1;
		}
		Flush();
		return text.ToString();
	}

	static async Task<(byte[] Png, string Description)> CaptureAsync(LionContext context, GameSession session, JsonObject options, CancellationToken cancellation)
	{
		var (response, payload) = await session.RequestAsync(new JsonObject { ["op"] = "capture" }, QuickRequest, cancellation);
		int width = response["width"]!.GetValue<int>(), height = response["height"]!.GetValue<int>();
		if (payload is null || payload.Length != width * height * 3)
			throw new ToolException("The capture arrived incomplete.");

		double scale = Math.Clamp(options["scale"] is JsonValue s && s.TryGetValue(out double value) ? value : 0.5, 0.1, 1.0);
		var crop = (X: 0, Y: 0, Width: width, Height: height);
		if (options["region"] is JsonArray { Count: 4 } region)
		{
			// Game coordinates (1280x720, centred, +Y up) to top-down window pixels.
			double ToX(JsonNode? x) => (Number(x) / 1280.0 + 0.5) * width;
			double ToY(JsonNode? y) => (0.5 - Number(y) / 720.0) * height;
			int left = (int)Math.Clamp(Math.Min(ToX(region[0]), ToX(region[2])), 0, width - 1);
			int right = (int)Math.Clamp(Math.Max(ToX(region[0]), ToX(region[2])), left + 1, width);
			int top = (int)Math.Clamp(Math.Min(ToY(region[1]), ToY(region[3])), 0, height - 1);
			int bottom = (int)Math.Clamp(Math.Max(ToY(region[1]), ToY(region[3])), top + 1, height);
			crop = (left, top, right - left, bottom - top);
		}

		var (pixels, outWidth, outHeight) = Png.Prepare(payload, width, height, crop, scale);
		byte[] png = Png.Encode(pixels, outWidth, outHeight);
		string description = $"screenshot {outWidth}x{outHeight} of {crop.Width}x{crop.Height} at frame {response["frame"]}";

		if (options["save"]?.GetValue<string>() is { } save)
		{
			string file = context.Workspace.Resolve(save);
			if (!file.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
				throw new ToolException("A screenshot is saved as a .png file.");
			Directory.CreateDirectory(Path.GetDirectoryName(file)!);
			await File.WriteAllBytesAsync(file, png, cancellation);
			description += $", saved to {context.Workspace.Display(file)}";
		}
		return (png, description);
	}

	static string Size(JsonObject hello) =>
		string.Create(CultureInfo.InvariantCulture, $"{hello["width"]!.GetValue<double>():0}x{hello["height"]!.GetValue<double>():0}");

	// Lines worth showing when a game stops: what it complained about.
	static string Problems(string console) => string.Join('\n', console.Split('\n')
		.Where(line => line.Contains("error", StringComparison.OrdinalIgnoreCase) || line.Contains("exception", StringComparison.OrdinalIgnoreCase))
		.TakeLast(10));
}
