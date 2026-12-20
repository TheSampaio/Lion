# Shard Breaker

A salvage skiff opens three mineral banks by directing a cutting sphere. Veins, facets and the
deep core teach angle control, then ask the player to thread gaps and clean up remaining pockets.
A circuit ends on the third clear or the loss of the last cell.

## Play

Move with A/D or the arrow keys. Space or Enter releases a sphere from its cradle. The point of
contact across the skiff changes the return angle. Every hit accelerates the sphere within a cap.
A lost sphere uses a cell and resets the pace. Strikes score against minerals, and reinforced
facets flash brighter after their first hit. A new bank restores one spent cell up to the mode's
starting capacity. Survey provides five cells. Deep Cut provides three and starts the sphere faster.
A result card offers a fresh circuit or the title screen.

The banks are authored as distinct silhouettes in source: a broad folded vein, a stepped fan,
and a hollow core. The radius, moving paddle and walls belong to native Box2D. Mineral entities
are removed through the runtime's deferred destruction path. Remaining tiles, points, cells and
bank identity stay on the HUD. New banks wait for a deliberate serve.

## Presentation

Copper instrumentation, iron shadows and luminous mineral faces give the skiff a different visual
language from the built-in demo. Each bank uses a distinct color range. Native audio one-shots
separate rail strikes, fractured minerals, lost cells and bank clears. The loop is an original
sixteen-note salvage motif.

## Acceptance

Exercise the cradle, a native paddle return, mineral destruction, collision end, speed gain and cell
loss. Verify at least one cleared bank and the final loss or campaign result, then reset through the
menu. Compare the native physics and managed destruction path with the repository's built-in Brickout.
