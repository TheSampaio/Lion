# Circuit Knight

The Four Switchyards. The knight visits four selectable arenas to acquire their tools and restore the circuit.

Use 1–4 to select an unfinished station. A/D moves, W/S climbs, Z jumps and Space fires. Q/E cycles the acquired tools. P or Escape pauses, and M toggles audio.

Open this directory in Mane, choose **Compile** and then **Play**.

Run `Scripts/VerifyArcadeTierFour.ps1 -Game 33` from the repository root. Choose the third station first, hit a keeper from the floor, and verify the jump and shot counters. The verifier captures the Release framebuffer and checks the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 33`.
