param(
	[Parameter(Mandatory)][ValidateRange(11,20)][int]$Game,
	[string]$ExportDirectory = 'Build/ArcadeCollection-11-20',
	[string]$ShowcaseDirectory = 'Build/ArcadeShowcase-11-20',
	[switch]$CompactRuntime,
	[switch]$SkipExport
)

$verify = {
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

$afterCapture = { if ($Game -eq 20) { Verify-FourPilots } }

. (Join-Path $PSScriptRoot 'Arcade/VerifyMcpArcade.ps1')
