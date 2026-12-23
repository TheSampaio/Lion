param([Parameter(Mandatory = $true)][string]$PlayerDirectory)

$ErrorActionPreference = 'Stop'
$player = [IO.Path]::GetFullPath($PlayerDirectory)
$executable = Join-Path $player 'CSharp Authoring.exe'
$report = Join-Path $player 'Gameplay.report.json'
if (Test-Path -LiteralPath $report) { throw 'Use a fresh exported verification player.' }
$keys = @('LION_SCRIPT_TEST_REPORT', 'LION_SCRIPT_REBIND_REPORT', 'DOTNET_ROOT', 'DOTNET_ROOT_X64', 'DOTNET_MULTILEVEL_LOOKUP', 'PATH')
$previous = @{}
foreach ($key in $keys) { $previous[$key] = [Environment]::GetEnvironmentVariable($key, 'Process') }
$process = $null
try
{
	$env:LION_SCRIPT_TEST_REPORT = $report
	$env:DOTNET_ROOT = Join-Path $player 'MissingSystemRuntime'
	$env:DOTNET_ROOT_X64 = $env:DOTNET_ROOT
	$env:DOTNET_MULTILEVEL_LOOKUP = '0'
	$env:PATH = Join-Path $env:SystemRoot 'System32'
	$process = Start-Process -FilePath $executable -WorkingDirectory $env:TEMP -PassThru -WindowStyle Hidden -RedirectStandardError (Join-Path $player 'Startup.stderr.log')
	$null = $process.Handle
	if (-not $process.WaitForExit(20000)) { throw 'The packaged C# gameplay did not finish its verification callback.' }
	if ($process.ExitCode -ne 0) { throw "Managed player startup failed ($($process.ExitCode)): $(Get-Content (Join-Path $player 'Startup.stderr.log') -Raw)" }
	if (-not (Test-Path -LiteralPath $report)) { throw 'The player did not execute its C# update callback.' }
	$result = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
	if ($result.Position -le 0) { throw 'Managed gameplay did not change the native Transform.' }
	$framework = [IO.Path]::GetFullPath($result.Framework)
	$script = [IO.Path]::GetFullPath($result.Script)
	if (-not $framework.StartsWith((Join-Path $player 'Dotnet\'), [StringComparison]::OrdinalIgnoreCase) -or
		-not $script.StartsWith((Join-Path $player 'Managed\'), [StringComparison]::OrdinalIgnoreCase))
	{
		throw 'The player used a system runtime or a development script assembly instead of its package.'
	}
	Write-Host "C# player passed with app-local runtime: $framework"

	# Runtime rebinding needs a real window: capture a posted K, then hold K again through the rebound action.
	Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class LionPlayerWindow
{
	public delegate bool Callback(IntPtr window, IntPtr argument);
	[DllImport("user32.dll")] public static extern bool EnumWindows(Callback callback, IntPtr argument);
	[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr window, out uint owner);
	[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr window, int command);
	[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, uint message, UIntPtr key, IntPtr flags);
	[DllImport("user32.dll")] public static extern uint MapVirtualKey(uint key, uint type);
	public static IntPtr Find(uint process)
	{
		IntPtr found = IntPtr.Zero;
		EnumWindows((window, argument) => { uint owner; GetWindowThreadProcessId(window, out owner); if (owner == process) { found = window; return false; } return true; }, IntPtr.Zero);
		return found;
	}
	public static void Key(IntPtr window, byte code, bool down)
	{
		int flags = 1 | ((int)MapVirtualKey(code, 0) << 16) | (down ? 0 : unchecked((int)0xC0000000));
		PostMessage(window, down ? 0x100u : 0x101u, (UIntPtr)code, (IntPtr)flags);
	}
}
'@
	$env:LION_SCRIPT_TEST_REPORT = $null
	$rebindReport = Join-Path $player 'Rebind.report.json'
	$env:LION_SCRIPT_REBIND_REPORT = $rebindReport
	$process = Start-Process -FilePath $executable -WorkingDirectory $env:TEMP -PassThru -WindowStyle Hidden -RedirectStandardError (Join-Path $player 'Rebind.stderr.log')
	$null = $process.Handle
	$window = [IntPtr]::Zero
	for ($attempt = 0; $attempt -lt 100 -and $window -eq [IntPtr]::Zero; $attempt++) { Start-Sleep -Milliseconds 100; $window = [LionPlayerWindow]::Find([uint32]$process.Id) }
	if ($window -eq [IntPtr]::Zero) { throw 'The rebinding player window did not appear.' }
	[LionPlayerWindow]::ShowWindow($window, 9) | Out-Null
	Start-Sleep -Milliseconds 1500
	[LionPlayerWindow]::Key($window, 0x4B, $true); Start-Sleep -Milliseconds 150; [LionPlayerWindow]::Key($window, 0x4B, $false); Start-Sleep -Milliseconds 300
	[LionPlayerWindow]::Key($window, 0x4B, $true)
	$finished = $process.WaitForExit(10000)
	[LionPlayerWindow]::Key($window, 0x4B, $false)
	if (-not $finished) { throw 'The rebound action did not respond to the captured key.' }
	$rebind = Get-Content -LiteralPath $rebindReport -Raw | ConvertFrom-Json
	if ($rebind.Device -ne 'Keyboard' -or $rebind.Code -ne 75) { throw "Captured the wrong binding: $($rebind.Device) $($rebind.Code)." }
	Write-Host 'Runtime rebinding captured K and drove the rebound action.'
	$env:LION_SCRIPT_REBIND_REPORT = $null
	$api = Join-Path $player 'Managed\Lion.Engine.dll'
	$disabledApi = $api + '.disabled'
	Move-Item -LiteralPath $api -Destination $disabledApi
	try
	{
		$process = Start-Process -FilePath $executable -WorkingDirectory $env:TEMP -PassThru -WindowStyle Hidden -RedirectStandardError (Join-Path $player 'MissingApi.stderr.log')
		$null = $process.Handle
		if (-not $process.WaitForExit(10000) -or $process.ExitCode -eq 0) { throw 'A missing managed SDK did not fail startup explicitly.' }
		Write-Host 'Missing managed SDK correctly returned a failing player exit code.'
	}
	finally
	{
		if ($process -and -not $process.HasExited) { Stop-Process -Id $process.Id }
		Move-Item -LiteralPath $disabledApi -Destination $api
	}
}
finally
{
	if ($process -and -not $process.HasExited) { Stop-Process -Id $process.Id }
	foreach ($key in $keys) { [Environment]::SetEnvironmentVariable($key, $previous[$key], 'Process') }
}
