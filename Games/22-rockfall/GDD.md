# Rockfall

## Premise

Amethyst Pressure Shaft. A miner explores four pressurized caves and needs enough crystals to unlock the extraction gate before oxygen expires.

## Controls

WASD or arrows move and cut dirt. Push a stopped boulder horizontally into an empty neighboring cell.

## Core loop

Caves use a fixed bottom-to-top update order. Unsupported loose matter drops; rounded supports can cause a left-first roll. A moving boulder can crush the miner on the next movement beat. Caves use repeatable seeded layouts and preserve gathered crystals while the crew has survivors.

## Progression and game modes

The survey begins with four crew and 75 seconds per cave. Pressure starts with three crew and 48 seconds. Later caves increase the quota and shift the seeded terrain pattern.

## Art and audio

Dark violet shale, pale amethyst boulders and lime crystals make the material rules readable. The exit beacon changes when the quota is met. The soundtrack and sound effects are synthesized specifically for this project.

## Acceptance check

Check a crystal pickup, a cut dirt cell and multiple deterministic object falls in the same run.
