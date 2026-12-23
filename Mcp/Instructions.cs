namespace Lion.Mcp;

/// <summary>What the client puts in front of the model when it connects: the workflow, in brief.</summary>
public static class Instructions
{
	public const string Text = """
		Lion is a 2D engine; games are C# Behaviours (namespace Lion.Engine) on entities of JSON scenes.
		Workflow: lion_project_create -> edit Assets/Scripts/*.cs and Assets/Scenes/*.lnscene with your own file tools -> lion_build -> lion_run -> lion_game (press/tap/wait/click, then observe entities, log or screenshot) -> fix and repeat -> lion_game stop -> lion_export.
		Look up signatures with lion_api before guessing; it also gives each native component's scene JSON. Use lion_docs for guides and rules.
		Scene file: {"gravity":[x,y],"entities":[{"name":"Player","transform":{"position":[0,-200],"scale":[64,64]},"components":[{"type":"SpriteRenderer","texture":"Art/Pixel.png"},{"type":"Game.Player","Speed":300}]}]}. Omitted keys keep defaults; "parent" is the index of an earlier entity. Asset paths are relative to Assets/ with forward slashes. Editor-saved scenes are sealed: lion_scene reads them and can unseal for editing.
		Coordinates: 1280x720 logical frame, origin at the centre, +Y up, pixels. A sprite draws at texture size times transform scale, and colliders scale with the transform too.
		Players run uncapped (often thousands of fps): wait and hold in seconds. Verify cheaply: read entity positions and script fields (observe.entities with fields) before screenshots; screenshots default to half scale. New warnings and errors are reported with every lion_game call.
		""";
}
