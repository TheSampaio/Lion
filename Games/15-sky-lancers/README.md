# Sky Lancers

Cirrus Keel Tournament. Contest three heats on a loop of floating jetties. Keep the glider above the opposing rider when circles contact. Winning a joust produces an egg that drifts down. Collect it before it hatches into a new rider.

Use **A/D or Left/Right** to steer and hold **Space** to flap. **P/Escape** pauses and **M** toggles audio.

Open this folder in Mane, compile, then play. Run `Scripts/VerifyArcadeTierTwo.ps1 -Game 15` from the repository root to drive the Release player and create the Shipping export. This game exercises native dynamic bodies, gravity, collision callbacks, wraparound and respawn.

See the [GDD](GDD.md). Regenerate the geometric artwork and synth audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 15`.
