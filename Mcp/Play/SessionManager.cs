using System.Diagnostics;
using Lion.Mcp.Engine;
using Lion.Mcp.Protocol;

namespace Lion.Mcp.Play;

/// <summary>
/// The development players this server has running. Each is exported into a private folder under the
/// user's temporary directory, named after this server's process, so concurrent agent sessions never touch
/// each other's players and folders left by a crashed server are recognisable and removed.
/// </summary>
public sealed class SessionManager : IDisposable
{
	const int MaxSessions = 3;

	static readonly string RunsRoot = Path.Combine(Path.GetTempPath(), "lion-mcp", "runs");

	readonly EditorCommands _editor;
	readonly ChildProcesses _processes;
	readonly List<GameSession> _sessions = [];
	readonly string _ownRuns = Path.Combine(RunsRoot, Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
	int _counter;

	public SessionManager(EditorCommands editor, ChildProcesses processes)
	{
		_editor = editor;
		_processes = processes;
		RemoveAbandonedRuns();
	}

	public async Task<(GameSession? Session, string Report)> StartAsync(string project, string configuration, CancellationToken cancellation)
	{
		foreach (GameSession existing in _sessions.Where(session => session.Project.Equals(project, StringComparison.OrdinalIgnoreCase)).ToList())
			await StopAsync(existing, cancellation);
		if (_sessions.Count >= MaxSessions)
			throw new ToolException($"{MaxSessions} games are already running ({string.Join(", ", _sessions.Select(s => s.Id))}). Stop one first.");

		string id = "s" + ++_counter;
		string destination = Path.Combine(_ownRuns, id);
		if (Directory.Exists(destination))
			Directory.Delete(destination, recursive: true);
		Directory.CreateDirectory(_ownRuns);

		ProcessOutput export = await _editor.ExportAsync(project, destination, configuration, cancellation);
		string summary = BuildReport.Summarize(export.Output, project, export.ExitCode == 0);
		if (export.ExitCode != 0)
			return (null, $"Export failed. {summary}\n{BuildReport.Tail(export.Output, 2)}");

		string player = Directory.EnumerateDirectories(destination).Single();
		string executable = Directory.EnumerateFiles(player, "*.exe").Single();
		string title = Path.GetFileNameWithoutExtension(executable);

		string inputMap = Path.Combine(project, "Assets", "Config", "Input.lninput");
		var keys = new Keys(File.Exists(inputMap) ? await _editor.ReadAssetTextAsync(inputMap, cancellation) : null);

		GameSession session = await GameSession.StartAsync(_processes, id, project, title, configuration, player, executable, keys, cancellation);
		_sessions.Add(session);
		return (session, summary);
	}

	/// <summary>The session named 'id', or the most recent one when no id is given.</summary>
	public GameSession Get(string? id)
	{
		GameSession? session = id is null ? _sessions.LastOrDefault() : _sessions.FirstOrDefault(s => s.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
		return session ?? throw new ToolException(_sessions.Count == 0
			? "No game is running. Start one with lion_run."
			: $"No session '{id}'. Running: {string.Join(", ", _sessions.Select(s => $"{s.Id} ({s.Title})"))}.");
	}

	public async Task<int> StopAsync(GameSession session, CancellationToken cancellation)
	{
		_sessions.Remove(session);
		int code = await session.StopAsync(cancellation);
		session.Dispose();
		TryDelete(Path.GetDirectoryName(session.RunDirectory)!);
		return code;
	}

	/// <summary>Forgets a session whose player is already gone.</summary>
	public void Discard(GameSession session)
	{
		_sessions.Remove(session);
		session.Dispose();
		TryDelete(Path.GetDirectoryName(session.RunDirectory)!);
	}

	public void Dispose()
	{
		foreach (GameSession session in _sessions)
			session.Dispose();
		_sessions.Clear();
		TryDelete(_ownRuns);
	}

	// A folder named after a process that no longer exists belongs to a server that died without cleaning up.
	static void RemoveAbandonedRuns()
	{
		if (!Directory.Exists(RunsRoot))
			return;
		foreach (string folder in Directory.EnumerateDirectories(RunsRoot))
		{
			if (!int.TryParse(Path.GetFileName(folder), out int pid) || pid == Environment.ProcessId)
				continue;
			bool alive;
			try
			{
				using Process process = Process.GetProcessById(pid);
				alive = process.ProcessName.Equals("lion-mcp", StringComparison.OrdinalIgnoreCase);
			}
			catch (ArgumentException)
			{
				alive = false;
			}
			if (!alive)
				TryDelete(folder);
		}
	}

	static void TryDelete(string folder)
	{
		// A player that has just exited can hold its files for a moment longer.
		for (int attempt = 0; attempt < 5 && Directory.Exists(folder); attempt++)
		{
			try
			{
				Directory.Delete(folder, recursive: true);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				Thread.Sleep(200);
			}
		}
	}
}
