# Pyramid Hopper

Prism Relay Steps. Tune an isometric stepped relay by hopping onto its top faces. Successive relays are taller and require two visits to charge a step fully. Avoid the edges and the moving moths.

Use **W/D/S/A** for northwest, northeast, southeast and southwest respectively. Arrows are also supported. **P/Escape** pauses and **M** toggles audio.

Open this folder in Mane, compile, then play. Run `Scripts/VerifyArcadeTierTwo.ps1 -Game 17` from the repository root to drive the Release player and create the Shipping export. This game exercises isometric projection, depth ordering, discrete inputs and animation through jump arcs.

See the [GDD](GDD.md). Regenerate the geometric artwork and synth audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 17`.
