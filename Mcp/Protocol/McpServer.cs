using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Lion.Mcp.Protocol;

/// <summary>
/// The Model Context Protocol over stdio: newline-delimited JSON-RPC 2.0 messages, served one at a time.
/// Only the tools capability is offered; every engine operation is a tool.
/// </summary>
/// <remarks>
/// Requests are handled sequentially. A game session is a single-threaded conversation with a running
/// player, and serialising calls keeps two tools from interleaving their requests on its pipe.
/// </remarks>
public sealed class McpServer(IReadOnlyList<Tool> tools, Stream input, Stream output, string instructions)
{
	static readonly string[] SupportedVersions = ["2025-11-25", "2025-06-18", "2025-03-26", "2024-11-05"];

	readonly Dictionary<string, Tool> _tools = tools.ToDictionary(tool => tool.Name);
	readonly UTF8Encoding _utf8 = new(encoderShouldEmitUTF8Identifier: false);

	public async Task RunAsync(CancellationToken cancellation)
	{
		using var reader = new StreamReader(input, _utf8);

		while (await reader.ReadLineAsync(cancellation) is { } line)
		{
			if (string.IsNullOrWhiteSpace(line))
				continue;

			JsonNode? message;
			try
			{
				message = JsonNode.Parse(line);
			}
			catch (JsonException)
			{
				await SendAsync(Error(null, -32700, "Parse error"));
				continue;
			}

			if (message is JsonArray batch)
			{
				var replies = new JsonArray();
				foreach (JsonNode? item in batch)
					if (await HandleAsync(item as JsonObject, cancellation) is { } reply)
						replies.Add(reply);
				if (replies.Count > 0)
					await SendAsync(replies);
			}
			else if (await HandleAsync(message as JsonObject, cancellation) is { } reply)
				await SendAsync(reply);
		}
	}

	async Task<JsonObject?> HandleAsync(JsonObject? message, CancellationToken cancellation)
	{
		if (message is null)
			return Error(null, -32600, "Invalid request");

		JsonNode? id = message["id"]?.DeepClone();
		string? method = message["method"]?.GetValue<string>();

		// Responses to requests this server never sends, and notifications, need no answer.
		if (method is null || id is null)
			return null;

		JsonObject parameters = message["params"] as JsonObject ?? [];

		try
		{
			return method switch
			{
				"initialize" => Result(id, Initialize(parameters)),
				"ping" => Result(id, []),
				"tools/list" => Result(id, new JsonObject { ["tools"] = new JsonArray(_tools.Values.Select(tool => (JsonNode)tool.Describe()).ToArray()) }),
				"tools/call" => Result(id, await CallAsync(parameters, cancellation)),
				_ => Error(id, -32601, $"Method not found: {method}"),
			};
		}
		catch (ProtocolException exception)
		{
			return Error(id, exception.Code, exception.Message);
		}
	}

	JsonObject Initialize(JsonObject parameters)
	{
		string? requested = parameters["protocolVersion"]?.GetValue<string>();
		string version = requested is not null && SupportedVersions.Contains(requested) ? requested : SupportedVersions[0];
		string serverVersion = typeof(McpServer).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "1.0.0";

		return new JsonObject
		{
			["protocolVersion"] = version,
			["capabilities"] = new JsonObject { ["tools"] = new JsonObject { ["listChanged"] = false } },
			["serverInfo"] = new JsonObject { ["name"] = "lion", ["title"] = "Lion Engine", ["version"] = serverVersion.Split('+')[0] },
			["instructions"] = instructions,
		};
	}

	async Task<JsonObject> CallAsync(JsonObject parameters, CancellationToken cancellation)
	{
		string name = parameters["name"]?.GetValue<string>() ?? throw new ProtocolException(-32602, "tools/call needs a name.");
		if (!_tools.TryGetValue(name, out Tool? tool))
			throw new ProtocolException(-32602, $"Unknown tool: {name}");

		var arguments = new ToolArguments(parameters["arguments"] as JsonObject ?? []);
		ToolResult result;
		try
		{
			result = await tool.Run(arguments, cancellation);
		}
		catch (ToolException exception)
		{
			result = ToolResult.Failure(exception.Message);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			Console.Error.WriteLine($"lion-mcp: {name} failed: {exception}");
			result = ToolResult.Failure($"{name} failed unexpectedly: {exception.Message}");
		}

		return result.ToJson();
	}

	async Task SendAsync(JsonNode message)
	{
		byte[] bytes = _utf8.GetBytes(message.ToJsonString() + "\n");
		await output.WriteAsync(bytes);
		await output.FlushAsync();
	}

	static JsonObject Result(JsonNode id, JsonObject result) =>
		new() { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = result };

	static JsonObject Error(JsonNode? id, int code, string message) =>
		new() { ["jsonrpc"] = "2.0", ["id"] = id, ["error"] = new JsonObject { ["code"] = code, ["message"] = message } };
}

sealed class ProtocolException(int code, string message) : Exception(message)
{
	public int Code { get; } = code;
}
