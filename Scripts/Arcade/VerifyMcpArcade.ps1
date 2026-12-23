$ErrorActionPreference = 'Stop'
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$catalog = Import-PowerShellDataFile (Join-Path $PSScriptRoot 'Projects.psd1')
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
$previousProfile = $env:LION_ARCADE_PROFILE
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

try {
	$env:LION_ARCADE_REPORT=$report
	$env:LION_ARCADE_PROFILE=Join-Path $run 'Profile'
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
		Play @(@{wait=3.2},(Action 'Enter'),@{wait=0.26})
		Require ((Read-State).Screen -eq 'Play') 'Entering the default mode failed.'
		& $verify
		Capture $showcase
		$peak=Read-State
		Require ($peak.PeakEntities -gt 0 -and $peak.FrameAtPeakMs -gt 0) 'No gameplay timings observed.'
		if ($afterCapture) { & $afterCapture }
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
	$env:LION_ARCADE_PROFILE=$previousProfile
}
