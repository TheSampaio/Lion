param(
	[Parameter(Mandatory)][ValidateRange(41,50)][int]$Game,
	[string]$ExportDirectory = 'Build/ArcadeCollection-41-50',
	[string]$ShowcaseDirectory = 'Build/ArcadeShowcase-41-50',
	[switch]$CompactRuntime,
	[switch]$SkipExport
)

$verify = {
	switch ($Game) {
		41 {
			Play @((Action 'E'), @{press='Space'}, (Action 'D' 0.86), @{release='Space'}, (Action 'Tab'), (Action 'Right'), (Action 'Enter'), @{wait=0.38})
			$quest = (Read-State).Game
			Require ($quest.Party -eq 3 -and $quest.Dialogues -gt 0 -and $quest.Swings -gt 0 -and $quest.Hits -gt 0 -and $quest.Seeds -gt 0 -and $quest.Spells -gt 0) 'The party, garden dialogue, seed, stamina combat or radial command did not activate.'
		}
		42 {
			Play @((Action 'D' 0.80), (Action 'F'), (Action 'D' 3.38), (Action 'Tab'), @{wait=0.22})
			$abyss = (Read-State).Game
			Require ($abyss.Streams -gt 0 -and $abyss.Bay -eq 1 -and $abyss.Visited -gt 1 -and ($abyss.Systems -band 1) -ne 0 -and $abyss.Saves -gt 0 -and $abyss.Map) 'Native bay streaming, retained systems, station save or the map failed.'
		}
		43 {
			Play @((Action 'Space' 0.52), @{wait=3.20})
			$trench = (Read-State).Game
			Require ($trench.Turns -ge 2 -and $trench.Shots -gt 0 -and $trench.Bursts -gt 0 -and $trench.Pixels -gt 12) 'The pod did not carve the terrain and advance the turn.'
		}
		44 {
			Play @((Action 'E'), @{wait=0.09}, (Action 'E'), @{wait=0.09}, (Action 'E'), (Action '1'), (Action 'D' 1.18))
			Require ((Read-State).Game.Encounters -gt 0) 'An echo did not begin an on-field battle.'
			Play @((Action '1'), @{wait=0.58}, (Action '3'), @{wait=0.56}, (Action '4'), @{wait=0.12})
			$time = (Read-State).Game
			Require ($time.Talks -gt 0 -and $time.Choices -gt 0 -and $time.Turns -ge 3 -and $time.Combos -gt 0) 'Dialogue branching or the linked triad failed.'
		}
		45 {
			Play @((Action 'D' 0.86), @{wait=0.27}, (Action '1'), @{wait=0.43}, (Action '1'), @{wait=0.31})
			$creature = (Read-State).Game
			Require ($creature.Battle -and $creature.Encounters -gt 0 -and $creature.Spells -ge 2 -and $creature.WildLife -gt 0) 'The authored species did not enter and survive two commands in the battle state.'
		}
		46 {
			Play @((Action 'D' 0.23), (Action 'E'), (Action 'D' 0.18), (Action 'Tab'), (Action 'Enter'), (Action 'Tab'), (Action 'Space' 0.88))
			$delve = (Read-State).Game
			Require ($delve.Depth -eq 1 -and $delve.Entries -gt 0 -and $delve.Loot -gt 0 -and $delve.Equips -gt 0 -and $delve.Swings -ge 2) 'The generated vault, item pickup, equip, or melee path failed.'
		}
		47 {
			Play @((Action 'D' 0.63), (Action 'I'), (Action 'Enter'), (Action 'I'), (Action 'F'), (Action 'D' 0.33), (Action 'X'), (Action 'D' 2.90), (Action 'Tab'))
			$castle = (Read-State).Game
			Require ($castle.Streams -gt 0 -and $castle.Room -eq 1 -and $castle.Relics -gt 0 -and $castle.Equips -gt 0 -and $castle.Swings -gt 0 -and $castle.Saves -gt 0 -and $castle.Map) 'The castle did not retain its relic, equipment, and checkpoint across the first room stream.'
		}
		48 {
			Play @((Action 'E'), (Action 'D' 1.48), (Action 'F'), @{wait=0.18})
			$city = (Read-State).Game
			Require ($city.Driving -and $city.Rides -gt 0 -and $city.Retired -gt 0 -and $city.Loads -gt 9 -and $city.Active -eq 9 -and $city.People -ge 60 -and $city.Alerts -gt 0 -and $city.Delivery -gt 0) 'Cart handling, courier delivery, district eviction, crowds or traffic response failed.'
		}
		49 {
			Play @((Action 'D' 0.20), (Action 'X'), (Action 'D' 0.29), (Action 'F'), (Action 'X'), (Action 'Space' 0.25), @{wait=0.12})
			$cave = (Read-State).Game
			Require ($cave.Cave -eq 1 -and $cave.Colliders -gt 15 -and $cave.Picked -gt 0 -and $cave.Thrown -gt 0 -and $cave.Found -gt 0 -and $cave.Shop -gt 0 -and $cave.Jumps -gt 0) 'The generated cave did not register pickup, native throwing, treasure, shop or jumping.'
		}
		50 {
			Play @((Action 'X'), (Action 'C'), (Action 'V'), (Action 'B'), @{press='D'}, (Action 'Space' 0.23), @{wait=0.89}, @{release='D'}, (Action 'Tab'))
			Require ((Read-State).Game.Released -gt 0) 'Crossing the quarry did not unload the distant chunks.'
			Play @((Action 'F'))
			$quarry = (Read-State).Game
			Require ($quarry.Loaded -eq 9 -and $quarry.Loads -gt 9 -and $quarry.Released -gt 0 -and $quarry.Mined -gt 0 -and $quarry.Crafted -gt 0 -and $quarry.Torches -gt 0 -and $quarry.Workshop -and $quarry.Edits -ge 2 -and $quarry.Save -eq 1 -and $quarry.ResidentMiB -gt 0) 'The quarry did not verify mining, torch crafting, lighting, chunk eviction, workshop, memory sampling and saving.'
		}
	}
}

$afterCapture = {
	if ($Game -eq 44) {
		Play @(@{wait=0.55}, (Action '1'), @{wait=0.55})
		Require ((Read-State).Game.Wins -gt 0) 'The on-field battle did not resolve to exploration.'
	}
	if ($Game -eq 45) {
		for ($i=0; $i -lt 3 -and (Read-State).Game.Battle; $i++) { Play @((Action '3'), @{wait=0.49}) }
		Require ((Read-State).Game.Caught -gt 0) 'The weakened species could not be tamed.'
		Play @((Action 'F'), (Action 'X'))
		$tamer=(Read-State).Game
		Require ($tamer.Exports -gt 0 -and $tamer.Saves -gt 0 -and $tamer.Owned -ge 2) 'The guide or exchange card was not saved.'
		$card = Join-Path $run 'Profile/LionArcade/PocketTamers/exchange.json'
		Require ((Get-Content -LiteralPath $card -Raw | ConvertFrom-Json).Version -eq 1) 'The exchange card format changed.'
		Set-Content -LiteralPath $card -Value '{"Version":1,"Id":13}' -Encoding Ascii
		Play @((Action 'I'), (Action 'F'))
		Require ((Read-State).Game.Owned -ge 3 -and (Read-State).Game.Imports -eq 1) 'The received card did not add its species to the guide.'
	}
	if ($Game -in 42,45,47,50) {
		Play @((Action 'P'), (Action 'Up'), (Action 'Enter'), @{wait=0.32}, (Action 'Down'), (Action 'Enter'), @{wait=0.36})
		$saved=Read-State
		Require ($saved.Screen -eq 'Play' -and $saved.Mode -eq 1 -and $saved.Game.Restored -eq 1) 'Continue did not restore the saved profile.'
		if ($Game -eq 45) { Require ($saved.Game.Owned -ge 3) 'The imported species did not survive the save.' }
		if ($Game -eq 50) { Require ($saved.Game.Edits -ge 2) 'The saved quarry lost tile edits.' }
	}
}

. (Join-Path $PSScriptRoot 'Arcade/VerifyMcpArcade.ps1')
