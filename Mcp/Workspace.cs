using Lion.Mcp.Protocol;

namespace Lion.Mcp;

/// <summary>
/// The only directories a tool may read or write. Every path an agent passes is resolved here, so a
/// relative path, a "..", a symbolic link or a junction cannot reach outside them.
/// </summary>
public sealed class Workspace(IReadOnlyList<string> roots)
{
	readonly string[] _roots = roots.Select(Normalize).ToArray();

	/// <summary>The first root, which relative paths start from.</summary>
	public string Primary => _roots[0];

	/// <summary>The full path of 'path' when it lies inside a root, or a refusal.</summary>
	public string Resolve(string path)
	{
		if (string.IsNullOrWhiteSpace(path))
			throw new ToolException("A path is required.");

		// Device, UNC and alternate-stream paths have no business here.
		if (path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal)
			|| (path.Length > 2 && path.IndexOf(':', 2) >= 0))
			throw new ToolException($"'{path}' is not a plain local path.");

		string full = Normalize(Path.IsPathRooted(path) ? path : Path.Combine(Primary, path));
		string root = _roots.FirstOrDefault(root => IsInside(full, root))
			?? throw new ToolException($"'{path}' is outside the workspace. Allowed: {string.Join(", ", _roots)}.");

		RejectLinks(root, full);
		return full;
	}

	/// <summary>'full' relative to its root with forward slashes, for compact answers.</summary>
	public string Display(string full)
	{
		string? root = _roots.FirstOrDefault(root => IsInside(full, root));
		return root is null ? full : Path.GetRelativePath(root, full).Replace('\\', '/');
	}

	static string Normalize(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

	static bool IsInside(string full, string root) =>
		full.Equals(root, StringComparison.OrdinalIgnoreCase)
		|| full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

	// A link inside the root can point anywhere, so no existing component of the path below the root may
	// be one.
	static void RejectLinks(string root, string full)
	{
		string current = root;
		foreach (string part in Path.GetRelativePath(root, full).Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
		{
			if (part == ".")
				continue;
			current = Path.Combine(current, part);
			var info = new FileInfo(current);
			if (!info.Exists && !Directory.Exists(current))
				return;
			if (info.Attributes.HasFlag(FileAttributes.ReparsePoint))
				throw new ToolException($"'{current}' is a link; links are not followed.");
		}
	}
}
