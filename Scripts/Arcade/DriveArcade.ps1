function Drive([int]$negative, [int]$positive, [double]$difference, [double]$dead) {
	Key $negative ($difference -lt -$dead)
	Key $positive ($difference -gt $dead)
}
function Reflect([double]$x, [double]$side) {
	$width = 2 * $side
	$shifted = (($x + $side) % (2 * $width) + 2 * $width) % (2 * $width)
	return $(if ($shifted -le $width) { $shifted - $side } else { 3 * $side - $shifted })
}
function UntilResult([int]$seconds, [scriptblock]$control, [string]$label) {
	$clock = [Diagnostics.Stopwatch]::StartNew()
	do {
		$s = State
		if ($s.Screen -eq 'Result') { FreeKeys; return $s }
		Check ($s.Screen -eq 'Play') "$label left play unexpectedly."
		& $control $s.Game
		Start-Sleep -Milliseconds 18
	} while ($clock.Elapsed.TotalSeconds -lt $seconds)
	FreeKeys
	throw "$label did not reach a result. $($s | ConvertTo-Json -Depth 8 -Compress)"
}
function Verify-ShardBreaker {
	Tap 13; $s = Screen 'Play'
	Check ($s.Game.Bank -eq 1 -and $s.Game.Minerals -eq 28 -and $s.Game.Cells -eq 5) 'Survey bank did not initialize.'
	Start-Sleep -Milliseconds 320
	Tap 32
	$s = Await { param($s) $s.Game.Crushed -gt 0 -and $s.Game.Ends -gt 0 } 8 'No mineral removal and contact end'
	Check ($s.Game.Speed -gt 585 -and $s.Game.Begins -ge $s.Game.Crushed -and $s.OneShots -gt 1) 'Contact, pace changes or audio one-shots did not reach the player.'
	Capture 'Fracture'
	$clock = [Diagnostics.Stopwatch]::StartNew()
	$best = 28
	$bank = 1
	$budget = if ($Campaign) { 310 } else { 120 }
	$plannedReturn = -1
	$script:aimOffset = 0
	while ($clock.Elapsed.TotalSeconds -lt $budget) {
		$s = State
		if ($s.Screen -eq 'Result' -or (-not $Campaign -and $s.Game.Bank -gt 1)) { break }
		$g = $s.Game
		if ($g.Bank -ne $bank) { $bank = $g.Bank; $best = $g.Minerals; Capture "Bank-$bank" }
		if ($g.Minerals -lt $best) { $best = $g.Minerals; Write-Host "Bank $bank has $best minerals left." }
		if (-not $g.Flying) {
			$target = @($g.Targets | Sort-Object { $_[1] }, { $_[0] })[0]
			$sign = if ($target[0] -lt 0) { -1 } else { 1 }
			$launchX = $target[0] - $sign * (($target[1] + 162) * 0.38 + 13)
			$errorX = $launchX - $g.Paddle
			if ([Math]::Abs($errorX) -gt 15) { Drive 37 39 $errorX 15 }
			else {
				Drive 37 39 $sign 0
				Tap 13 26
				FreeKeys
			}
			Start-Sleep -Milliseconds 20
			continue
		}
		if ($g.Vy -lt -30) {
			$impact = Reflect ($g.X + $g.Vx * [Math]::Max(0, ($g.Y + 195) / -$g.Vy)) 553
			if ($g.Returns -ne $plannedReturn) {
				$plannedReturn = $g.Returns
				$targets = @($g.Targets | Sort-Object { [Math]::Abs($_[0] - $impact) + 0.3 * $_[1] })
				if ($targets.Count) {
					$script:aimOffset = [Math]::Atan2($targets[0][0] - $impact, $targets[0][1] + 195) / 1.04 * 73
				}
			}
			$wish = [Math]::Max(-492.0, [Math]::Min(492.0, $impact - $script:aimOffset))
			Drive 37 39 ($wish - $g.Paddle) 10
		}
		elseif ($g.Vy -gt 30) {
			$ceiling = 242.0
			foreach ($target in $g.Targets) {
				$height = $target[1] - 28
				if ($height -lt $g.Y -or $height -ge $ceiling) { continue }
				$crossing = Reflect ($g.X + $g.Vx * (($height - $g.Y) / $g.Vy)) 553
				if ([Math]::Abs($target[0] - $crossing) -lt 52) { $ceiling = $height }
			}
			$landing = Reflect ($g.X + $g.Vx * ((2 * $ceiling - $g.Y + 195) / $g.Vy)) 553
			Drive 37 39 ([Math]::Max(-492.0, [Math]::Min(492.0, $landing)) - $g.Paddle) 20
		}
		Start-Sleep -Milliseconds 18
	}
	FreeKeys
	$s = State
	Check ($s.Game.Returns -gt 0) 'The skiff did not redirect a descending sphere.'
	if ($Campaign) {
		Check ($s.Result -eq 'CORE RECOVERED' -and $s.Game.Bank -eq 3 -and $s.Game.Minerals -eq 0) "The full salvage circuit did not clear. $($s | ConvertTo-Json -Depth 5 -Compress)"
	}
	else {
		Check ($s.Game.Bank -gt 1) "The first mineral bank did not clear. Last state $($s | ConvertTo-Json -Depth 5 -Compress)"
		Capture 'NextBank'
		$s = UntilResult 52 {
			param($g)
			if (-not $g.Flying) { FreeKeys; Tap 32 }
			else { Drive 37 39 ($(if ($g.X -gt 0) { -490 } else { 490 }) - $g.Paddle) 15 }
		} 'Shard Breaker cell loss'
		Check ($s.Result -eq 'SALVAGE LOST' -and $s.Game.Cells -eq 0) 'Cell depletion did not end the circuit.'
	}
	Capture 'Result'
	Tap 13; $s = Screen 'Play'
	Check ($s.Game.Cells -eq 5 -and $s.Game.Bank -eq 1 -and $s.Game.Crushed -eq 0) 'Retry did not reset the circuit.'
}

if (-not ('ArcadeCoilRoute' -as [type])) {
	Add-Type @"
using System;
using System.Collections.Generic;
public static class ArcadeCoilRoute
{
	public static int Next(int[] body, int direction, int target)
	{
		bool[] blocked = new bool[336];
		bool[] seen = new bool[336 * 4];
		for (int i = 1; i < body.Length - 1; i++) blocked[body[i]] = true;
		var queue = new Queue<int[]>();
		queue.Enqueue(new[] {body[0], direction, -1});
		while (queue.Count > 0)
		{
			int[] s = queue.Dequeue();
			for (int d = 0; d < 4; d++)
			{
				if ((d + 2) % 4 == s[1]) continue;
				int x = s[0] % 24 + (d == 0 ? 1 : d == 2 ? -1 : 0);
				int y = s[0] / 24 + (d == 1 ? 1 : d == 3 ? -1 : 0);
				if ((uint)x >= 24 || (uint)y >= 14) continue;
				int p = x + 24 * y;
				if (blocked[p] || seen[p * 4 + d]) continue;
				int first = s[2] == -1 ? d : s[2];
				if (p == target) return first;
				seen[p * 4 + d] = true;
				queue.Enqueue(new[] {p, d, first});
			}
		}
		return direction;
	}
}
"@
}
function Verify-Coil {
	Tap 13; $s = Screen 'Play'
	Check ($s.Game.Best -eq 0 -and $s.Game.Cells.Count -eq 4) 'Coil did not start with fresh records and a four-cell body.'
	$clock = [Diagnostics.Stopwatch]::StartNew()
	$tick = -1
	while ($clock.Elapsed.TotalSeconds -lt 95) {
		$s = State; $g = $s.Game
		if ($g.Nodes -ge 4 -or $s.Screen -eq 'Result') { break }
		if ($g.Steps -ne $tick) {
			$tick = $g.Steps
			$next = [ArcadeCoilRoute]::Next([int[]]$g.Cells, $g.Direction, $g.Node)
			if ($next -ne $g.Direction) { Tap (@(39,38,37,40)[$next]) 24 }
		}
		Start-Sleep -Milliseconds 22
	}
	Check ($s.Screen -eq 'Play' -and $g.Nodes -ge 4 -and $g.Cells.Count -ge 8 -and $g.Level -ge 2 -and $g.Interval -lt 0.27) 'Fixed-clock growth or speed progression failed.'
	$best = $g.Best
	Capture 'SignalLevel2'
	$s = Screen 'Result' 10
	Check ($s.Result -eq 'COIL BURNOUT' -and $s.Game.Failure) 'Coil failed to stop at a lethal cell.'
	$best = $s.Game.Best
	Capture 'Result'
	Tap 40; Tap 13; $null = Screen 'Menu'
	Quit
	Launch
	Tap 13; $s = Screen 'Play'
	Check ($s.Game.Best -eq $best -and $s.Game.Nodes -eq 0) 'A fresh process did not restore the high score.'
	Capture 'PersistedRecord'
	ReturnToTitle
	Tap 40; Tap 13; $s = Screen 'Play'
	Check ($s.Mode -eq 1 -and $s.Game.Best -eq 0 -and $s.Game.Interval -lt 0.27) 'Reactor did not retain its own record and pace.'
	Capture 'Reactor'
}
function Verify-RicochetTanks {
	Tap 40; Tap 13; $s = Screen 'Play'
	Check ($s.Mode -eq 1 -and $s.Game.Cover -eq 3) 'Local range did not start.'
	$null = Await { param($s) $s.Game.Ready } 8 'Tank round countdown did not finish'
	Key 87 $true; Key 40 $true
	$null = Await { param($s) $s.Game.Ay -gt 54 -and $s.Game.By -lt -54 } 5 'Split tank drive failed'
	FreeKeys
	Key 83 $true; Key 38 $true
	$null = Await { param($s) $s.Game.Ay -lt 9 -and $s.Game.By -gt -9 } 5 'Both tanks did not return toward center'
	FreeKeys
	Key 68 $true
	$null = Await { param($s) $s.Game.Stops -gt 0 } 8 'The rotated sweep did not stop the hull against cover'
	FreeKeys
	Key 65 $true
	$null = Await { param($s) $s.Game.Ax -lt -400 } 8 'The hull could not reverse away from cover'
	FreeKeys
	Key 81 $true; Key 32 $true
	$s = Await { param($s) $s.Game.Shots -gt 2 -and $s.Game.Bounces -gt 1 -and [Math]::Abs($s.Game.Aim) -gt 30 } 12 'No rotating turret or wall ricochet'
	FreeKeys
	Capture 'Ricochet'
	$s = UntilResult 65 {
		param($g)
		if (-not $g.Ready -or $g.Ending) { FreeKeys; return }
		$dx = $g.Bx - $g.Ax
		$angle = [Math]::Atan2(($g.By - $g.Ay), $dx) * 180 / [Math]::PI
		$errorAngle = [Math]::IEEERemainder($angle - $g.Aim, 360)
		if ([Math]::Abs($errorAngle) -gt 5) {
			Drive 69 81 $errorAngle 4
			Key 83 $false; Key 87 $false; Key 32 $false
		}
		else {
			Key 69 $false; Key 81 $false
			$aimY = $g.By - [Math]::Tan($g.Aim * [Math]::PI / 180) * $dx
			$errorY = $aimY - $g.Ay
			Drive 83 87 $errorY 9
			Key 32 ([Math]::Abs($errorY) -lt 18)
		}
	} 'Ricochet Tanks match'
	Check ($s.Game.Amber -eq 3 -and $s.Game.Broken -gt 0 -and $s.Game.Hits -ge 9 -and $s.Game.OwnerContacts -eq 0) 'Match did not verify cover, hit count and owner filtering.'
	Capture 'Result'
	Tap 13; $s = Screen 'Play'
	Check ($s.Game.Round -eq 1 -and $s.Game.AmberCells -eq 3 -and $s.Game.JadeCells -eq 3) 'Match retry did not restore health.'
}
function Verify-LastStand {
	Tap 13; $s = Screen 'Play'
	Check ($s.Game.Alive -eq 55 -and $s.Game.Shields -eq 48) 'Opening formation and shields did not initialize.'
	Capture 'Formation'
	Key 32 $true
	$clock = [Diagnostics.Stopwatch]::StartNew()
	$seenBonus = $false
	$wave = 1
	$budget = if ($Campaign) { 260 } else { 160 }
	while ($clock.Elapsed.TotalSeconds -lt $budget) {
		$s = State; $g = $s.Game
		if ($s.Screen -eq 'Result' -or (-not $Campaign -and $g.Wave -gt 1)) { break }
		if ($g.Wave -ne $wave) { $wave = $g.Wave; Capture "Wave-$wave" }
		if ($g.Courier -and -not $seenBonus -and $g.CourierX -gt -445 -and $g.CourierX -lt 425) {
			$wish = $g.CourierX + 106
		}
		else {
			$speed = 74 + $g.Wave * 16 + (55 - $g.Alive) * 2
			$targets = @(0..10 | Where-Object { $g.Columns[$_] -gt 0 } | ForEach-Object {
				$height = 173 - ($g.Columns[$_] - 1) * 42 + $g.MarchY
				$travel = [Math]::Max(0.0, ($height + 201) / 1060.0)
				$x = ($_ - 5) * 64 + $g.MarchX + $g.Direction * $speed * ($travel + 0.022)
				[pscustomobject]@{ X = $x; Risk = [Math]::Abs($g.X - $x) - 21 * $g.Columns[$_] }
			} | Sort-Object Risk)
			$wish = if ($targets.Count) { $targets[0].X } else { 0 }
		}
		$seenBonus = $g.Bonus -gt 0
		Drive 37 39 ([Math]::Max(-525.0, [Math]::Min(525.0, $wish)) - $g.X) 11
		Start-Sleep -Milliseconds 20
	}
	FreeKeys
	Check ($s.Game.Wave -gt 1 -and $s.Game.Hits -ge 55 -and $s.Game.Drops -ge 1 -and $s.Game.Erosion -gt 0 -and $s.Game.Queries -gt 0) "Did not clear the marching formation through destructible shielding. $($s | ConvertTo-Json -Depth 5 -Compress)"
	if ($Campaign) {
		Check ($s.Result -eq 'RELAY SECURED' -and $s.Game.Alive -eq 0 -and $s.Game.Wave -eq 3) "The full relay defense failed. $($s | ConvertTo-Json -Depth 5 -Compress)"
	}
	else {
		Capture 'Wave2'
		$s = Screen 'Result' 95
		Check ($s.Result -in 'RELAY LOST','RELAY OVERRUN') 'An unattended relay should fall.'
	}
	Capture 'Result'
	Tap 13; $s = Screen 'Play'
	Check ($s.Game.Wave -eq 1 -and $s.Game.Alive -eq 55 -and $s.Game.Cells -eq 5) 'Retry did not rebuild the opening formation.'
}
