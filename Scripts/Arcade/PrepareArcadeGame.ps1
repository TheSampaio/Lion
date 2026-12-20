param([Parameter(Mandatory)][ValidateRange(1,5)][int]$Game)
$ErrorActionPreference = 'Stop'
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$names = @('Paddle Duel', 'Shard Breaker', 'Coil', 'Ricochet Tanks', 'Last Stand')
$types = @('PaddleDuel', 'ShardBreaker', 'Coil', 'RicochetTanks', 'LastStand')
$name = $names[$Game - 1]
$type = $types[$Game - 1]
$slug = '{0:00}-{1}' -f $Game, $name.ToLowerInvariant().Replace(' ', '-')
$project = Join-Path $repo "Games/$slug"
$assets = Join-Path $project 'Assets'
foreach ($folder in 'Art','Audio','Config','Fonts','Scenes','Scripts') {
	[IO.Directory]::CreateDirectory((Join-Path $assets $folder)) | Out-Null
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'ArcadeGame.cs') -Destination (Join-Path $assets 'Scripts/ArcadeGame.cs')
foreach ($font in 'Arcade.lnfont','Arcade.png') {
	Copy-Item -LiteralPath (Join-Path $repo "Sandbox/Assets/Fonts/$font") -Destination (Join-Path $assets "Fonts/$font")
}
function Seed($path, $json) {
	if (-not (Test-Path -LiteralPath $path)) { [IO.File]::WriteAllText($path, $json + [Environment]::NewLine) }
}
Seed (Join-Path $project "$name.lnproject") ('{{"name":"{0}","engine":"0.55.1","scene":"Assets/Scenes/Arcade.lnscene"}}' -f $name)
Seed (Join-Path $assets 'Scenes/Arcade.lnscene') ('{{"gravity":[0,0],"entities":[{{"name":"Game","components":[{{"type":"LionArcade.{0}"}}]}},{{"name":"Camera","components":[{{"type":"Camera2D"}}]}}]}}' -f $type)
$keys = [ordered]@{
	Confirm = @(257,335); Back = @(256); Pause = @(80); Mute = @(77)
	Previous = @(265,263); Next = @(264,262)
	Left = @(65); Right = @(68); Up = @(87); Down = @(83)
	AltLeft = @(263); AltRight = @(262); AltUp = @(265); AltDown = @(264)
}
$actions = foreach ($binding in $keys.GetEnumerator()) {
	[ordered]@{ name = $binding.Key; bindings = @($binding.Value | ForEach-Object { [ordered]@{ device = 'keyboard'; code = $_ } }) }
}
Seed (Join-Path $assets 'Config/Input.lninput') (ConvertTo-Json -InputObject @{ actions = @($actions) } -Depth 6 -Compress)
if (-not ('LionArcadeAssets' -as [type])) {
	Add-Type -AssemblyName System.Drawing
	Add-Type -ReferencedAssemblies System.Drawing -Path (Join-Path $PSScriptRoot 'LionArcadeAssets.cs')
}
[LionArcadeAssets]::Generate($assets, $Game)
Write-Host "Prepared $project"
