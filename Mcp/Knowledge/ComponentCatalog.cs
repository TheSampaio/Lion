using System.Text;
using System.Text.Json.Nodes;
using Lion.Mcp.Engine;
using Lion.Mcp.Protocol;

namespace Lion.Mcp.Knowledge;

/// <summary>
/// The engine's native scene components, as the editor itself describes them: the keys and default values
/// a scene file stores for each, the components each requires, and the options of choice fields.
/// </summary>
public sealed class ComponentCatalog(EditorCommands editor)
{
	JsonObject? _components;

	public async Task<JsonObject> LoadAsync(CancellationToken cancellation)
	{
		if (_components is not null)
			return _components;

		ProcessOutput output = await editor.DescribeComponentsAsync(cancellation);
		string text = output.Output.Trim();
		int start = text.IndexOf("{\"", StringComparison.Ordinal);
		if (output.ExitCode != 0 || start < 0)
			throw new ToolException($"The editor could not describe its components: {BuildReport.Tail(output.Output, 3)}");

		_components = JsonNode.Parse(text[start..])?["components"] as JsonObject
			?? throw new ToolException("The editor's component description is malformed.");
		return _components;
	}

	/// <summary>One component's scene form, on one or two lines.</summary>
	public static string Describe(string name, JsonNode? entry)
	{
		var line = new StringBuilder().Append(name);
		if (entry?["requires"] is JsonArray required)
			line.Append(" (requires ").Append(string.Join(", ", required.Select(node => node!.GetValue<string>()))).Append(')');
		line.Append(": ").Append(CompactJson.Write(entry?["defaults"]));

		var choices = (entry?["fields"] as JsonArray ?? [])
			.Where(field => field?["options"] is JsonArray)
			.Select(field => $"{field!["name"]}=[{string.Join("|", field["options"]!.AsArray().Select(option => option!.GetValue<string>()))}]")
			.ToList();
		if (choices.Count > 0)
			line.Append("\n  choices ").Append(string.Join("; ", choices));
		return line.ToString();
	}
}
