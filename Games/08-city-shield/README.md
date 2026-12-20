# City Shield

Keep at least one district online through three meteor squalls. Aim ahead of the fragments. A fragment caught by an expanding shield produces a smaller shield that can intercept its neighbors.

- **Mouse / left click** aims and launches. **WASD or arrows / Space** works from the keyboard.
- **P/Escape** pauses. **M** toggles audio.

Open in Mane, compile, then play. Run `Scripts/VerifyArcade.ps1 -Game 8` to export and drive the Windows player. The public SDK supplies mouse position, query-only kinematic colliders, and growing circle overlaps against a pool of incoming fragments. Original art and synth cues come from `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 8`. See the [GDD](GDD.md).
