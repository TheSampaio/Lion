using Lion.Mcp.Engine;
using Lion.Mcp.Knowledge;
using Lion.Mcp.Play;
using Lion.Mcp.Protocol;

namespace Lion.Mcp;

/// <summary>Everything the tools share for the life of the server.</summary>
public sealed class LionContext : IDisposable
{
	readonly Lazy<ApiCatalog> _api;
	readonly Lazy<DocsIndex> _docs;

	public LionContext(ServerOptions options)
	{
		Workspace = new Workspace(options.Roots);
		Engine = new EngineInstall(options.Editor);
		Processes = new ChildProcesses();
		Editor = new EditorCommands(Engine, Processes);
		Components = new ComponentCatalog(Editor);
		Sessions = new SessionManager(Editor, Processes);
		_api = new Lazy<ApiCatalog>(() => File.Exists(Engine.ManagedSdk)
			? ApiCatalog.Load(Engine.ManagedSdk)
			: throw new ToolException($"The C# SDK is missing at {Engine.ManagedSdk}. Build Lion with the .NET 10 SDK installed."));
		_docs = new Lazy<DocsIndex>(() => new DocsIndex(Engine.RepositoryRoot));
	}

	public Workspace Workspace { get; }
	public EngineInstall Engine { get; }
	public ChildProcesses Processes { get; }
	public EditorCommands Editor { get; }
	public ComponentCatalog Components { get; }
	public SessionManager Sessions { get; }
	public ApiCatalog Api => _api.Value;
	public DocsIndex Docs => _docs.Value;

	/// <summary>A project folder, or the folder of a .lnproject file, inside the workspace.</summary>
	public string ResolveProject(string path)
	{
		string full = Workspace.Resolve(path);
		if (File.Exists(full) && full.EndsWith(".lnproject", StringComparison.OrdinalIgnoreCase))
			full = Path.GetDirectoryName(full)!;
		if (!Directory.Exists(full) || !Directory.EnumerateFiles(full, "*.lnproject").Any())
			throw new ToolException($"'{path}' is not a Lion project folder (no .lnproject inside).");
		return full;
	}

	public void Dispose()
	{
		Sessions.Dispose();
		Processes.Dispose();
	}
}
