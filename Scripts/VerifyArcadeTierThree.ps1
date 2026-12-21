param(
	[Parameter(Mandatory)][ValidateRange(21,30)][int]$Game,
	[string]$ExportDirectory = 'Build/ArcadeCollection-21-30',
	[string]$ShowcaseDirectory = 'Build/ArcadeShowcase-21-30',
	[switch]$CompactRuntime,
	[switch]$SkipExport
)

$verify = {
	switch ($Game) {
		21 {
			Play @((Action 'D' 0.30), (Action 'E' 0.13), @{wait=0.25})
			$mine = (Read-State).Game
			Require ($mine.Gold -ge 1 -and $mine.Digs -ge 1) 'The runner did not collect an ingot and open a hole.'
		}
		22 {
			Play @((Action 'D' 0.53), (Action 'W' 0.18), @{wait=0.30})
			$cave = (Read-State).Game
			Require ($cave.Gems -gt 0 -and $cave.Cut -gt 0 -and $cave.Falls -gt 1) 'The cellular fall, carving or crystal pickup failed.'
		}
		23 {
			Play @(@{press='Space'}, @{wait=0.25}, (Action 'D' 0.47), @{release='Space'}, (Action 'W' 0.15))
			$observatory = (Read-State).Game
			Require ($observatory.Captures -gt 0 -and $observatory.Pops -gt 0 -and $observatory.Jumps -gt 0) 'A live bubble should trap and then release a pearl.'
		}
		24 {
			Play @(@{press='Space'}, (Action 'D' 1.85), @{release='Space'}, @{wait=0.22})
			$crypt = (Read-State).Game
			Require ($crypt.Spawned -ge 10 -and $crypt.Opened -gt 0 -and $crypt.Camera -gt -205) 'The party did not open the key gate and advance past spawning altars.'
		}
		25 {
			Play @(@{press='Space'}, (Action 'D' 0.76), (Action 'X' 0.13), @{wait=0.71}, @{release='Space'})
			$sector = (Read-State).Game
			Require ($sector.Pickups -gt 0 -and $sector.Upgrades -gt 0 -and $sector.Shots -gt 3 -and $sector.Spawns -ge 2 -and [Math]::Abs($sector.Near - $sector.Far) -gt 20) 'The armament or the separate moving scenery layers did not activate.'
		}
		26 {
			Play @(@{press='D'}, @{press='X'}, @{wait=0.76}, (Action 'Space' 0.29), @{release=@('D','X')})
			$vigil = (Read-State).Game
			Require ($vigil.Jumps -gt 0 -and $vigil.Pickups -gt 0 -and $vigil.Throws -gt 2 -and $vigil.X -gt -175) 'The courier failed to collect a relic and attack during travel.'
		}
		27 {
			Play @(@{press='D'}, @{wait=0.74}, (Action 'Space' 0.34), @{release='D'})
			$works = (Read-State).Game
			Require ($works.Jumps -gt 0 -and $works.Boosts -gt 0 -and $works.Contacts -gt 0 -and $works.Colliders -gt 4 -and $works.X -gt -175) 'Momentum, tile collision, pickup or jump did not register.'
		}
		28 {
			Play @((Action 'D' 3.72), (Action 'Space' 0.13), (Action 'F' 0.13))
			$quest = (Read-State).Game
			Require ($quest.Pickups -gt 0 -and $quest.Room -eq 1 -and $quest.Entries -gt 1 -and $quest.Saves -gt 0) 'The pilgrimage failed to collect and persist the first relic after a room transition.'
		}
		29 {
			Play @((Action 'D' 0.56), (Action 'X' 0.14), (Action 'C' 0.15), @{wait=0.15}, (Action 'D' 0.60))
			$vesper = (Read-State).Game
			Require ($vesper.Swings -gt 0 -and $vesper.Hits -gt 0 -and $vesper.Specials -gt 0 -and $vesper.AnimationChanges -gt 5) 'The chain timing, crescent or atlas animation did not advance.'
		}
		30 {
			Play @((Action 'D' 0.72), (Action 'F' 0.14), (Action 'D' 3.44), (Action 'X' 0.22), (Action 'Tab' 0.13))
			$station = (Read-State).Game
			Require (($station.Systems -band 1) -ne 0 -and $station.Changes -ge 2 -and $station.Saves -gt 0 -and $station.MapOpen) 'The station did not grant the leap coil, save, transition, and display the chart.'
		}
	}
}

$afterCapture = {
	if ($Game -eq 21) {
		Play @(@{wait=5.35})
		Require ((Read-State).Game.Refilled -ge 1) 'The hole did not refill.'
		Play @((Action 'P'), (Action 'Up'), (Action 'Enter'), @{wait=0.28}, (Action 'Up'), (Action 'Enter'), @{wait=0.28})
		$workshop = Read-State
		Require ($workshop.Screen -eq 'Play' -and $workshop.Mode -eq 2) 'The level workshop did not start.'
		Play @((Action 'D' 0.17), (Action '5' 0.12), (Action 'Space'), (Action 'F'), (Action 'Tab'), @{wait=0.14})
		$workshop = (Read-State).Game
		Require ($workshop.Saved -eq 1 -and $workshop.Preview) 'Workshop painting, save or play-test failed.'
		Require (Test-Path -LiteralPath (Join-Path $run 'Profile/LionArcade/HoleRunner/workshop.json')) 'The workshop did not write a level file.'
	}
	if ($Game -eq 23) {
		Play @((Action 'A' 0.18), @{press='Space'}, (Action 'A' 0.29), @{release='Space'}, @{wait=1.35})
		$room = (Read-State).Game
		Require ($room.Room -eq 2 -and $room.Pops -ge 2) 'The next scene did not restore the room and bubbles cleared so far.'
	}
	if ($Game -eq 24) {
		Play @((Action 'P'), (Action 'Up'), (Action 'Enter'), @{wait=0.28}, (Action 'Up'), (Action 'Enter'), @{wait=0.28})
		Play @((Action 'Space'), (Action 'Enter'), (Action 'U'), (Action 'Y'))
		$four = (Read-State).Game
		Require ($four.Crew -eq 4 -and $four.Casters -eq 4) 'Each local delver must cast independently.'
	}
	if ($Game -in 28,30) {
		Play @((Action 'P'), (Action 'Up'), (Action 'Enter'), @{wait=0.28}, (Action 'Down'), (Action 'Enter'), @{wait=0.29})
		$restored = Read-State
		Require ($restored.Screen -eq 'Play' -and $restored.Mode -eq 1 -and $restored.Game.Restored -eq 1) 'Continue did not read the saved profile.'
	}
}

. (Join-Path $PSScriptRoot 'Arcade/VerifyMcpArcade.ps1')
