namespace Lion.Mcp;

/// <summary>Command-line configuration of one server process.</summary>
public sealed class ServerOptions
{
	public const string Usage =
		"usage: lion-mcp [--root <directory>]... [--engine <Lion.exe or its directory>]\n" +
		"  --root    a directory the server may read and write; repeat for more. Defaults to the working directory.\n" +
		"  --engine  the Lion editor to build and run with. Defaults to ../Mane/Lion.exe beside this server.";

	/// <summary>Directories tools may touch, as full paths.</summary>
	public required IReadOnlyList<string> Roots { get; init; }

	/// <summary>The editor executable used for builds, exports and catalogs.</summary>
	public required string Editor { get; init; }

	public static ServerOptions Parse(string[] args, string workingDirectory, string serverDirectory)
	{
		var roots = new List<string>();
		string? engine = null;

		for (int i = 0; i < args.Length; i++)
		{
			string Value() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value.");

			switch (args[i])
			{
				case "--root": roots.Add(Path.GetFullPath(Value(), workingDirectory)); break;
				case "--engine": engine = Path.GetFullPath(Value(), workingDirectory); break;
				default: throw new ArgumentException($"Unknown argument '{args[i]}'.");
			}
		}

		if (roots.Count == 0)
			roots.Add(Path.GetFullPath(workingDirectory));

		foreach (string root in roots)
			if (!Directory.Exists(root))
				throw new ArgumentException($"The root '{root}' does not exist.");

		engine ??= Path.Combine(serverDirectory, "..", "Mane", "Lion.exe");
		if (Directory.Exists(engine))
			engine = Path.Combine(engine, "Lion.exe");
		engine = Path.GetFullPath(engine);

		if (!File.Exists(engine))
			throw new ArgumentException($"The Lion editor was not found at '{engine}'. Pass --engine.");

		return new ServerOptions { Roots = roots, Editor = engine };
	}
}
