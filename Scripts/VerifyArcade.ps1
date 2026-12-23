param(
	[Parameter(Mandatory)][ValidateRange(1,10)][int]$Game,
	[string]$PlayerDirectory, [string]$OutputDirectory, [string]$ExportDirectory,
	[switch]$Campaign, [switch]$Presentation
)
$ErrorActionPreference = 'Stop'
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$catalog = Import-PowerShellDataFile (Join-Path $PSScriptRoot 'Arcade/Projects.psd1')
$title = $catalog.Titles[$Game - 1]
$slug = '{0:00}-{1}' -f $Game, $title.ToLowerInvariant().Replace(' ', '-')
$project = Join-Path $repo "Games/$slug"
if (-not $OutputDirectory) {
	$OutputDirectory = Join-Path $repo ("Build/Verification/Arcade/$slug-" + [Guid]::NewGuid().ToString('N').Substring(0, 8))
}
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null

function Invoke-Mane([string]$configuration, [string]$arguments, [string]$log) {
	$exe = Join-Path $repo "Build/Bin/$configuration/Mane/Lion.exe"
	$build = Start-Process -FilePath $exe -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru `
		-RedirectStandardOutput (Join-Path $OutputDirectory "$log.log") -RedirectStandardError (Join-Path $OutputDirectory "$log.err")
	if ($build.ExitCode) { throw "Mane failed ($configuration, $log). See $OutputDirectory." }
}
if (-not $PlayerDirectory) {
	foreach ($configuration in 'Debug', 'Release') {
		Invoke-Mane $configuration "--compile-project `"$project`"" "Compile-$configuration"
	}
	$exports = if ($ExportDirectory) { [IO.Path]::GetFullPath($ExportDirectory) } else { Join-Path $OutputDirectory 'Export' }
	Invoke-Mane 'Shipping' "--export-windows `"$project`" `"$exports`"" 'Export-Shipping'
	$PlayerDirectory = Join-Path $exports $title
}
$executable = Join-Path ([IO.Path]::GetFullPath($PlayerDirectory)) "$title.exe"
if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) { throw "Missing player: $executable" }

Add-Type -AssemblyName System.Drawing
if (-not ('ArcadeOwnedWindow' -as [type])) {
	Add-Type @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public static class ArcadeOwnedWindow
{
	public delegate bool Callback(IntPtr window, IntPtr argument);
	[StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
	[StructLayout(LayoutKind.Sequential)] public struct Point { public int X, Y; }
	[DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr window, out Rect rectangle);
	[DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr window, ref Point point);
	[DllImport("user32.dll")] public static extern bool GetCursorPos(out Point point);
	[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
	[DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point point);
	[DllImport("user32.dll")] public static extern bool EnumWindows(Callback callback, IntPtr argument);
	[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr window, out uint owner);
	[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr window, StringBuilder text, int count);
	[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, out Rect rectangle);
	[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr window, int command);
	[DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
	[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, uint message, UIntPtr key, IntPtr flags);
	[DllImport("user32.dll")] public static extern uint MapVirtualKey(uint key, uint type);
}
"@
}
$script:player = $null
$script:window = [IntPtr]::Zero
$script:launchCount = 0
$report = Join-Path $OutputDirectory 'State.json'
$held = [Collections.Generic.HashSet[int]]::new()
$script:heavy = $null
$saveReport = $env:LION_ARCADE_REPORT
$savePath = $env:LION_ARCADE_SAVE_DIRECTORY

function Check($condition, [string]$message) { if (-not $condition) { throw $message } }
function RestoreWindow {
	[ArcadeOwnedWindow]::ShowWindow($script:window, 9) | Out-Null
	[ArcadeOwnedWindow]::SetWindowPos($script:window, [IntPtr](-1), 12, 24, 0, 0, 0x41) | Out-Null
}
function Key([int]$code, [bool]$down) {
	if ($script:player.HasExited) { return }
	$owner = [uint32]0
	[ArcadeOwnedWindow]::GetWindowThreadProcessId($script:window, [ref]$owner) | Out-Null
	Check ($owner -eq $script:player.Id) 'Input must target the owned player.'
	if ($down) { if (-not $held.Add($code)) { return } }
	else { if (-not $held.Remove($code)) { return } }
	$flags = 1 -bor ([ArcadeOwnedWindow]::MapVirtualKey($code, 0) -shl 16)
	if ($code -ge 37 -and $code -le 40) { $flags = $flags -bor 0x1000000 }
	if (-not $down) { $flags = $flags -bor [int]0xC0000000 }
	[ArcadeOwnedWindow]::PostMessage($script:window, $(if ($down) { 0x100 } else { 0x101 }), [UIntPtr]::new([uint32]$code), [IntPtr]$flags) | Out-Null
}
function FreeKeys { foreach ($code in @($held)) { Key $code $false } }
function Tap([int]$code, [int]$milliseconds = 55) {
	Key $code $true; Start-Sleep -Milliseconds $milliseconds; Key $code $false; Start-Sleep -Milliseconds 65
}

function State {
	for ($attempt = 0; $attempt -lt 30; $attempt++) {
		if ($script:player.HasExited) { throw "Player exited early ($($script:player.ExitCode))." }
		try {
			$s = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
			if ($s.Screen) {
				if ($s.PeakEntities -gt 0 -and ($null -eq $script:heavy -or
					$s.PeakEntities -gt $script:heavy.PeakEntities -or
					($s.PeakEntities -eq $script:heavy.PeakEntities -and $s.FrameAtPeakMs -gt $script:heavy.FrameAtPeakMs))) {
					$script:heavy = $s
				}
				return $s
			}
		} catch {}
		Start-Sleep -Milliseconds 20
	}
	throw "Unreadable state report: $report"
}
function Await([scriptblock]$condition, [int]$seconds, [string]$description) {
	$clock = [Diagnostics.Stopwatch]::StartNew()
	do {
		$s = State
		if (& $condition $s) { return $s }
		Start-Sleep -Milliseconds 32
	} while ($clock.Elapsed.TotalSeconds -lt $seconds)
	throw "$description. Last state: $($s | ConvertTo-Json -Depth 8 -Compress)"
}
function Screen([string]$screen, [int]$seconds = 6) {
	Await { param($s) $s.Screen -eq $screen } $seconds "Expected screen $screen"
}
function Capture([string]$name) {
	RestoreWindow
	Start-Sleep -Milliseconds 60
	$rectangle = [ArcadeOwnedWindow+Rect]::new()
	[ArcadeOwnedWindow]::GetWindowRect($script:window, [ref]$rectangle) | Out-Null
	$image = [Drawing.Bitmap]::new($rectangle.Right - $rectangle.Left, $rectangle.Bottom - $rectangle.Top)
	$graphics = [Drawing.Graphics]::FromImage($image)
	try {
		$graphics.CopyFromScreen($rectangle.Left, $rectangle.Top, 0, 0, $image.Size)
		$image.Save((Join-Path $OutputDirectory "$name.png"))
	}
	finally { $graphics.Dispose(); $image.Dispose() }
}
function CuePixels([string]$name) {
	$image = [Drawing.Bitmap]::new((Join-Path $OutputDirectory "$name.png"))
	try {
		$count = 0
		for ($y = [int]($image.Height * 0.60); $y -lt $image.Height * 0.66; $y++) {
			for ($x = [int]($image.Width * 0.38); $x -lt $image.Width * 0.62; $x++) {
				$c = $image.GetPixel($x, $y)
				if ($c.R -gt 210 -and $c.G -gt 210 -and $c.B -gt 210) { $count++ }
			}
		}
		return $count
	}
	finally { $image.Dispose() }
}
function Launch {
	if (Test-Path -LiteralPath $report) { [IO.File]::Delete($report) }
	$script:window = [IntPtr]::Zero
	$script:launchCount++
	$script:player = Start-Process -FilePath $executable -WorkingDirectory $OutputDirectory -WindowStyle Hidden -PassThru `
		-RedirectStandardOutput (Join-Path $OutputDirectory "Runtime-$script:launchCount.log") `
		-RedirectStandardError (Join-Path $OutputDirectory "Runtime-$script:launchCount.err")
	$null = $script:player.Handle
	$clock = [Diagnostics.Stopwatch]::StartNew()
	do {
		[ArcadeOwnedWindow]::EnumWindows({
			param($candidate, $argument)
			$owner = [uint32]0
			[ArcadeOwnedWindow]::GetWindowThreadProcessId($candidate, [ref]$owner) | Out-Null
			if ($owner -ne $script:player.Id) { return $true }
			$caption = [Text.StringBuilder]::new(256)
			[ArcadeOwnedWindow]::GetWindowText($candidate, $caption, $caption.Capacity) | Out-Null
			if ($caption.ToString() -ne $title) { return $true }
			$script:window = $candidate
			return $false
		}, [IntPtr]::Zero) | Out-Null
		if ($script:window -eq [IntPtr]::Zero) { Start-Sleep -Milliseconds 40 }
	} while ($script:window -eq [IntPtr]::Zero -and -not $script:player.HasExited -and $clock.Elapsed.TotalSeconds -lt 12)
	Check ($script:window -ne [IntPtr]::Zero) "Owned window for $title did not start."
	RestoreWindow
	$clock.Restart()
	while (-not (Test-Path -LiteralPath $report) -and -not $script:player.HasExited -and $clock.Elapsed.TotalSeconds -lt 12) {
		Start-Sleep -Milliseconds 100
	}
	if (-not (Test-Path -LiteralPath $report)) { Capture 'StartupFailure' }
	Screen 'Menu' | Out-Null
}
function Quit {
	RestoreWindow
	Tap 27
	if (-not $script:player.WaitForExit(2000)) { Tap 27 }
	Check ($script:player.WaitForExit(6000)) 'Player timed out during shutdown.'
	Check ($script:player.ExitCode -eq 0) "Player exited with code $($script:player.ExitCode)."
}
function Verify-PaddleDuel {
	Tap 40; Tap 40; Tap 13
	$local = Screen 'Play'
	Check ($local.Mode -eq 2) 'Local mode failed to start.'
	Capture 'Serve'
	Key 87 $true; Key 38 $true
	Start-Sleep -Milliseconds 260
	FreeKeys
	$moved = State
	Check ($moved.Game.Left -gt 40 -and $moved.Game.Right -gt 40) 'Independent paddles failed to move.'
	Tap 80
	$p = Screen 'Pause'
	Start-Sleep -Milliseconds 220
	Check ([Math]::Abs((State).Game.X - $p.Game.X) -lt 0.1) 'Native puck moved while paused.'
	Capture 'Pause'
	Tap 80; $null = Screen 'Play'
	$null = Await { param($s) $s.Game.Returns -ge 1 } 6 'No native paddle return'
	Capture 'Rally'
	Check ((CuePixels 'Serve') -gt 80 -and (CuePixels 'Rally') -lt 30) 'The serve cue did not visually clear when its text became empty.'
	Tap 80; $null = Screen 'Pause'; Capture 'Pause-Rally'; Tap 80; $null = Screen 'Play'
	Check ((CuePixels 'Pause') -eq (CuePixels 'Pause-Rally')) 'The active serve cue drew through the pause card.'
	$null = Await { param($s) $s.Game.Rails -ge 1 } 8 'No native rail reflection'
	Key 83 $true; Key 40 $true
	$null = Await { param($s) $s.Game.Left -lt 26 -and $s.Game.Right -lt 26 } 6 'Paddles did not return toward center'
	FreeKeys
	$s = Screen 'Result' 85
	Check ([Math]::Max($s.Game.Amber, $s.Game.Ice) -eq 11) 'Match did not end at eleven.'
	Capture 'Result'
	Tap 13; $s = Screen 'Play'
	Check ($s.Game.Amber -eq 0 -and $s.Game.Ice -eq 0 -and $s.Mode -eq 2) 'Scene reload did not reset scores and preserve mode.'
	foreach ($mode in 0..1) {
		ReturnToTitle
		if ($mode -eq 1) { Tap 40 }
		Tap 13; $s = Screen 'Play'
		Check ($s.Mode -eq $mode) "Solo mode $mode failed to start."
		$null = Await { param($s) [Math]::Abs($s.Game.Right) -gt 15 } 6 "CPU did not track in mode $mode"
	}
}
function ReturnToTitle {
	Tap 80; $null = Screen 'Pause'
	Tap 40; Tap 40; Tap 13; $null = Screen 'Menu'
}

. (Join-Path $PSScriptRoot 'Arcade/DriveArcade.ps1')
. (Join-Path $PSScriptRoot 'Arcade/DriveSecondSet.ps1')

try {
	$env:LION_ARCADE_REPORT = $report
	$env:LION_ARCADE_SAVE_DIRECTORY = Join-Path $OutputDirectory 'Save'
	Launch
	Capture 'Title'
	if ($Presentation) {
		Tap 13; $null = Screen 'Play'
		Capture 'Play'
		Tap 80; $null = Screen 'Pause'
		Capture 'Pause'
		Tap 80; $null = Screen 'Play'
	}
	else {
		switch ($Game) {
			1 { Verify-PaddleDuel }
			2 { Verify-ShardBreaker }
			3 { Verify-Coil }
			4 { Verify-RicochetTanks }
			5 { Verify-LastStand }
			6 { Verify-SoftTouchdown }
			7 { Verify-DriftRocks }
			8 { Verify-CityShield }
			9 { Verify-Crossing }
			10 { Verify-SwarmFormation }
		}
	}
	if ((State).Screen -eq 'Play') { ReturnToTitle }
	Quit
	Check ($script:heavy.PeakEntities -gt 0 -and $script:heavy.FrameAtPeakMs -gt 0) 'No live frame measurements.'
	$script:heavy | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $OutputDirectory 'Peak.json') -Encoding UTF8
	Write-Host "$title passed. Peak entities $($script:heavy.PeakEntities), callback interval at peak $([Math]::Round($script:heavy.FrameAtPeakMs, 2)) ms. $OutputDirectory"
}
finally {
	if ($script:player -and -not $script:player.HasExited) {
		FreeKeys
		Stop-Process -Id $script:player.Id
	}
	$env:LION_ARCADE_REPORT = $saveReport
	$env:LION_ARCADE_SAVE_DIRECTORY = $savePath
}
