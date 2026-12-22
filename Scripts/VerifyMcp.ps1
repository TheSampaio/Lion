param(
	[ValidateSet('Debug', 'Release')]
	[string]$Configuration = 'Debug'
)

# Drives lion-mcp.exe as an agent would, over stdio: knowledge tools, project creation, a failing and a
# passing build, a running game with injected input, live entity state and a screenshot, then shutdown.
# It also checks the server's boundaries: paths outside the workspace are refused, a Shipping player never
# opens the automation pipe, and a player dies with the server that started it.

$ErrorActionPreference = 'Stop'
$repository = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$server = Join-Path $repository "Build\Bin\$Configuration\Mcp\lion-mcp.exe"
if (-not (Test-Path -LiteralPath $server)) { throw "Build the server first: Scripts\BuildMcp.bat $Configuration" }

$run = [Guid]::NewGuid().ToString('N').Substring(0, 8)
$workspace = Join-Path $repository "Build\Verification\Mcp\$Configuration-$run"
New-Item -ItemType Directory -Force -Path $workspace | Out-Null
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class Focus
{
	[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
	[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
}
"@

function Check([bool]$condition, [string]$message) { if (-not $condition) { throw "FAILED: $message" } }

function Start-Server
{
	$start = New-Object Diagnostics.ProcessStartInfo $server
	$start.Arguments = "--root `"$workspace`""
	$start.UseShellExecute = $false
	$start.RedirectStandardInput = $true
	$start.RedirectStandardOutput = $true
	$start.RedirectStandardError = $true
	$start.CreateNoWindow = $true
	$process = [Diagnostics.Process]::Start($start)
	$null = $process.StandardError.ReadToEndAsync()
	$script:server = $process
	$script:requestId = 0
	$null = Invoke-Rpc 'initialize' @{ protocolVersion = '2025-06-18'; capabilities = @{}; clientInfo = @{ name = 'VerifyMcp'; version = '1' } }
	$script:server.StandardInput.WriteLine('{"jsonrpc":"2.0","method":"notifications/initialized"}')
}

function Invoke-Rpc([string]$method, $parameters)
{
	$script:requestId++
	$message = @{ jsonrpc = '2.0'; id = $script:requestId; method = $method; params = $parameters } | ConvertTo-Json -Depth 30 -Compress
	$script:server.StandardInput.WriteLine($message)
	$script:server.StandardInput.Flush()
	$line = $script:server.StandardOutput.ReadLineAsync()
	if (-not $line.Wait(600000)) { throw "No answer to $method." }
	$response = $line.Result | ConvertFrom-Json
	if ($response.error) { throw "$method failed: $($response.error.message)" }
	Check ($response.id -eq $script:requestId) "$method was answered out of order."
	return $response.result
}

function Invoke-Tool([string]$name, [hashtable]$arguments = @{})
{
	$result = Invoke-Rpc 'tools/call' @{ name = $name; arguments = $arguments }
	$text = (@($result.content) | Where-Object { $_.type -eq 'text' } | ForEach-Object { $_.text }) -join "`n"
	$images = @(@($result.content) | Where-Object { $_.type -eq 'image' })
	Write-Host "-- $name$(if ($result.isError) { ' (error)' }): $(($text -split "`n")[0])"
	return [pscustomobject]@{ Text = $text; IsError = [bool]$result.isError; Images = $images }
}

Start-Server
try
{
	$tools = (Invoke-Rpc 'tools/list' @{}).tools | ForEach-Object { $_.name }
	Check ($tools.Count -eq 8) "Expected 8 tools, got $($tools -join ', ')."

	# Knowledge.
	$api = Invoke-Tool 'lion_api' @{ query = 'Entity' }
	Check ($api.Text -match 'AddComponent<T>') 'lion_api did not list Entity members.'
	$component = Invoke-Tool 'lion_api' @{ query = 'BoxCollider2D' }
	Check ($component.Text -match 'Scene JSON: BoxCollider2D \(requires RigidBody2D\)') 'lion_api did not describe the scene component.'
	# Broad queries reach every type, including types nested in generic ones.
	foreach ($query in 'RigidBody2D', 'Velocity', 'e')
	{
		$broad = Invoke-Tool 'lion_api' @{ query = $query }
		Check (-not $broad.IsError) "lion_api failed for '$query': $($broad.Text)"
	}
	$generic = Invoke-Tool 'lion_api' @{ query = 'AnimationStates' }
	Check ($generic.Text -match '^Lion\.Engine\.AnimationStates<\w+>' -and $generic.Text -notmatch '`') "A generic type was not named in C#: $($generic.Text)"
	$docs = Invoke-Tool 'lion_docs' @{ query = 'export windows player' }
	Check ($docs.Text -match '## ') 'lion_docs returned no sections.'

	# Boundaries.
	$outside = Invoke-Tool 'lion_scene' @{ path = '..\..\..\..\Sandbox\Assets\Scenes\Level01.lnscene' }
	Check ($outside.IsError -and $outside.Text -match 'outside the workspace') 'A path outside the workspace was not refused.'

	# Project and builds.
	$created = Invoke-Tool 'lion_project_create' @{ location = '.'; name = 'Mcp Probe' }
	Check (-not $created.IsError) "Project creation failed: $($created.Text)"
	$project = Join-Path $workspace 'Mcp Probe'
	$broken = Join-Path $project 'Assets\Scripts\Broken.cs'
	Set-Content -LiteralPath $broken -Value 'namespace Game; public static class Broken { public static int Value() { int x = "a"; return x; } }'
	$failed = Invoke-Tool 'lion_build' @{ project = 'Mcp Probe' }
	Check ($failed.IsError -and $failed.Text -match 'Assets/Scripts/Broken\.cs:1:\d+ CS0029') "The build error was not reported compactly: $($failed.Text)"
	Remove-Item -LiteralPath $broken
	$built = Invoke-Tool 'lion_build' @{ project = 'Mcp Probe' }
	Check (-not $built.IsError -and $built.Text -match '^Build succeeded') "The build failed: $($built.Text)"

	$outline = Invoke-Tool 'lion_scene' @{ path = 'Mcp Probe/Assets/Scenes/Main.lnscene' }
	Check ($outline.Text -match 'Game\.Main\{"Speed":360\}') "The scene outline is wrong: $($outline.Text)"

	# Play.
	$started = Invoke-Tool 'lion_run' @{ project = 'Mcp Probe'; configuration = $Configuration }
	Check ($started.Text -match '^Session s1: Mcp Probe') "The game did not start: $($started.Text)"
	$runs = Join-Path ([IO.Path]::GetTempPath()) "lion-mcp\runs\$($script:server.Id)"
	$player = Get-Process | Where-Object { $_.Path -and $_.Path.StartsWith($runs, [StringComparison]::OrdinalIgnoreCase) } | Select-Object -First 1
	Check ($null -ne $player) 'The running player was not found.'
	$foreground = [uint32]0
	[void][Focus]::GetWindowThreadProcessId([Focus]::GetForegroundWindow(), [ref]$foreground)
	Check ($foreground -ne $player.Id) 'The player took the keyboard focus.'
	$moved = Invoke-Tool 'lion_game' @{ actions = @(@{ hold = 'Right'; seconds = 0.5 }, @{ tap = 'player_up' }); observe = @{ entities = @{ name = 'Player' } } }
	Check ($moved.Text -match 'Player #\d+ @\[(?<x>-?[\d.]+),') "No player position: $($moved.Text)"
	$x = [double]::Parse($Matches.x, [Globalization.CultureInfo]::InvariantCulture)
	Check ($x -gt 120 -and $x -lt 260) "Holding Right for 0.5 s moved the player to x=$x, expected about 180."
	$fields = Invoke-Tool 'lion_game' @{ actions = @(@{ pointer = @(100, 50) }, @{ wait = 0.1 }); observe = @{ entities = @{ component = 'Game.Main'; fields = $true } } }
	Check ($fields.Text -match 'Game\.Main \{"Speed":360\}') "Script fields were not read live: $($fields.Text)"

	$shot = Join-Path $workspace 'shot.png'
	$captured = Invoke-Tool 'lion_game' @{ observe = @{ screenshot = @{ save = 'shot.png' } } }
	Check ($captured.Images.Count -eq 1 -and (Test-Path -LiteralPath $shot)) 'No screenshot came back.'
	$bitmap = New-Object Drawing.Bitmap $shot
	try
	{
		Check ($bitmap.Width -eq 640 -and $bitmap.Height -eq 360) "The screenshot is $($bitmap.Width)x$($bitmap.Height), expected half scale."
		# The square sits right of centre after the hold: look for its orange.
		$orange = 0
		for ($y = 100; $y -lt 260; $y += 2) { for ($px = 320; $px -lt 460; $px += 2) {
			$c = $bitmap.GetPixel($px, $y); if ($c.R -gt 200 -and $c.G -gt 120 -and $c.G -lt 190 -and $c.B -lt 90) { $orange++ } } }
		Check ($orange -gt 50) "The player square is not where the state says ($orange orange samples)."
	}
	finally { $bitmap.Dispose() }

	$bogus = Invoke-Tool 'lion_game' @{ actions = @(@{ tap = 'NoSuchKey' }) }
	Check ($bogus.IsError -and $bogus.Text -match 'player_launch=Space') 'An unknown key did not list the project actions.'
	$stopped = Invoke-Tool 'lion_game' @{ stop = $true }
	Check ($stopped.Text -match 'exit code 0') "The game did not quit cleanly: $($stopped.Text)"
	$none = Invoke-Tool 'lion_game' @{}
	Check ($none.IsError -and $none.Text -match 'No game is running') 'A stopped session still answered.'

	# A Shipping player must ignore the automation variable entirely.
	if (Test-Path -LiteralPath (Join-Path $repository 'Build\Bin\Shipping\Launcher\lion-launcher.exe'))
	{
		$exported = Invoke-Tool 'lion_export' @{ project = 'Mcp Probe'; destination = 'Export' }
		Check (-not $exported.IsError) "The Shipping export failed: $($exported.Text)"
		$pipe = 'lion-verify-' + [Guid]::NewGuid().ToString('N')
		$start = New-Object Diagnostics.ProcessStartInfo (Join-Path $workspace 'Export\Mcp Probe\Mcp Probe.exe')
		$start.UseShellExecute = $false
		$start.EnvironmentVariables['LION_AUTOMATION_PIPE'] = $pipe
		$shipping = [Diagnostics.Process]::Start($start)
		try
		{
			Start-Sleep -Seconds 5
			Check (-not $shipping.HasExited) 'The Shipping player did not start.'
			$client = New-Object IO.Pipes.NamedPipeClientStream '.', $pipe, ([IO.Pipes.PipeDirection]::InOut)
			$connected = $true
			try { $client.Connect(2000) } catch [TimeoutException] { $connected = $false } finally { $client.Dispose() }
			Check (-not $connected) 'A Shipping player opened the automation pipe.'
		}
		finally { if (-not $shipping.HasExited) { $shipping.Kill() } }
	}
	else { Write-Host '-- Shipping runtime not built; the Shipping pipe check was skipped.' }

	# A player started by the server dies with it.
	$restarted = Invoke-Tool 'lion_run' @{ project = 'Mcp Probe'; configuration = $Configuration }
	Check ($restarted.Text -match '^Session s\d+') "The game did not restart: $($restarted.Text)"
	$player = Get-Process | Where-Object { $_.Path -and $_.Path.StartsWith($runs, [StringComparison]::OrdinalIgnoreCase) } | Select-Object -First 1
	Check ($null -ne $player) 'The restarted player was not found.'
	$script:server.Kill()
	Check ($player.WaitForExit(10000)) 'The player outlived the server that started it.'
	Write-Host "MCP verification passed ($Configuration). $workspace"
}
finally
{
	if (-not $script:server.HasExited) { $script:server.StandardInput.Close(); if (-not $script:server.WaitForExit(15000)) { $script:server.Kill() } }
}
