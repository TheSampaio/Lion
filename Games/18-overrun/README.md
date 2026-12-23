# Overrun

Signal District Extraction. Drive a guard out of three swarms and recover stranded civilians. The formation fills the arena from the perimeter. Armored signals absorb a second shot. Dispatch each surge to advance.

Use **WASD** to move and **arrows** to shoot, or use the **left and right gamepad sticks**. **P/Escape** pauses and **M** toggles audio.

Open this folder in Mane, compile, then play. Run `Scripts/VerifyArcadeTierTwo.ps1 -Game 18` from the repository root to drive the Release player and create the Shipping export. This game exercises large preallocated native entity pool, collision masks, staggered position updates and twin-stick input.

See the [GDD](GDD.md). Regenerate the geometric artwork and synth audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 18`.
