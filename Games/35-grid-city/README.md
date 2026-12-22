# Grid City

Harbor District Planner. Build a working district around an estuary while keeping the budget solvent and surviving storms.

Click or use the keyboard cursor to build. 1–7 choose road, housing, market, works, power, park, or clear. Space builds at the cursor. F saves, X runs a storm drill and Tab changes the simulation speed. P or Escape pauses, and M toggles audio.

Open this directory in Mane, choose **Compile** and then **Play**.

Run `Scripts/VerifyArcadeTierFour.ps1 -Game 35` from the repository root. Place a powered zone, advance the simulation, run a storm, save the district, and restore it from Continue District. The verifier captures the Release framebuffer and checks the standalone Shipping export.

See the [game design document](GDD.md). Regenerate project art and audio with `Scripts/Arcade/PrepareArcadeGame.ps1 -Game 35`.
