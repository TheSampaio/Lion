# Ricochet Tanks

Two unmanned range vehicles compete in the quarry. The match goes to the first side to win three
rounds. Vehicles move independently of the turret. The firing lines between them change as quarry
barricades break and ricochets open shots around the middle lane.

## Play

Amber moves with WASD, aims with Q/E and fires with Space. Jade moves with the arrows, aims with K/L
and fires with Right Ctrl or Enter. Hold fire for a paced stream. A shell can ricochet three times,
damages an opposing vehicle by one cell and ignores the vehicle that fired it. An intact barrier
needs two impacts, with a pale cracked state between them. Each vehicle starts with three cells.
Each round uses a new cover layout and starts with both turrets facing the opposite side.
A simultaneous elimination replays the round. The left pilot can also play against the quarry drone,
which chooses direct or bank shots and repositions when cover blocks its route.

## Presentation

Low olive quarry ground, yellow hazard lines, slate cover and warm target lights distinguish
the arena from the other games. Gun traces indicate the turret direction before a shot. The HUD
shows both vehicles' remaining cells and round wins. Short sounds mark shots, ricochets, cover
breaks and round results.

## Acceptance

Drive both sides and rotate turrets independently. Assert the collider layer masks, produce an
actual wall ricochet, break cover under fire and win rounds through normal input. Test movement
against rotated cover using native box casts. Confirm the next layout, health reset and match end.
