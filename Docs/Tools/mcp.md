# Lion MCP server

`lion-mcp.exe` is a [Model Context Protocol](https://modelcontextprotocol.io) server that lets coding
agents such as Claude Code and Codex make Lion games: look up the API, scaffold and compile projects, run a
game, play it with injected input, read its live state, see its frames and export it. The agent keeps
using its own file tools for code and scenes. The server adds what those tools cannot do.

## Build and register

`Scripts\Build.bat <configuration>` builds the server beside the editor, at
`Build\Bin\<configuration>\Mcp\lion-mcp.exe`. `Scripts\BuildMcp.bat <configuration>` builds only the
server. Both need the .NET 10 SDK and skip the server without it.

```text
lion-mcp [--root <directory>]... [--engine <Lion.exe or its directory>]
```

- `--root` names a directory the tools may read and write. Repeat it to add more. Without one, the
  working directory is the only root.
- `--engine` names the editor to use. By default this is `..\Mane\Lion.exe` beside the server. Use a
  Debug or Release build: only those configurations can run development players.

Claude Code reads `.mcp.json` at the repository root, which starts the Debug server with the repository
as its root. In another project, register it in the same way:

```json
{ "mcpServers": { "lion": { "command": "D:/Lion/Build/Bin/Debug/Mcp/lion-mcp.exe", "args": ["--root", "."] } } }
```

For Codex, add it to `~/.codex/config.toml`:

```toml
[mcp_servers.lion]
command = "D:/Lion/Build/Bin/Debug/Mcp/lion-mcp.exe"
args = ["--root", "D:/Games"]
tool_timeout_sec = 600
```

Codex stops waiting for a tool after 60 seconds by default, and a first build or export can take longer.
To try the server without editing the file, pass the same values to one run. TOML literal strings in
single quotes survive Windows PowerShell's argument passing; the prompt is read from stdin:

```powershell
Get-Content prompt.txt -Raw | codex exec -C D:/Games `
  -c "mcp_servers.lion.command='D:/Lion/Build/Bin/Debug/Mcp/lion-mcp.exe'" `
  -c "mcp_servers.lion.args=['--root','D:/Games']" -c "mcp_servers.lion.tool_timeout_sec=600" -
```

## Tools

| Tool | Purpose |
| --- | --- |
| `lion_docs` | The guide sections that best match a query, or the table of contents. |
| `lion_api` | C# signatures and summaries from the packaged `Lion.Engine.dll` and its XML docs, plus each native component's scene JSON with defaults. |
| `lion_project_create` | Creates a project the way the Project Manager does. Template `csharp` adds a starter behaviour, scene and texture. |
| `lion_build` | Compiles the project and reports each distinct error or warning on one line as `path:line:column CODE message`. |
| `lion_scene` | Outlines a scene or Assembly, showing only fields that differ from their defaults. Reads sealed files and can unseal them for editing. |
| `lion_run` | Exports a Debug or Release player into a private temporary folder and starts it with automation. |
| `lion_game` | Runs actions in order (`press`, `release`, `tap`, `hold`, `wait`, `waitFrames`, `pointer`, `click`), then reports entities, new log lines and a screenshot. `stop` ends the session. |
| `lion_export` | Exports a Shipping Windows game. |

The server hands its workflow and the scene format to the client when it connects.

## Keeping token use low

- There are eight tools. A client puts every tool description in front of the model on each turn, so
  one `lion_game` call carries a whole input sequence and its observations.
- Answers are compact text: one line per entity or diagnostic, floats to four significant digits, and no
  default values. Build logs shrink to their distinct problems. `lion_docs` returns sections, not whole
  guides. `lion_api` returns signatures, not source.
- Live state is cheaper than pixels. `observe.entities` with `fields` reads positions and current
  script values. Screenshots default to half scale and can crop a game-coordinate `region` with `scale`.
- Each `lion_game` call reports only log lines that are new since the last call, and identical lines
  are collapsed.
- Every action maps to an engine command. Input actions resolve by name (`player_left`, `Jump`), so
  an agent need not know the bindings.

## Security

- Every path is resolved inside a `--root`. Relative paths, `..`, device paths, UNC paths, symbolic
  links and junctions cannot leave the roots.
- The server runs only the configured editor and the players it exported. Arguments go as a list, never
  through a shell. Builds and exports time out after 10 minutes, and other commands after one minute.
- Every child process joins a job object that closes with the server. A build, export or game never
  outlives the server, even after a crash.
- Players are exported into `%TEMP%\lion-mcp\runs\<server process id>`. A folder left by a server that
  died is removed the next time a server starts.
- Communication uses stdio only. The server opens no network port.

### The player's automation pipe

A Debug or Release player accepts automation only when it is started with `LION_AUTOMATION_PIPE`. The
server sets that variable for its own players and strips it from every other child. The player then
serves a named pipe:

- The pipe name is 128 random bits chosen per session.
- Its access list grants only the user who started the player. Remote clients are rejected.
- It accepts one instance and one client. Creating it as the first instance fails if another process
  already holds the name.
- Requests are JSON lines served on the main thread between frames, one at a time. A request is limited
  to 1 MiB. Waits, entity counts and log reads are capped.
- Injected input is reported on top of the real devices through a window-backend decorator. The
  player's window does not take keyboard focus, and the desktop's cursor and keyboard are never moved
  or typed on. When the harness disconnects, every injected key is released.
- The editor never opens the pipe. In Shipping the whole facility compiles to empty functions, so a
  shipped game contains no remote control. `Scripts/VerifyMcp.ps1` checks that a Shipping player
  ignores the variable.

The protocol lives in `Engine/Source/Lion/Core/Automation.cpp`. It has these operations: `hello`,
`input`, `wait`, `query`, `log`, `capture` and `quit`.

## Editor command line

The server uses these editor commands, which also serve scripts and CI:

```text
Lion.exe --create-project <location> <name>
Lion.exe --compile-project <project>
Lion.exe --export-windows <project> <destination> [Debug|Release|Shipping]
Lion.exe --describe-components
Lion.exe --unseal <file>
```

A Debug or Release export is a development player. It keeps logs, script symbols and automation, and it
needs the engine's own build tree.

## Verification

`Scripts\VerifyMcp.ps1 -Configuration Debug|Release` drives the server over stdio. It checks the
knowledge tools and the workspace boundary. It reports a compile error compactly and then builds
successfully. It runs a game, holds a key for half a second, and checks the moved position both in live
state and in the screenshot pixels. It also reads script fields, stops the game, exports for Shipping,
confirms that the Shipping player never opens the pipe, and confirms that a running player dies with
the server.

Both clients have used the server end to end. Claude Code answered an API question through `.mcp.json`.
Codex 0.174 created a project, rewrote its script into a small dodging game, built it on the first
attempt, played it with held keys while reading positions and a live `Score` field, took a screenshot,
stopped the session and exported a Shipping build, with no tool errors.
