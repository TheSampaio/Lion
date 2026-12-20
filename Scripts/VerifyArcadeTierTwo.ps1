param(
	[Parameter(Mandatory)][ValidateRange(11,20)][int]$Game,
	[string]$ExportDirectory = 'Build/ArcadeCollection-11-20',
	[string]$ShowcaseDirectory = 'Build/ArcadeShowcase-11-20',
	[switch]$CompactRuntime,
	[switch]$SkipExport
)
$ErrorActionPreference = 'Stop'
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$catalog = Import-PowerShellDataFile (Join-Path $PSScriptRoot 'Arcade/Projects.psd1')
$title = $catalog.Titles[$Game - 1]
$slug = '{0:00}-{1}' -f $Game,$title.ToLowerInvariant().Replace(' ','-')
$project = Join-Path $repo "Games/$slug"
$run = Join-Path $repo ("Build/Verification/Arcade/" + $slug + '-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
$ExportDirectory = [IO.Path]::GetFullPath($ExportDirectory)
$ShowcaseDirectory = [IO.Path]::GetFullPath($ShowcaseDirectory)
[IO.Directory]::CreateDirectory($run) | Out-Null
[IO.Directory]::CreateDirectory($ShowcaseDirectory) | Out-Null
$report = Join-Path $run 'State.json'
$showcase = Join-Path $ShowcaseDirectory "$slug.png"
$previousReport = $env:LION_ARCADE_REPORT
$server = $null
$requestId = 0

function Require($condition,[string]$message) {
	if (-not $condition) { throw $message }
}
function Rpc([string]$method,$arguments) {
	$script:requestId++
	$payload = @{ jsonrpc='2.0'; id=$script:requestId; method=$method; params=$arguments } | ConvertTo-Json -Compress -Depth 20
	$server.StandardInput.WriteLine($payload)
	$server.StandardInput.Flush()
	$line = $server.StandardOutput.ReadLineAsync()
	if (-not $line.Wait(600000) -or -not $line.Result) { throw "No response to $method." }
	$reply = $line.Result | ConvertFrom-Json
	if ($reply.error) { throw $reply.error.message }
	Require ($reply.id -eq $script:requestId) 'MCP replied out of order.'
	return $reply.result
}
function Tool([string]$name,[hashtable]$arguments=@{}) {
	$result = Rpc 'tools/call' @{ name=$name; arguments=$arguments }
	$message = ($result.content | Where-Object type -eq 'text' | ForEach-Object text) -join "`n"
	if ($result.isError) { throw "$name failed: $message" }
	if ($message -match '\[error\].*\[C#\]') { throw $message }
	return $result
}
function Action([string]$key,[double]$seconds=0.12) { @{ hold=$key; seconds=$seconds } }
function Play([array]$actions) {
	$null = Tool 'lion_game' @{actions=@($actions)}
}
function Read-State {
	for ($i=0; $i -lt 18; $i++) {
		try {
			$snapshot = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
			if ($snapshot.Screen) { return $snapshot }
		} catch {}
		Start-Sleep -Milliseconds 30
	}
	throw "No readable live report for $title."
}
function Capture([string]$path) {
	$null = Tool 'lion_game' @{ observe=@{ screenshot=@{ save=$path; scale=1.0 } } }
	Require ((Get-Item -LiteralPath $path).Length -gt 10000) 'The gameplay image was unexpectedly small.'
}
function Verify-Run {
	Play @(@{wait=3.2},(Action 'Enter'),@{wait=0.26})
	Require ((Read-State).Screen -eq 'Play') 'Entering the default mode failed.'
	switch($Game) {
		11 {
			Play @((Action 'Space' 1.22),(Action 'D' 0.25),(Action 'Space' 0.32))
			$g=(Read-State).Game
			Require ($g.Shots -gt 3 -and $g.Broken -gt 0 -and $g.X -gt 25) 'Pruning did not hit the query-only grow bed.'
		}
		12 {
			Play @((Action 'X'),(Action 'C'),(Action 'Left' 0.32),(Action 'Space'),@{wait=0.12},(Action 'Right' 0.44),(Action 'Space'),@{wait=0.16},(Action 'X'))
			$g=(Read-State).Game
			Require ($g.Holds -ge 1 -and $g.Rotations -ge 2 -and $g.Locked -ge 2) 'The queue, hold, rotation or locking path failed.'
		}
		13 {
			Play @((Action 'D' 0.93),@{wait=1.74})
			$g=(Read-State).Game
			Require ($g.Gathered -gt 6 -and $g.Powers -gt 0 -and $g.Chases -gt 0) 'Collecting, overload or pursuer routing failed.'
		}
		14 {
			Play @((Action 'W' 0.86),(Action 'D' 0.24),(Action 'Space'),@{wait=0.15})
			$g=(Read-State).Game
			Require ($g.Climb -gt 0 -and $g.Jumps -gt 0 -and $g.Y -gt -150 -and $g.Drums -gt 0) 'Ladder, jump or rolling drum did not activate.'
		}
		15 {
			Play @(@{press='Space'},(Action 'D' 0.98),@{wait=0.22},@{release='Space'})
			$g=(Read-State).Game
			Require ($g.Flaps -ge 3 -and $g.Y -gt -7 -and $g.X -gt -125) 'Native flap impulses did not carry the lancer into flight.'
		}
		16 {
			Play @((Action 'D' 0.30),(Action 'W' 0.52),(Action 'Space' 0.50))
			$g=(Read-State).Game
			Require ($g.Dug -ge 2 -and $g.Falls -gt 0) 'Carving did not change terrain and release a rock.'
		}
		17 {
			Play @((Action 'S' 0.48),@{wait=0.23},(Action 'A' 0.31),@{wait=0.25})
			$g=(Read-State).Game
			Require ($g.Hops -ge 3 -and $g.Changes -gt 2) 'Hopping did not tune the projected steps.'
		}
		18 {
			Play @(@{press='Right'},(Action 'D' 0.33),(Action 'W' 0.45),@{wait=0.30},@{release='Right'})
			$g=(Read-State).Game
			Require ($g.Shots -gt 2 -and $g.Queries -gt 0 -and $g.Saved -gt 0 -and $g.Enemies -lt 115) 'Split aim, layer-filtered hits or civilian rescue failed.'
		}
		19 {
			Play @((Action 'D' 4.3),@{wait=5.7},(Action 'S' 0.28))
			$g=(Read-State).Game
			Require ($g.Wrapped -gt 0 -and $g.Abductions -gt 0 -and [Math]::Abs($g.X-$g.Camera) -lt 16) 'Expected wraparound, camera tracking and an abduction on the loop.'
		}
		20 {
			Play @((Action 'Space'),(Action 'D' 0.19),(Action 'Space'),(Action 'S' 0.31),@{wait=1.62})
			$g=(Read-State).Game
			Require ($g.Dropped -ge 2 -and $g.Blasts -ge 2 -and $g.Chains -ge 1 -and $g.Blocks -ge 1) 'The cross blast did not link both fuses and remove cover.'
		}
	}
}

function Verify-FourPilots {
	Play @((Action 'P'),(Action 'Up'),(Action 'Enter'),@{wait=0.26})
	Require ((Read-State).Screen -eq 'Menu') 'Fuse Grid did not return to its title screen.'
	Play @((Action 'Up'),(Action 'Enter'),@{wait=0.25})
	$local = Read-State
	Require ($local.Screen -eq 'Play' -and $local.Mode -eq 2 -and $local.Game.Alive -eq 4) 'Four-pilot mode did not start.'
	Play @((Action 'Space'),(Action 'Enter'),(Action 'U'),(Action 'Y'))
	Require ((Read-State).Game.Dropped -eq 4) 'Each local pilot must control a separate charge.'
}

try {
	$env:LION_ARCADE_REPORT=$report
	$start=New-Object Diagnostics.ProcessStartInfo (Join-Path $repo 'Build/Bin/Release/Mcp/lion-mcp.exe')
	$start.Arguments="--root `"$repo`""
	$start.UseShellExecute=$false
	$start.CreateNoWindow=$true
	$start.RedirectStandardInput=$true
	$start.RedirectStandardOutput=$true
	$start.RedirectStandardError=$true
	$server=[Diagnostics.Process]::Start($start)
	$diagnostic=$server.StandardError.ReadToEndAsync()
	$null=Rpc 'initialize' @{protocolVersion='2025-06-18';capabilities=@{};clientInfo=@{name='VerifyArcadeTierTwo';version='1'}}
	$server.StandardInput.WriteLine('{"jsonrpc":"2.0","method":"notifications/initialized"}')
	$server.StandardInput.Flush()
	$null=Tool 'lion_run' @{project=$project;configuration='Release'}
	try {
		Verify-Run
		Capture $showcase
		$peak=Read-State
		Require ($peak.PeakEntities -gt 0 -and $peak.FrameAtPeakMs -gt 0) 'No gameplay timings observed.'
		if ($Game -eq 20) { Verify-FourPilots }
		$peak | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $run 'Peak.json') -Encoding UTF8
	} catch {
		$failure=$_
		try { Capture (Join-Path $run 'Failure.png') } catch {}
		throw $failure
	} finally { $null = Tool 'lion_game' @{stop=$true} }

	if (-not $SkipExport) {
		$null=Tool 'lion_export' @{project=$project;destination=$ExportDirectory}
		$package=Join-Path $ExportDirectory $title
		if ($CompactRuntime) {
			$runtime=Join-Path $package 'Dotnet'
			& compact.exe /c "/s:$runtime" /i /q /exe:lzx | Set-Content -LiteralPath (Join-Path $run 'Compact.log')
			if ($LASTEXITCODE) { throw 'Windows could not compress the exported runtime.' }
		}
		[IO.File]::Delete($report)
		$player=Start-Process -FilePath (Join-Path $package "$title.exe") -WorkingDirectory $run -WindowStyle Hidden -PassThru
		try {
			$time=[Diagnostics.Stopwatch]::StartNew()
			do { Start-Sleep -Milliseconds 90; $player.Refresh() }
			while (-not $player.HasExited -and ((-not (Test-Path -LiteralPath $report)) -or $player.MainWindowHandle -eq [IntPtr]::Zero) -and $time.Elapsed.TotalSeconds -lt 16)
			Require (-not $player.HasExited -and (Read-State).Screen -eq 'Menu') 'The packaged player did not render its authored startup scene.'
			$null=$player.CloseMainWindow()
			Require ($player.WaitForExit(8000) -and $player.ExitCode -eq 0) 'Shipping player did not shut down cleanly.'
		} finally { if (-not $player.HasExited) { Stop-Process -Id $player.Id } }
	}
	Write-Host ("{0} passed. Peak {1} entities at {2:N2} ms. {3}" -f $title,$peak.PeakEntities,$peak.FrameAtPeakMs,$run)
} finally {
	if ($server -and -not $server.HasExited) {
		$server.StandardInput.Close()
		if (-not $server.WaitForExit(15000)) { $server.Kill() }
	}
	if ($server -and $diagnostic -and $diagnostic.IsCompleted) {
		$diagnostic.Result | Set-Content -LiteralPath (Join-Path $run 'Mcp.log')
	}
	$env:LION_ARCADE_REPORT=$previousReport
}
