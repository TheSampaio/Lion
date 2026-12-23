# Crypt Delvers

## Premise

Lantern Order Expedition. Parties of up to four use lantern bolts to close spawning altars and descend through three sealed vaults.

## Controls

P1 WASD/Space, P2 arrows/Enter, P3 IJKL/U, P4 TFGH/Y. The final key in each set casts in the current facing direction.

## Core loop

One party key opens the main partition. The vault exit appears when the partition is open and all five altars fall. Rations restore up to three vitality. The camera follows the centroid of living delvers within the dungeon bounds. Wall collision and bolt rejection use the native world query layer.

## Progression and game modes

Solo, Local Pair and Four Delvers expose the same maze. Each stage increases altar durability and spawn cadence. A delver with zero vitality sits out the current vault; the party loses if every delver falls.

## Art and audio

Masonry, rifts and the gold lock are distinct from the floor grid. Distinct player colors and a vitality counter support local play. The soundtrack and sound effects are synthesized specifically for this project.

## Acceptance check

Check shared-camera movement, multiple live spawners, and the key opening the partition. Start Four Delvers and cast with each of the four independent control sets.
