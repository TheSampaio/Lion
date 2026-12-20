using System.Text;

namespace Lion.Mcp.Knowledge;

/// <summary>
/// The engine's Markdown documentation, split at its headings so a question returns the few sections that
/// answer it rather than whole guides.
/// </summary>
public sealed class DocsIndex
{
	public sealed record Section(string File, string Heading, string Body);

	const int MaxAnswerChars = 9000;
	readonly List<Section> _sections = [];
	readonly Dictionary<string, List<string>> _headings = new(StringComparer.Ordinal);

	public DocsIndex(string? repositoryRoot)
	{
		if (repositoryRoot is null)
			return;

		string docs = Path.Combine(repositoryRoot, "Docs");
		foreach (string file in Directory.EnumerateFiles(docs, "*.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
			Add(Path.GetRelativePath(repositoryRoot, file).Replace('\\', '/'), File.ReadAllLines(file));
	}

	public bool IsEmpty => _sections.Count == 0;

	void Add(string file, string[] lines)
	{
		string heading = Path.GetFileNameWithoutExtension(file);
		var body = new StringBuilder();
		var headings = _headings[file] = [];
		bool inCode = false;

		void Flush()
		{
			if (body.ToString().Trim() is { Length: > 0 } text)
				_sections.Add(new Section(file, heading, text));
			body.Clear();
		}

		foreach (string line in lines)
		{
			if (line.StartsWith("```", StringComparison.Ordinal))
				inCode = !inCode;
			if (!inCode && line.StartsWith('#'))
			{
				Flush();
				heading = line.TrimStart('#').Trim();
				headings.Add(heading);
				continue;
			}
			body.AppendLine(line);
		}
		Flush();
	}

	/// <summary>Each document with its headings, as a table of contents.</summary>
	public string Contents() => string.Join('\n', _headings.Select(entry => $"{entry.Key}: {string.Join(" · ", entry.Value)}"));

	/// <summary>The best-matching sections for a free-text question, whole, up to a size budget.</summary>
	public string Search(string query)
	{
		string[] terms = query.ToLowerInvariant()
			.Split([' ', ',', '.', ';', ':', '/', '(', ')', '?', '!', '"', '\''], StringSplitOptions.RemoveEmptyEntries)
			.Where(term => term.Length > 1)
			.Distinct()
			.ToArray();
		if (terms.Length == 0)
			return Contents();

		var ranked = _sections
			.Select(section => (section, score: Score(section, terms)))
			.Where(item => item.score > 0)
			.OrderByDescending(item => item.score)
			.Take(4)
			.ToList();
		if (ranked.Count == 0)
			return $"No documentation section mentions '{query}'. Contents:\n{Contents()}";

		var answer = new StringBuilder();
		foreach (var (section, _) in ranked)
		{
			string block = $"## {section.Heading} ({section.File})\n{section.Body}\n\n";
			if (answer.Length > 0 && answer.Length + block.Length > MaxAnswerChars)
				break;
			answer.Append(block.Length > MaxAnswerChars ? block[..MaxAnswerChars] + "\n[section truncated]\n" : block);
		}
		return answer.ToString().TrimEnd();
	}

	static int Score(Section section, string[] terms)
	{
		string heading = section.Heading.ToLowerInvariant();
		string body = section.Body.ToLowerInvariant();
		int score = 0, matched = 0;
		foreach (string term in terms)
		{
			int hits = Count(body, term);
			bool inHeading = heading.Contains(term, StringComparison.Ordinal);
			if (hits > 0 || inHeading) matched++;
			score += Math.Min(hits, 6) + (inHeading ? 8 : 0);
		}
		// Sections that answer every part of the question beat those that repeat one word.
		return matched == 0 ? 0 : score * matched * matched;
	}

	static int Count(string text, string term)
	{
		int count = 0;
		for (int index = text.IndexOf(term, StringComparison.Ordinal); index >= 0; index = text.IndexOf(term, index + term.Length, StringComparison.Ordinal))
			count++;
		return count;
	}
}
