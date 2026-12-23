using Lion.Mcp.Protocol;

namespace Lion.Mcp.Engine;

/// <summary>The editor's command-line services, the single place each engine rule is applied.</summary>
public sealed class EditorCommands(EngineInstall engine, ChildProcesses processes)
{
	static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes(10);
	static readonly TimeSpan QuickTimeout = TimeSpan.FromSeconds(60);

	public EngineInstall Engine { get; } = engine;

	public Task<ProcessOutput> CompileAsync(string project, string configuration, CancellationToken cancellation)
	{
		string editor = Engine.EditorFor(configuration)
			?? throw new ToolException($"No {configuration} editor is built. Build Lion in {configuration} first.");
		return processes.RunAsync(editor, ["--compile-project", project], project, BuildTimeout, cancellation);
	}

	public Task<ProcessOutput> ExportAsync(string project, string destination, string configuration, CancellationToken cancellation)
	{
		List<string> arguments = ["--export-windows", project, destination];
		if (configuration != "Shipping")
			arguments.Add(configuration);
		return processes.RunAsync(Engine.Editor, arguments, project, BuildTimeout, cancellation);
	}

	public Task<ProcessOutput> CreateProjectAsync(string location, string name, CancellationToken cancellation) =>
		processes.RunAsync(Engine.Editor, ["--create-project", location, name], location, QuickTimeout, cancellation);

	public Task<ProcessOutput> DescribeComponentsAsync(CancellationToken cancellation) =>
		processes.RunAsync(Engine.Editor, ["--describe-components"], Engine.ManeDirectory, QuickTimeout, cancellation);

	/// <summary>The plain text of an asset. Sealed assets go through the engine's own Vault.</summary>
	public async Task<string> ReadAssetTextAsync(string file, CancellationToken cancellation)
	{
		string text = await File.ReadAllTextAsync(file, cancellation);
		if (text.TrimStart().StartsWith('{') || text.TrimStart().StartsWith('['))
			return text;

		ProcessOutput output = await processes.RunAsync(Engine.Editor, ["--unseal", file], Engine.ManeDirectory, QuickTimeout, cancellation);
		if (output.ExitCode != 0)
			throw new ToolException($"Could not unseal '{file}': {BuildReport.Tail(output.Output, 3)}");
		return output.Output;
	}
}
