# Swarm Formation

Clear three waves of moth squadrons. A descending crown ship telegraphs a tractor beam. Leave the beam to evade capture. If it takes your craft, shoot the carrier to rescue the pilot and fire from both hulls.

- **A/D or Left/Right** moves. Hold **Space** to fire.
- **P/Escape** pauses. **M** toggles audio.

Open in Mane, compile, then play. Run `Scripts/VerifyArcade.ps1 -Game 10` to build, export and test. The game exercises managed enemy states, cubic flight paths, sprite flipping, native projectile casts against moving formations, and a preallocated shot pool. Regenerate the original art and synth score with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 10`. See the [GDD](GDD.md).
