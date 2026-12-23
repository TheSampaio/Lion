using System.Numerics;
using Lion.Engine;

namespace Game;

public enum ProbeMotion { Sine, Still }

public sealed class EditorProbe : Behaviour
{
	[Editable] public float Speed = 120;
	[Editable] public int Lives = 3;
	[Editable] public bool Moving = true;
	[Editable] public string Caption = "C# authoring";
	[Editable] public Vector2 Direction = Vector2.UnitX;
	[Editable] public ProbeMotion Motion = ProbeMotion.Sine;
	private float _elapsed;
	private InputAction _rebound;
	private bool _listening = true;

	public override void OnAwake()
	{
		_elapsed = 0;
		Log.Info("[EditorProbe] Awake: " + Caption);
	}

	public override void OnUpdate(float deltaTime)
	{
		_elapsed += deltaTime;
		string? rebindReport = Environment.GetEnvironmentVariable("LION_SCRIPT_REBIND_REPORT");
		if (rebindReport != null)
		{
			VerifyRebinding(rebindReport);
			return;
		}
		if (Moving && Motion == ProbeMotion.Sine)
		{
			Transform.Position = Direction * (MathF.Sin(_elapsed) * Speed);
		}
		string? report = Environment.GetEnvironmentVariable("LION_SCRIPT_TEST_REPORT");
		if (report != null && _elapsed >= 0.15f)
		{
			if (!Entity.HasComponent<SpriteRenderer>() || Entity.Scene.FindEntity("C# Mover") == null)
			{
				throw new InvalidOperationException("Packaged gameplay bindings failed.");
			}
			File.WriteAllText(report, System.Text.Json.JsonSerializer.Serialize(new
			{
				Position = Transform.Position.X,
				Framework = typeof(object).Assembly.Location,
				Script = GetType().Assembly.Location
			}));
			Application.RequestQuit();
		}
	}

	// The verifier posts one key to capture, then holds it again to prove the rebound action responds.
	private void VerifyRebinding(string report)
	{
		if (_listening)
		{
			if (!Input.TryGetPressedBinding(out var binding)) return;
			_rebound = Input.Action("Probe Rebound");
			_rebound.SetBindings([binding]);
			_listening = false;
			Log.Info($"[EditorProbe] Captured {binding}");
			return;
		}
		if (_rebound.Strength <= 0) return;
		var captured = _rebound.GetBinding(0);
		File.WriteAllText(report, System.Text.Json.JsonSerializer.Serialize(new { Device = captured.Device.ToString(), captured.Code }));
		Application.RequestQuit();
	}

	public override void OnDestroy() => Log.Info("[EditorProbe] Destroy");
}
