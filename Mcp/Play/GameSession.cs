using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Lion.Mcp.Engine;
using Lion.Mcp.Protocol;

namespace Lion.Mcp.Play;

/// <summary>
/// One development player started for an agent, and the automation pipe it serves. The pipe name is a
/// fresh random secret handed to the player alone; requests go one at a time and each has a deadline,
/// after which the session is ended rather than left hanging.
/// </summary>
public sealed class GameSession : IDisposable
{
	const int MaxConsoleLines = 400;

	readonly Process _process;
	readonly NamedPipeClientStream _pipe;
	readonly BufferedStream _stream;
	readonly Queue<string> _console = new();
	int _nextRequest;

	public string Id { get; }
	public string Project { get; }
	public string Title { get; }
	public string Configuration { get; }
	public string RunDirectory { get; }
	public Keys Keys { get; }

	/// <summary>The last log sequence number reported to the agent.</summary>
	public long LogCursor { get; set; }

	GameSession(string id, string project, string title, string configuration, string runDirectory, Keys keys, Process process, NamedPipeClientStream pipe)
	{
		Id = id;
		Project = project;
		Title = title;
		Configuration = configuration;
		RunDirectory = runDirectory;
		Keys = keys;
		_process = process;
		_pipe = pipe;
		_stream = new BufferedStream(pipe, 1 << 16);
	}

	public bool HasExited => _process.HasExited;
	public int ExitCode => _process.ExitCode;

	public static async Task<GameSession> StartAsync(ChildProcesses processes, string id, string project, string title,
		string configuration, string runDirectory, string executable, Keys keys, CancellationToken cancellation)
	{
		string pipeName = "lion-mcp-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
		var start = new ProcessStartInfo(executable)
		{
			WorkingDirectory = runDirectory,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			StandardOutputEncoding = Encoding.UTF8,
		};
		Process process = processes.Start(start, automationPipe: pipeName);

		var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
		var session = new GameSession(id, project, title, configuration, runDirectory, keys, process, pipe);
		process.OutputDataReceived += (_, e) => session.Remember(e.Data);
		process.ErrorDataReceived += (_, e) => session.Remember(e.Data);
		process.BeginOutputReadLine();
		process.BeginErrorReadLine();

		using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
		deadline.CancelAfter(TimeSpan.FromSeconds(30));
		try
		{
			while (true)
			{
				if (process.HasExited)
					throw new ToolException($"{title} exited during startup (code {process.ExitCode}).\n{session.ConsoleTail(30)}");
				try
				{
					await pipe.ConnectAsync(500, deadline.Token);
					break;
				}
				catch (TimeoutException)
				{
				}
			}
		}
		catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
		{
			session.Dispose();
			throw new ToolException($"{title} did not open its automation pipe within 30 s. Is the engine build older than the server?\n{session.ConsoleTail(20)}");
		}
		catch
		{
			session.Dispose();
			throw;
		}
		return session;
	}

	void Remember(string? line)
	{
		if (line is null)
			return;
		lock (_console)
		{
			_console.Enqueue(line);
			while (_console.Count > MaxConsoleLines)
				_console.Dequeue();
		}
	}

	/// <summary>The last lines the player printed, for diagnosing a crash after the pipe is gone.</summary>
	public string ConsoleTail(int lines)
	{
		lock (_console)
			return string.Join('\n', _console.Skip(Math.Max(0, _console.Count - lines)));
	}

	/// <summary>Sends one request and reads its answer, plus the binary payload a capture carries.</summary>
	public async Task<(JsonObject Response, byte[]? Payload)> RequestAsync(JsonObject request, TimeSpan timeout, CancellationToken cancellation)
	{
		if (_process.HasExited)
			throw new ToolException($"{Title} has exited (code {_process.ExitCode}).\n{ConsoleTail(30)}");

		int id = ++_nextRequest;
		request["id"] = id;
		byte[] line = Encoding.UTF8.GetBytes(request.ToJsonString() + "\n");

		using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
		deadline.CancelAfter(timeout);
		try
		{
			await _stream.WriteAsync(line, deadline.Token);
			await _stream.FlushAsync(deadline.Token);

			JsonObject response = JsonNode.Parse(await ReadLineAsync(deadline.Token)) as JsonObject
				?? throw new ToolException("The player sent a malformed answer.");
			byte[]? payload = null;
			if (response["bytes"]?.GetValue<long>() is long size and > 0)
			{
				if (size > 64L << 20)
					throw new ToolException("The player announced an oversized capture.");
				payload = new byte[size];
				await _stream.ReadExactlyAsync(payload, deadline.Token);
			}

			if (response["id"]?.GetValue<int>() != id)
				throw new ToolException("The player answered out of order; the session was ended.");
			if (response["ok"]?.GetValue<bool>() != true)
				throw new ToolException(response["error"]?.GetValue<string>() ?? "The player refused the request.");
			return (response, payload);
		}
		catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
		{
			Dispose();
			throw new ToolException($"{Title} did not answer within {timeout.TotalSeconds:0} s; the session was ended.\n{ConsoleTail(20)}");
		}
		catch (IOException exception)
		{
			throw new ToolException($"The connection to {Title} broke: {exception.Message}\n{ConsoleTail(30)}");
		}
	}

	async Task<string> ReadLineAsync(CancellationToken cancellation)
	{
		var line = new List<byte>(256);
		var one = new byte[1];
		while (true)
		{
			if (await _stream.ReadAsync(one, cancellation) == 0)
				throw new IOException("the player closed the pipe");
			if (one[0] == (byte)'\n')
				return Encoding.UTF8.GetString(line.ToArray());
			line.Add(one[0]);
		}
	}

	/// <summary>Asks the player to quit and waits briefly; a player that will not go is killed.</summary>
	public async Task<int> StopAsync(CancellationToken cancellation)
	{
		if (!_process.HasExited)
		{
			try
			{
				await RequestAsync(new JsonObject { ["op"] = "quit" }, TimeSpan.FromSeconds(5), cancellation);
			}
			catch (ToolException)
			{
			}
			using var grace = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
			grace.CancelAfter(TimeSpan.FromSeconds(8));
			try
			{
				await _process.WaitForExitAsync(grace.Token);
			}
			catch (OperationCanceledException)
			{
				_process.Kill(entireProcessTree: true);
				await _process.WaitForExitAsync(CancellationToken.None);
			}
		}
		_process.WaitForExit(2000);
		return _process.ExitCode;
	}

	public void Dispose()
	{
		_stream.Dispose();
		_pipe.Dispose();
		if (!_process.HasExited)
		{
			try { _process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
		}
		_process.Dispose();
	}
}
