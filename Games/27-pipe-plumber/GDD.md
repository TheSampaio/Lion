# Pipe Plumber

## Premise

Verdant Pressure Works. A pressure technician crosses three side-scrolling aqueduct courses to restore their water relay towers.

## Controls

A/D or Left/Right run, Space jumps and Left Shift sprints. Releasing jump early shortens the arc.

## Core loop

Movement uses acceleration, air steering, a jump buffer and coyote time. Solid cells merge into native static colliders and the controller sweeps the player against that layer. Downward contact can stomp rust mites. A captured regulator absorbs one hit.

## Progression and game modes

Maintenance provides six crew and Night Shift four. Three courses vary the pipe height, suspended ledges and pacing. Falling into a trench consumes a crew life and brings the technician back to the current start.

## Art and audio

Glazed tiles define safe upper edges, risers layer behind the playfield and the flag marks the relay. The HUD tracks regulators and stomp count. The soundtrack and sound effects are synthesized specifically for this project.

## Acceptance check

Verify merged colliders are present, motion crosses the first regulator and the technician can leave the ground using normal input.
