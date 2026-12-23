using System.Text;
using System.Text.Json.Nodes;
using Lion.Mcp.Knowledge;
using Lion.Mcp.Protocol;

namespace Lion.Mcp.Tools;

/// <summary>Answers about the engine itself: its documentation, C# API and scene components.</summary>
public static class KnowledgeTools
{
	const int MaxAnswerChars = 14000;

	public static Tool Docs(LionContext context) => new(
		"lion_docs", "Search Lion documentation",
		"Search the engine guides (C# gameplay, physics, input, scenes, export, verification, game catalog). " +
		"Returns only the best-matching sections. Without a query, lists every guide and its headings.",
		"""{"type":"object","properties":{"query":{"type":"string","description":"Words to look for, e.g. 'trigger overlap destroy' or 'export windows'."}}}""",
		ReadOnly: true, Destructive: false,
		(args, _) =>
		{
			if (context.Docs.IsEmpty)
				return Task.FromResult(ToolResult.Text("No documentation is installed beside this editor; use lion_api."));
			string? query = args.String("query");
			return Task.FromResult(ToolResult.Text(string.IsNullOrWhiteSpace(query) ? context.Docs.Contents() : context.Docs.Search(query)));
		});

	public static Tool Api(LionContext context) => new(
		"lion_api", "Look up the Lion C# API",
		"C# API of Lion.Engine as compact signatures with summaries, plus native components' scene JSON (keys and defaults). " +
		"No query: every type in one line each. A type name (e.g. 'Entity', 'RigidBody2D'): its full member list and scene form. " +
		"Other text: members whose name contains it (e.g. 'Raycast', 'Audio'). 'components': every scene component.",
		"""{"type":"object","properties":{"query":{"type":"string","description":"Type name, member name fragment, or 'components'."}}}""",
		ReadOnly: true, Destructive: false,
		async (args, cancellation) =>
		{
			string query = args.String("query")?.Trim() ?? "";
			JsonObject components = await context.Components.LoadAsync(cancellation);
			return ToolResult.Text(Cap(Answer(context.Api, components, query)));
		});

	static string Answer(ApiCatalog api, JsonObject components, string query)
	{
		var text = new StringBuilder();

		if (query.Length == 0)
		{
			text.Append("Lion.Engine types (query one for members):\n");
			foreach (ApiCatalog.TypeEntry type in api.Types)
				text.Append($"{type.Name} ({type.Kind}){Summary(type.Summary)}\n");
			text.Append($"Scene components: {string.Join(", ", components.Select(entry => entry.Key))}");
			return text.ToString();
		}

		if (query.Equals("components", StringComparison.OrdinalIgnoreCase))
		{
			text.Append("Scene components as {\"type\":Name, ...fields} entries (defaults shown; omit a key to keep its default):\n");
			foreach (var (name, entry) in components)
				text.Append(ComponentCatalog.Describe(name, entry)).Append('\n');
			return text.ToString();
		}

		ApiCatalog.TypeEntry? exact = api.Types.FirstOrDefault(type =>
			type.Name.Equals(query, StringComparison.OrdinalIgnoreCase) || type.FullName.Equals(query, StringComparison.OrdinalIgnoreCase));
		string? component = components.Select(entry => entry.Key).FirstOrDefault(name => name.Equals(query, StringComparison.OrdinalIgnoreCase));

		if (exact is not null)
		{
			text.Append($"{exact.FullName} ({exact.Kind}){Summary(exact.Summary)}\n");
			if (exact.Remarks.Length > 0)
				text.Append("  ").Append(exact.Remarks).Append('\n');
			foreach (ApiCatalog.Member member in exact.Members)
				text.Append("  ").Append(member.Signature).Append(Summary(member.Summary)).Append('\n');
		}

		if (component is not null)
			text.Append("Scene JSON: ").Append(ComponentCatalog.Describe(component, components[component])).Append('\n');

		if (exact is not null || component is not null)
			return text.ToString();

		var types = api.Types.Where(type => type.Name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
		foreach (ApiCatalog.TypeEntry type in types)
			text.Append($"{type.Name} ({type.Kind}){Summary(type.Summary)}\n");

		var members = api.Types
			.SelectMany(type => type.Members.Select(member => (type, member)))
			.Where(item => item.member.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
			.Take(60)
			.ToList();
		foreach (var (type, member) in members)
		{
			text.Append($"{type.Name}: {member.Signature}{Summary(member.Summary)}\n");
			if (members.Count <= 3 && member.Remarks.Length > 0)
				text.Append("  ").Append(member.Remarks).Append('\n');
		}

		foreach (var (name, entry) in components.Where(entry => entry.Key.Contains(query, StringComparison.OrdinalIgnoreCase)))
			text.Append("Scene JSON: ").Append(ComponentCatalog.Describe(name, entry)).Append('\n');

		return text.Length > 0 ? text.ToString() : $"Nothing in the API is named like '{query}'. Call lion_api without a query for the type list.";
	}

	static string Summary(string summary) => summary.Length == 0 ? "" : " - " + summary;

	internal static string Cap(string text) =>
		text.Length <= MaxAnswerChars ? text.TrimEnd() : text[..MaxAnswerChars] + "\n[truncated: narrow the query]";
}
