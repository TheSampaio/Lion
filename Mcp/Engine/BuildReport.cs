using System.Text;
using System.Text.RegularExpressions;

namespace Lion.Mcp.Engine;

/// <summary>
/// Reduces compiler and MSBuild output to the diagnostics an agent acts on: one line per distinct
/// problem, with project-relative paths. A build log is mostly progress noise; the problems are a few
/// lines of it, and MSBuild prints each of them twice.
/// </summary>
public static partial class BuildReport
{
	const int MaxDiagnostics = 40;

	[GeneratedRegex(@"^\s*(?<file>[^\r\n]*?)\((?<line>\d+)(?:,(?<column>\d+))?(?:,\d+,\d+)?\)\s*:\s*(?<severity>error|warning)\s+(?<code>[A-Za-z]+\d+)\s*:\s*(?<message>.*?)(?:\s+\[[^\]]+\])?\s*$", RegexOptions.Multiline)]
	private static partial Regex LocatedDiagnostic();

	[GeneratedRegex(@"^\s*(?<origin>[^\r\n:]*?)\s*:\s*(?:fatal\s+)?(?<severity>error|warning)\s+(?<code>[A-Za-z]+\d+)\s*:\s*(?<message>.*?)(?:\s+\[[^\]]+\])?\s*$", RegexOptions.Multiline)]
	private static partial Regex UnlocatedDiagnostic();

	public static string Summarize(string output, string project, bool succeeded)
	{
		var seen = new HashSet<string>(StringComparer.Ordinal);
		var errors = new List<string>();
		var warnings = new List<string>();

		foreach (Match match in LocatedDiagnostic().Matches(output))
		{
			string file = match.Groups["file"].Value.Trim();
			string relative = Path.IsPathRooted(file) && file.StartsWith(project, StringComparison.OrdinalIgnoreCase)
				? Path.GetRelativePath(project, file).Replace('\\', '/')
				: file.Replace('\\', '/');
			string column = match.Groups["column"].Success ? ":" + match.Groups["column"].Value : "";
			Add(match, $"{relative}:{match.Groups["line"].Value}{column}");
		}

		foreach (Match match in UnlocatedDiagnostic().Matches(output))
			if (!match.Groups["origin"].Value.Contains('(', StringComparison.Ordinal))
				Add(match, match.Groups["origin"].Value.Trim() is { Length: > 0 } origin ? origin : "build");

		void Add(Match match, string where)
		{
			string severity = match.Groups["severity"].Value;
			string line = $"{where} {match.Groups["code"].Value} {match.Groups["message"].Value.Trim()}";
			if (seen.Add(severity + line))
				(severity == "error" ? errors : warnings).Add(line);
		}

		var report = new StringBuilder();
		report.Append(succeeded ? "Build succeeded" : "Build FAILED")
			.Append($" ({errors.Count} error{(errors.Count == 1 ? "" : "s")}, {warnings.Count} warning{(warnings.Count == 1 ? "" : "s")}).");

		foreach (string error in errors.Take(MaxDiagnostics))
			report.Append("\nerror ").Append(error);
		foreach (string warning in warnings.Take(Math.Max(0, MaxDiagnostics - errors.Count)))
			report.Append("\nwarning ").Append(warning);
		if (errors.Count + warnings.Count > MaxDiagnostics)
			report.Append($"\n({errors.Count + warnings.Count - MaxDiagnostics} more not shown)");

		// A failure without a recognizable diagnostic still has to say something useful.
		if (!succeeded && errors.Count == 0)
			report.Append("\n").Append(Tail(output, 25));

		return report.ToString();
	}

	public static string Tail(string text, int lines)
	{
		string[] all = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		return string.Join('\n', all.Skip(Math.Max(0, all.Length - lines)));
	}
}
