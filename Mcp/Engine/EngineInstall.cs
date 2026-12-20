namespace Lion.Mcp.Engine;

/// <summary>
/// Where the Lion editor lives and what sits beside it. In the engine's own tree the editor of every
/// configuration is a sibling (Build/Bin/&lt;configuration&gt;/Mane), so a tool can ask for Debug or
/// Release even when the server was pointed at one of them.
/// </summary>
public sealed class EngineInstall
{
	public static readonly string[] Configurations = ["Debug", "Release", "Shipping"];

	readonly string _binDirectory;

	public EngineInstall(string editor)
	{
		Editor = editor;
		ManeDirectory = Path.GetDirectoryName(editor)!;
		string configurationDirectory = Path.GetDirectoryName(ManeDirectory)!;
		Configuration = Path.GetFileName(configurationDirectory);
		_binDirectory = Path.GetDirectoryName(configurationDirectory)!;

		// Build/Bin/<configuration>/Mane, four levels below the repository root.
		string candidate = Path.GetFullPath(Path.Combine(_binDirectory, "..", ".."));
		RepositoryRoot = Directory.Exists(Path.Combine(candidate, "Docs")) && Configurations.Contains(Configuration) ? candidate : null;
	}

	public string Editor { get; }
	public string ManeDirectory { get; }

	/// <summary>The configuration of the editor the server was given; "" outside a build tree.</summary>
	public string Configuration { get; }

	/// <summary>The engine repository, when the editor runs from its build tree; it holds the documentation.</summary>
	public string? RepositoryRoot { get; }

	public string ManagedSdk => Path.Combine(ManeDirectory, "Managed", "Lion.Engine.dll");

	/// <summary>The editor built in 'configuration', or null when that build does not exist.</summary>
	public string? EditorFor(string configuration)
	{
		if (configuration.Equals(Configuration, StringComparison.OrdinalIgnoreCase))
			return Editor;
		if (RepositoryRoot is null)
			return null;
		string sibling = Path.Combine(_binDirectory, configuration, "Mane", "Lion.exe");
		return File.Exists(sibling) ? sibling : null;
	}

	/// <summary>The configuration a development player is exported in when the agent names none.</summary>
	public string DefaultPlayConfiguration =>
		Configuration is "Debug" or "Release" ? Configuration : EditorFor("Debug") is not null ? "Debug" : "Release";
}
