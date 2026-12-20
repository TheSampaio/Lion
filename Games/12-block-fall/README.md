# Block Fall

Gravity Foundry. Forge full rows by stacking alloys. Eight pieces include four- and five-cell footprints. A shuffled bag feeds the queue, a landing projection shows the hard-drop position, and a one-use reserve lets each fresh piece be exchanged.

Use **arrows** to shift or soft drop. **X/Z** rotate, **C** holds and **Space** hard drops. **P/Escape** pauses and **M** toggles audio.

Open this folder in Mane, compile, then play. Run `Scripts/VerifyArcadeTierTwo.ps1 -Game 12` from the repository root to drive the Release player and create the Shipping export. This game exercises pure grid state, compacting full rows, wall kicks, repeat timing and a preallocated HUD.

See the [GDD](GDD.md). Regenerate the geometric artwork and synth audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 12`.
