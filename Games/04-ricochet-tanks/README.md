# Ricochet Tanks

Control a quarry range vehicle. Win three rounds by removing the other vehicle's three cells.
Shots bounce off the walls and can crack the movable lanes through brittle cover.

| Player | Move | Aim | Fire |
| --- | --- | --- | --- |
| Amber | WASD | Q / E | Space |
| Jade | Arrows | K / L | Right Ctrl or Enter |

**P / Escape** pauses. **M** toggles audio. In Solo, the quarry drone controls Jade.

Open in Mane, choose **Compile**, then **Play**. Run `Scripts/VerifyArcade.ps1 -Game 4` to build,
export and verify the packaged Windows player. Rebuild the original visuals and synthesized audio
with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 4`. The font is Lion's repository-owned Arcade atlas.

The game uses native shell restitution, fixed rotated box shapes, rotated sweeps for tank movement,
per-owner layer masks and deferred cover destruction. Turrets rotate independently of the
hover chassis. See the [design](GDD.md).
