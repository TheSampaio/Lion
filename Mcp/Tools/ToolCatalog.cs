using Lion.Mcp.Protocol;
using Lion.Mcp.Tools;

namespace Lion.Mcp;

/// <summary>
/// The tools this server offers. Few and broad on purpose: every tool's description is in the model's
/// context on every turn, so one tool that batches actions and observations beats five that each do one.
/// </summary>
public static class ToolCatalog
{
	public static IReadOnlyList<Tool> Create(LionContext context) =>
	[
		KnowledgeTools.Docs(context),
		KnowledgeTools.Api(context),
		ProjectTools.Create(context),
		ProjectTools.Build(context),
		ProjectTools.Scene(context),
		PlayTools.Run(context),
		PlayTools.Game(context),
		ProjectTools.Export(context),
	];
}
