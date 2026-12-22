param(
	[Parameter(Mandatory)][ValidateRange(31,40)][int]$Game,
	[string]$ExportDirectory = 'Build/ArcadeCollection-31-40',
	[string]$ShowcaseDirectory = 'Build/ArcadeShowcase-31-40',
	[switch]$CompactRuntime,
	[switch]$SkipExport
)

function Click-At([double]$X, [double]$Y, [int]$Button = 0) {
	@{pointer=@($X,$Y)}
	@{press="Mouse$Button"}
	@{wait=0.09}
	@{release="Mouse$Button"}
	@{wait=0.07}
}

$verify = {
	switch ($Game) {
		31 {
			Play @(@{press='Space'}, (Action 'D' 0.60), @{press=@('D','W')}, (Action 'Z' 0.14), @{wait=0.31}, @{release=@('D','W','Space')})
			$rail = (Read-State).Game
			Require ($rail.Pickups -gt 0 -and $rail.Shots -ge 4 -and $rail.Spread -gt 0 -and $rail.Diagonals -gt 0 -and $rail.Jumps -gt 0) 'The runner did not pick up spread fire, jump and fire diagonally.'
		}
		32 {
			Play @((Action 'Space' 0.86), (Action 'X' 0.12), (Action 'W' 0.41), (Action 'Space' 0.81), @{wait=0.96})
			$ship = (Read-State).Game
			Require ($ship.Charged -ge 2 -and $ship.Shots -ge 2 -and $ship.Detached -and $ship.Hits -gt 0 -and $ship.Casts -gt 20) 'The pulse charge, detachable pod, or native lobe hit did not activate.'
		}
		33 {
			Play @((Action '3' 0.15), @{press='Space'}, (Action 'D' 0.57), @{wait=0.71}, (Action 'Z' 0.16), @{release='Space'})
			$circuit = (Read-State).Game
			Require ($circuit.Site -eq 2 -and $circuit.Selected -eq 1 -and $circuit.Shots -ge 4 -and $circuit.Hits -gt 0 -and $circuit.Jumps -gt 0) 'Selecting an out-of-order switchyard, striking a keeper, or jumping failed.'
		}
		34 {
			Play @((Action 'D' 0.83), (Action 'X' 0.12), @{wait=1.17})
			Require ((Read-State).Game.Hits -gt 0) 'The chain of attack frames never reached the duelist.'
			Play @(@{press='D'}, (Action 'Space' 0.24), @{release='D'}, @{wait=0.11})
			$palace = (Read-State).Game
			Require ($palace.X -gt -273 -and $palace.Slashes -gt 0 -and $palace.Hits -gt 0 -and $palace.Jumps -gt 0 -and $palace.Animation -ge 6 -and $palace.Traps -gt 0) 'Palace movement, landed strike, animation, trap clock or jump failed.'
		}
		35 {
			Play @((Click-At -254 70) + @(@{wait=2.05},(Action 'X' 0.14),(Action 'F' 0.15)))
			$city = (Read-State).Game
			Require ($city.Zoning -gt 0 -and $city.Growth -gt 0 -and $city.Powered -ge 3 -and $city.Storms -gt 0 -and $city.Saves -gt 0) 'Zoning, growth, power, storm or saving failed.'
		}
		36 {
			Play @(@{wait=0.58}, (Action 'Space' 0.14), @{wait=0.60}, (Action '2' 0.11), (Action 'Space' 0.14), (Action 'Q' 0.12), @{wait=0.48})
			$ridge = (Read-State).Game
			Require ($ridge.Born -ge 3 -and $ridge.Assigned -ge 2 -and $ridge.PixelsCarved -gt 10 -and $ridge.PixelsPlaced -gt 5 -and $ridge.Fast) 'The rescue team did not carve and build individual pixels at fast speed.'
		}
		37 {
			Play @(@{press='Z'}, (Action 'D' 1.47), @{release='Z'}, @{wait=0.10})
			$coast = (Read-State).Game
			Require ($coast.Rings -gt 0 -and $coast.Speed -ge 510 -and $coast.Banks -gt 0 -and $coast.Springs -gt 0 -and $coast.X -gt 260) 'High-speed slope travel, rings or spring launch failed.'
		}
		38 {
			Play @(@{wait=0.70}, (Action 'D' 0.38), (Action 'F' 0.12), @{wait=0.30}, @{press='S'}, @{wait=0.08}, @{press='D'}, @{wait=0.09}, @{release='S'}, (Action 'H' 0.14), @{release='D'}, @{wait=0.20})
			$match = (Read-State).Game
			Require ($match.Round -eq 1 -and $match.Moves -ge 2 -and $match.Motions -gt 0 -and $match.Hits -gt 0) 'The ring did not register contact or recognize the quarter-circle input.'
		}
		39 {
			Play @((Action 'W' 1.13), (Action 'E' 0.14), (Action 'W' 0.63), (Action 'Space' 0.61))
			$maze = (Read-State).Game
			Require ($maze.Doors -gt 0 -and $maze.Pickups -gt 0 -and $maze.Shots -ge 2 -and $maze.Rays -gt 1000 -and $maze.X -gt 6.3) 'The player did not open and traverse the gate, recover cells and fire in the first-person view.'
		}
		40 {
			Play @(@{wait=3.16}, @{pointer=@(-491,-60)}, @{press='Mouse0'}, @{wait=0.08}, @{pointer=@(-277,106)}, @{wait=0.11}, @{release='Mouse0'}, @{wait=0.13})
			Play @((Click-At -177 1 1) + @((Action 'B' 0.12)) + (Click-At -322 30) + @((Action 'T' 0.15),@{wait=1.50}))
			$basin = (Read-State).Game
			Require ($basin.Harvest -ge 24 -and $basin.Selected -gt 2 -and $basin.Orders -gt 0 -and $basin.Facilities -gt 0 -and $basin.Trained -gt 0 -and $basin.Revealed -gt 50 -and $basin.Steps -gt 100) 'The RTS did not verify harvest, selection, group orders, a facility, training and fog.'
		}
	}
}

$afterCapture = {
	if ($Game -eq 35) {
		Play @((Action 'P'), (Action 'Up'), (Action 'Enter'), @{wait=0.29}, (Action 'Down'), (Action 'Enter'), @{wait=0.32})
		$restored = Read-State
		Require ($restored.Screen -eq 'Play' -and $restored.Mode -eq 1 -and $restored.Game.Restored -eq 1) 'The saved district could not be restored.'
	}
}

. (Join-Path $PSScriptRoot 'Arcade/VerifyMcpArcade.ps1')
