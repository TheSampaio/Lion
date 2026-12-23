# Soft Touchdown

Deliver a survey lander to three marked pads. Bring the capsule down inside the landing marks while staying within the vertical, lateral and tilt limits. Exhaust and the fuel gauge show fuel use.

- **Enter** starts the approach. **A/D or Left/Right** tilts the capsule.
- **W, Up or Space** fires the main engine. **X** fires the one-use braking pulse.
- **P/Escape** pauses. **M** toggles audio.

Survey has three hulls. Expedition has two and tighter margins. Open the project in Mane, compile, then play. Run `Scripts/VerifyArcade.ps1 -Game 6` from the repository root. This game exercises native gravity, additive engine forces, a native braking impulse, rotated static terrain and contact callbacks. Original art and music can be regenerated with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 6`. See the [GDD](GDD.md).
