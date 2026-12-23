function ResetArcadeRun {
	$s = State
	if ($s.Screen -eq 'Result') { Tap 13 }
	else {
		Tap 80; $null = Screen 'Pause'
		Tap 40; Tap 13
	}
	Screen 'Play'
}

function Verify-SoftTouchdown {
	Tap 13; $start = Screen 'Play'
	Check ($start.Game.Hulls -eq 3 -and -not $start.Game.Descending) 'Initial landing clearance is missing.'
	Capture 'Clearance'
	Tap 13
	$null = Await { param($s) $s.Game.Descending -and $s.Game.Vy -lt -74 } 8 'Native gravity did not accelerate the lander'
	Tap 88
	$null = Await { param($s) $s.Game.Brakes -eq 1 } 5 'Native braking pulse did not fire'
	$clock = [Diagnostics.Stopwatch]::StartNew()
	do {
		$s = State
		$g = $s.Game
		if (-not $g.Descending -or $s.Screen -ne 'Play') { break }
		$speed = -$g.Vy
		$height = $g.Y + 193
		$need = $speed -gt 57 -and $height -lt (($speed * $speed - 67 * 67) / 560 + 24)
		Key 87 $need
		Start-Sleep -Milliseconds 16
	} while ($clock.Elapsed.TotalSeconds -lt 16)
	FreeKeys
	Check ($s.Game.Burns -gt 0 -and $s.Game.Landings -eq 1 -and $s.Game.Site -eq 2) "The safe approach did not advance. $($s | ConvertTo-Json -Depth 5 -Compress)"
	Capture 'SecondSite'
	Tap 13
	$crash = Await { param($s) $s.Game.Crashes -eq 1 -and -not $s.Game.Descending } 12 'Hard impact did not lead to a retry'
	Check ($crash.Game.Hulls -eq 2 -and $crash.Game.Site -eq 2) 'Crash changed the site or did not consume a hull.'
	Capture 'Retry'
	$reset = ResetArcadeRun
	Check ($reset.Game.Site -eq 1 -and $reset.Game.Hulls -eq 3) 'Scene restart did not restore the original contract.'
}

function Verify-DriftRocks {
	Tap 13; $s = Screen 'Play'
	Check ($s.Game.Ore -eq 3) 'The first sector did not spawn the expected ore.'
	Key 32 $true
	$s = Await { param($s) $s.Game.Splits -gt 0 -and $s.Game.Ore -gt 3 } 8 'The cutter failed to split a native ore body'
	FreeKeys
	Capture 'OreSplit'
	Key 87 $true
	$s = Await { param($s) $s.Game.Speed -gt 130 -and $s.Game.Thrust -gt 0 } 6 'The cutter did not accelerate'
	FreeKeys
	$coast = $s.Game.Y
	$null = Await { param($s) $s.Game.Y -gt $coast + 28 -and $s.Game.Speed -gt 45 } 5 'The ship stopped when thrust ended'
	Tap 88
	$s = Await { param($s) $s.Game.Jumps -eq 1 -and $s.Game.JumpQueries -ge 1 } 5 'No safety-checked jump was performed'
	Capture 'SafeJump'
	Key 87 $true
	$s = Await { param($s) $s.Game.Wraps -gt 0 -and $s.Game.Saucer } 10 'Wraparound or the saucer crossing did not occur'
	FreeKeys
	Capture 'Saucer'
	$reset = ResetArcadeRun
	Check ($reset.Game.Hulls -eq 4 -and $reset.Game.Splits -eq 0) 'Convoy restart did not restore clean sector state.'
}

function WindowClick([double]$gameX, [double]$gameY) {
	$owner = [uint32]0
	[ArcadeOwnedWindow]::GetWindowThreadProcessId($script:window, [ref]$owner) | Out-Null
	Check ($owner -eq $script:player.Id) 'Pointer input must target the owned player.'
	RestoreWindow
	$rect = [ArcadeOwnedWindow+Rect]::new()
	$origin = [ArcadeOwnedWindow+Point]::new()
	$prior = [ArcadeOwnedWindow+Point]::new()
	Check ([ArcadeOwnedWindow]::GetClientRect($script:window,[ref]$rect)) 'Cannot locate the client frame.'
	Check ([ArcadeOwnedWindow]::ClientToScreen($script:window,[ref]$origin)) 'Cannot locate the game on screen.'
	Check ([ArcadeOwnedWindow]::GetCursorPos([ref]$prior)) 'Cannot read the original pointer position.'
	$point = [ArcadeOwnedWindow+Point]::new()
	$point.X = [int](($gameX / 1280 + 0.5) * $rect.Right)
	$point.Y = [int]((0.5 - $gameY / 720) * $rect.Bottom)
	$flags = [IntPtr]($point.X -bor ($point.Y -shl 16))
	$point.X += $origin.X; $point.Y += $origin.Y
	Check ([ArcadeOwnedWindow]::WindowFromPoint($point) -eq $script:window) 'Another window overlaps the test pointer target.'
	try {
		Check ([ArcadeOwnedWindow]::SetCursorPos($point.X,$point.Y)) 'Could not position the pointer over the test window.'
		[ArcadeOwnedWindow]::PostMessage($script:window, 0x201, [UIntPtr]::new([uint32]1), $flags) | Out-Null
		Start-Sleep -Milliseconds 85
		[ArcadeOwnedWindow]::PostMessage($script:window, 0x202, [UIntPtr]::Zero, $flags) | Out-Null
		$s = State
		Check ($s.Game.Input -eq 2 -and [Math]::Abs($s.Game.AimX - $gameX) -lt 18 -and [Math]::Abs($s.Game.AimY - $gameY) -lt 18) 'Native pointer coordinates did not reach the reticle.'
	}
	finally { [ArcadeOwnedWindow]::SetCursorPos($prior.X,$prior.Y) | Out-Null }
}

function Verify-CityShield {
	Tap 13; $s = Screen 'Play'
	$null = Await { param($s) $s.Game.Ready -and $s.Game.Spawned -ge 3 } 8 'The clustered opening salvo did not appear'
	WindowClick -278 148
	$s = Await { param($s) $s.Game.Chains -gt 0 -and $s.Game.NativeQueries -gt 0 } 8 'No neighboring meteor was deflected by a chain shield'
	Capture 'Deflection'
	$clock = [Diagnostics.Stopwatch]::StartNew()
	$launched = -1
	$wave = 1
	$budget = if ($Campaign) { 100 } else { 28 }
	do {
		$s = State
		$g = $s.Game
		if ($s.Screen -eq 'Result' -or (-not $Campaign -and $g.Wave -gt 1)) { break }
		if ($g.Wave -ne $wave) { $wave = $g.Wave; Capture "Squall-$wave" }
		if ($g.Meteors.Count -gt 0 -and $g.Charges -gt 0 -and $g.Spawned -ne $launched) {
			$m = $g.Meteors[0]
			WindowClick ($m.X * 0.75 + $m.Tx * 0.25) ([Math]::Max(-149.0, $m.Y - 106))
			$launched = $g.Spawned
		}
		Start-Sleep -Milliseconds 180
	} while ($clock.Elapsed.TotalSeconds -lt $budget)
	if ($Campaign) {
		Check ($s.Result -eq 'HARBOR SECURED' -and $s.Game.Wave -eq 3 -and $s.Game.Districts -gt 0) "The full harbor defense failed. $($s | ConvertTo-Json -Depth 4 -Compress)"
		Capture 'Victory'
	}
	else {
		Check ($s.Game.Wave -eq 2 -and $s.Game.Intercepts -ge 2 -and $s.Game.Districts -gt 0) 'The opening squall did not replenish the array.'
		Capture 'SecondSquall'
		$null = Await { param($s) $s.Game.Damage -gt 0 } 14 'An uninterrupted fragment did not damage a district'
	}
	$reset = ResetArcadeRun
	Check ($reset.Game.Wave -eq 1 -and $reset.Game.Districts -eq 3 -and $reset.Game.Damage -eq 0) 'City retry did not restore all districts.'
}

function Verify-Crossing {
	Tap 13; $s = Screen 'Play'
	$clock = [Diagnostics.Stopwatch]::StartNew()
	do {
		$s = State; $g = $s.Game
		if ($g.Total -gt 0 -or $s.Screen -eq 'Result') { break }
		if (-not $g.Ready -or $g.Hopping) { Start-Sleep -Milliseconds 32; continue }
		$next = $g.Row + 1
		$lanes = @($g.Lanes | Where-Object Row -eq $next)
		$stepUp = $false
		if ($next -le 3) {
			$near = @($lanes | Where-Object { [Math]::Abs($_.X + $_.Speed * 0.18 - $g.X) -lt ($_.Width / 2 + 21) })
			$stepUp = $near.Count -eq 0
		}
		elseif ($next -eq 4) { $stepUp = $true }
		elseif ($next -le 7) {
			$near = @($lanes | Where-Object { [Math]::Abs($_.X + $_.Speed * 0.15 - $g.X) -lt ($_.Width / 2 - 20) })
			$stepUp = $near.Count -gt 0
		}
		else {
			$dock = [Math]::Round($g.X / 224) * 224
			$stepUp = [Math]::Abs($dock - $g.X) -lt 49
		}
		if ($stepUp) { Tap 38 58 }
		elseif ($g.Row -eq 4 -and $lanes.Count -gt 0) {
			$nearest = @($lanes | Sort-Object { [Math]::Abs($_.X - $g.X) })[0]
			Tap $(if ($nearest.X -gt $g.X) { 39 } else { 37 }) 50
		}
		else { Start-Sleep -Milliseconds 27 }
	} while ($clock.Elapsed.TotalSeconds -lt 75)
	Check ($s.Game.Total -ge 1 -and $s.Game.Carried -gt 0 -and $s.Game.Triggers -gt 0) "No delivery through a moving raft and registered mooring. $($s | ConvertTo-Json -Depth 2 -Compress)"
	Capture 'Docked'
	$timeout = Await { param($s) $s.Game.Cause -eq 'TIME EXPIRED' } 39 'The next route did not expire at the time limit'
	Check ($timeout.Game.Total -ge 1 -and $timeout.Game.Attempts -lt 5) 'A timeout did not consume an attempt while keeping deliveries.'
	$reset = ResetArcadeRun
	Check ($reset.Game.Route -eq 1 -and $reset.Game.Total -eq 0 -and $reset.Game.Attempts -eq 5) 'Crossing restart did not reset the route.'
}

function Verify-SwarmFormation {
	Tap 13; $s = Screen 'Play'
	Check ($s.Game.Alive -eq 24) 'The first swarm did not launch at full strength.'
	$null = Await { param($s) $s.Game.Entries -eq 24 } 11 'The curved entry flight did not settle'
	Capture 'Formation'
	$s = Await { param($s) $s.Game.Captures -gt 0 -and $null -ne $s.Game.CarrierX } 15 'The tractor did not capture a reserve craft'
	Capture 'Capture'
	Key 32 $true
	$clock = [Diagnostics.Stopwatch]::StartNew()
	do {
		$s = State; $g = $s.Game
		if ($g.Rescues -gt 0 -or $s.Screen -ne 'Play') { break }
		Drive 37 39 ($g.CarrierX - $g.X) 14
		Start-Sleep -Milliseconds 22
	} while ($clock.Elapsed.TotalSeconds -lt 12)
	Check ($s.Game.Dual -and $s.Game.Rescues -eq 1) 'Destroying the carrier did not join the rescued wingmate.'
	Capture 'DualFlight'
	$s = Await { param($s) $s.Game.DoubleVolleys -gt 0 -and $s.Game.Dives -gt 0 } 12 'Paired flight or a dive attack did not occur'
	FreeKeys
	$reset = ResetArcadeRun
	Check ($reset.Game.Hulls -eq 5 -and $reset.Game.Captures -eq 0 -and -not $reset.Game.Dual) 'Sortie restart did not restore the reserve.'
}
