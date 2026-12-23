using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class AbyssStation : TierFiveGame
{
	private const int Lift = 1, Bolt = 2, Filter = 4, Phase = 8, Split = 16, SectorCount = 24;
	private static readonly string[] Sectors = ["TIDAL DOCK","COIL GALLERY","FUEL CONDUIT","SALT LOCK","GHOST BERTH","SOLAR STACK",
		"FILTER WORKS","LOW ORBIT WARD","PHASE CHAMBER","AZURE PIPES","ION ARCHIVE","ECHO CAROUSEL",
		"SUIT LOCKER","BLACK SHAFT","ANGLER NODE","IMMERSION BAY","COLD REEF","SPLIT CHAMBER",
		"HYDRO GATE","TWIN CORE","RELAY SHAFT","RESUPPLY LIGHT","VENTRICLE","ABYSS HEART"];
	private sealed record Progress(int Bay, int Systems, int Chart, int Cleared, int Secrets, int Hull);
	private sealed record Transfer(int Mode, Progress Progress, int Door, int Streams, int Saves, int Shots, int Jumps, int Pickups);
	private static readonly SceneHandoff<Transfer> Handoff = new();
	private readonly SpriteRenderer[] _chart = new SpriteRenderer[SectorCount], _hatches = new SpriteRenderer[4];
	private readonly Vector2[] _dronesAt = new Vector2[6];
	private readonly int[] _droneLife = new int[6];
	private readonly Entity[] _drones = new Entity[6];
	private readonly List<Ledge> _floor = [];
	private SpriteRenderer _pilot = null!, _core = null!;
	private TextRenderer _message = null!, _title = null!;
	private Entity _camera, _station, _secret, _layout;
	private Packet[] _pulses = [];
	private Vector2 _foot, _speed, _capsule, _secretAt, _visual;
	private int _bay, _systems, _visited, _secrets, _cleared, _hull = 9, _streams, _saves, _shots, _jumps, _modules, _restored;
	private int _entry, _face = 1, _boss;
	private float _notice, _transferDelay, _grace, _fire, _time, _dash;
	private bool _map, _supported, _airJump, _changing;

	protected override string Title => "Abyss Station";
	protected override string Subtitle => "ABYSSAL RESONANCE";
	protected override string Brief => "CHART 24 BAYS / RECOVER FIVE SYSTEMS / BREACH THE HEART";
	protected override string Controls => "A D MOVE   SPACE JUMP   X PULSE   C PHASE   W S LIFT   TAB MAP   F SAVE";
	protected override string[] Modes => ["NEW SURVEY", "RESUME STATION"];
	protected override Vector3 Accent => new(0.57f,0.96f,0.93f);
	protected override Vector3 Secondary => new(1,0.69f,0.45f);

	protected override int? ContinueMode
	{
		get
		{
			var incoming = Handoff.Receive();
			if (incoming is null) return null;
			Restore(incoming.Progress);
			_entry = incoming.Door; _streams = incoming.Streams; _saves = incoming.Saves;
			_shots = incoming.Shots; _jumps = incoming.Jumps; _modules = incoming.Pickups;
			return incoming.Mode;
		}
	}
	private int Ability => _bay switch { 0 => Lift, 1 => Bolt, 6 => Filter, 8 => Phase, 17 => Split, _ => 0 };
	private bool SaveRoom => _bay is 0 or 7 or 14 or 21;
	private Progress CaptureProgress() => new(_bay, _systems, _visited, _cleared, _secrets, _hull);
	private void Restore(Progress state)
	{
		_bay = state.Bay; _systems = state.Systems & 31; _visited = state.Chart & 0xFFFFFF;
		_cleared = state.Cleared & 0xFFFFFF; _secrets = state.Secrets & 0xFFFFFF; _hull = Math.Clamp(state.Hull, 1, 9);
	}

	protected override void Build()
	{
		if (Mode == 1 && _streams == 0 && LoadProfile<Progress>("AbyssStation","station.json") is { Bay: >= 0 and < SectorCount } saved)
		{
			Restore(saved); _restored++;
		}
		_camera = AttachInterfaceToCamera();
		ShadeHud(_camera);
		Rect("Pressure bay", 0, 0, 1130, 503, new(0.07f,0.12f,0.20f), 0);
		for (int i = 0; i < 15; i++)
		{
			float x = -535 + i * 76.5f;
			Rect("Hull rib", x, 0, 6, 492, Secondary * 0.21f, 2);
			Rect("Hull beacon", x, 191 + i % 2 * 10, 27, 4, Accent * 0.45f, 4);
		}
		_floor.AddRange([new(-566,566,-200), new(-445,-168,-75 + _bay % 3 * 9),
			new(-151,171,49), new(232,494,-57 + _bay % 4 * 9), new(-136,189,176)]);
		if (_bay % 3 == 1) _floor.Add(new(295,506,113));
		if (_bay % 4 == 3) _floor.Add(new(-491,-319,92));
		foreach (var band in _floor)
		{
			Vector3 tint = (_bay / 6 % 2 == 0 ? Accent : Secondary) * (band.Top < -100 ? 0.53f : 0.68f);
			Piece("Abyss catwalk", 2, new((band.Left + band.Right)/2,band.Top - 12), new(band.Right-band.Left,24), tint, 5);
			Rect("Catwalk edge", (band.Left + band.Right)/2, band.Top, band.Right-band.Left, 3, tint * 1.14f, 6);
		}
		Vector2[] portals = [new(553,-145),new(-553,-145),new(0,229),new(0,-218)];
		for (int i = 0; i < 4; i++)
			_hatches[i] = Piece("Transit hatch", 2, portals[i], i < 2 ? new(32,91) : new(101,25), Accent, 9);
		_pilot = Piece("Abyss diver", 1, Vector2.Zero, new(48,54), Paper, 19);
		_capsule = new(_bay == 0 ? -205 : _bay % 2 == 1 ? -247 : 256,-174);
		_core = Piece("System capsule", 0, _capsule, new(34,39), Accent, 11);
		_station = Piece("Recovery pedestal", 2, new(-103,-173), new(39,55), Secondary, 12).Entity;
		_station.SetVisible(SaveRoom);
		_secretAt = new(112,-171);
		_secret = Piece("Cache panel", 2, _secretAt, new(41,67), Secondary * 0.39f, 10).Entity;
		_secret.SetVisible(_bay % 3 == 1 && (_secrets & (1 << _bay)) == 0);
		for (int i = 0; i < _drones.Length; i++)
		{
			_dronesAt[i] = new(20 + i * 83, (_bay == 23 && i == 5) ? -137 : i % 2 == 0 ? -159 : 79 + _bay % 3 * 8);
			bool present = _bay > 0 && (_cleared & (1 << _bay)) == 0 && i < (_bay == 23 ? 6 : 2 + _bay % 3);
			_droneLife[i] = present ? 2 + (_bay == 23 && i == 5 ? 22 : _bay / 10) : 0;
			_drones[i] = Piece("Pelagic sentinel", 3, _dronesAt[i], _bay == 23 && i == 5 ? new(107) : new(39), Secondary, 14).Entity;
			_drones[i].SetVisible(present);
		}
		_boss = _droneLife[^1];
		_pulses = BuildPackets(43, 16);
		_title = CameraLabel(_camera,"Bay name",Sectors[_bay],0,257,16,Accent);
		_message = CameraLabel(_camera,"Station notice","",0,-270,15,Secondary);
		_layout = World.CreateEntity("Abyss map");
		_layout.SetParent(_camera,false);
		Rect("Map glass",348,132,405,189,new(0.049f,0.078f,0.14f),64).Entity.SetParent(_layout,false);
		for (int i = 0; i < _chart.Length; i++)
		{
			_chart[i] = Rect("Map bay", 206 + i % 6 * 56, 69 + i / 6 * 37, 48,25,Accent,65);
			_chart[i].Entity.SetParent(_layout,false);
		}
		_layout.SetEnabled(false);
		_foot = _entry switch { 1 => new(-502,-200), 2 => new(502,-200), 3 => new(1,-198), 4 => new(1,177), _ => new(-398,-200) };
		_visual = _entry switch { 1 => new(-237,0), 2 => new(237,0), 3 => new(0,-161), 4 => new(0,161), _ => Vector2.Zero };
		_visited |= 1 << _bay; _transferDelay = 0.50f; _grace = 0.91f;
		Notice(SaveRoom ? "RECOVERY BAY  F SAVE" : "BAY STREAMED");
	}

	private int Destination(int door) => door switch
	{
		0 => _bay % 6 < 5 ? _bay + 1 : -1, 1 => _bay % 6 > 0 ? _bay - 1 : -1,
		2 => _bay < 18 ? _bay + 6 : -1, _ => _bay >= 6 ? _bay - 6 : -1
	};
	private bool Locked(int room) => room switch { 2 => (_systems & Bolt) == 0, 5 or 11 => (_systems & Filter) == 0,
		10 or 16 => (_systems & Phase) == 0, 23 => _systems != 31, _ => false };

	protected override void Simulate()
	{
		if (_changing) return;
		_time += Step; _notice -= Step; _transferDelay -= Step; _grace -= Step; _fire -= Step; _dash -= Step;
		_visual = Vector2.Lerp(_visual,Vector2.Zero,Step * 9.8f);
		_camera.Transform.Position = _visual;
		Vector2 drive = Drive();
		if (drive.X != 0) _face = Math.Sign(drive.X);
		if (Edge(67) && (_systems & Phase) != 0) { _dash = 0.23f; _grace = 0.27f; }
		_speed.X = MoveTowards(_speed.X,_dash > 0 ? _face * 663 : drive.X * 290,1550 * Step);
		if (Edge(32) && (_supported || _airJump))
		{
			if (!_supported) _airJump = false;
			_speed.Y = 519; _supported = false; _jumps++; Sound("Tap",0.24f);
		}
		var old = _foot;
		_speed.Y -= 1060 * Step;
		_foot += _speed * Step; _supported = false;
		foreach (var ledge in _floor)
		{
			if (!ledge.Land(old,_foot,out var landing)) continue;
			_foot.Y = landing.Y; _speed.Y = 0; _supported = true; _airJump = (_systems & Lift) != 0;
		}
		int door = _foot.X > 537 ? 0 : _foot.X < -537 ? 1
			: MathF.Abs(_foot.X) < 58 && drive.Y > 0 && _foot.Y > 158 ? 2
			: MathF.Abs(_foot.X) < 58 && drive.Y < 0 && _foot.Y < -177 ? 3 : -1;
		if (door >= 0 && _transferDelay <= 0)
		{
			int next = Destination(door);
			if (next >= 0 && !Locked(next))
			{
				string path = next == 0 ? "Scenes/Arcade.lnscene" : $"Scenes/Room{next + 1:000}.lnscene";
				_changing = Handoff.Transfer(World,path,new(Mode,CaptureProgress() with { Bay = next },door + 1,_streams + 1,_saves,_shots,_jumps,_modules));
				if (_changing) { Sound("Start",0.37f); return; }
			}
			if (next >= 0) Notice("HATCH LOCKED  MODULE REQUIRED");
			_transferDelay = 0.34f;
		}
		_foot = Vector2.Clamp(_foot,new(-548,-200),new(548,246));
		Vector2 body = _foot + new Vector2(0,27);
		_pilot.Entity.Transform.Position = body; _pilot.FlipX = _face < 0;
		bool module = Ability != 0 && (_systems & Ability) == 0;
		_core.Entity.SetVisible(module);
		if (module && Near(body,_capsule,39))
		{
			_systems |= Ability; _modules++; Sound("Clear");
			Notice(Ability switch { Lift => "LIFT COIL  DOUBLE JUMP", Bolt => "PULSE DRIVER  X FIRE", Filter => "ABYSS FILTER  SUIT SEALED", Phase => "PHASE SKATE  C DASH", _ => "TRIDENT PULSE  THREE BOLTS" });
		}
		if (Key(88) && (_systems & Bolt) != 0 && _fire <= 0)
		{
			_fire = 0.23f; _shots++;
			Launch(_pulses,body,new(_face * 718,0),1.4f,0,1,Accent);
			if ((_systems & Split) != 0)
			{
				Launch(_pulses,body,new(_face * 631,128),1.4f,0,1,Accent);
				Launch(_pulses,body,new(_face * 631,-128),1.4f,0,1,Accent);
			}
			Sound("Tap",0.23f);
		}
		AdvanceCombat(body);
		if (Edge(258)) { _map = !_map; _layout.SetEnabled(_map); }
		if (_map)
			for (int i = 0; i < _chart.Length; i++)
				_chart[i].SetColor(i == _bay ? Accent : (_visited & (1 << i)) != 0 ? Secondary * 0.72f : Accent * 0.20f);
		if (Edge(70))
		{
			if (SaveRoom)
			{
				_hull = 9;
				if (SaveProfile("AbyssStation","station.json",CaptureProgress())) { _saves++; Notice("STATION CHECKPOINT SAVED"); }
				else Notice("SAVE FAILED");
			}
			else Notice("FIND A RECOVERY BAY");
		}
		for (int i = 0; i < _hatches.Length; i++)
		{
			int next = Destination(i); _hatches[i].Entity.SetVisible(next >= 0);
			_hatches[i].SetColor(Locked(next) ? Secondary * 0.57f : Accent * 0.69f);
		}
		if (_notice <= 0) _message.Text = "";
		Status(0,$"SUIT {_hull}/9   BAY {_bay + 1:00}");
		Status(1,$"SYSTEMS {BitOperations.PopCount((uint)_systems)}/5");
		Status(2,_bay == 23 ? $"HEART {_boss:00}" : $"CHART {BitOperations.PopCount((uint)_visited):00}/24");
	}
	private void AdvanceCombat(Vector2 body)
	{
		for (int i = 0; i < _drones.Length; i++)
		{
			if (_droneLife[i] <= 0) continue;
			Vector2 at = _dronesAt[i] + new Vector2(MathF.Sin(_time * (1.5f + i * 0.21f) + i) * 41, MathF.Sin(_time + i) * 13);
			_drones[i].Transform.Position = at;
			if (_grace <= 0 && Near(body,at,28)) Hurt();
			if (_bay == 23 && i == 5 && (int)(_time*60) % 64 == 1)
				for (int j = -1; j <= 1; j++) Launch(_pulses,at,new(-331,j*134),2.8f,1,1,Secondary);
		}
		foreach (var packet in _pulses)
		{
			if (packet.Life <= 0) continue;
			Move(packet);
			if (packet.Side == 1)
			{
				if (_grace <= 0 && SweptNear(packet.Previous,packet.Position,body,26)) { Stop(packet); Hurt(); }
				continue;
			}
			if (_secret.IsVisible && SweptNear(packet.Previous,packet.Position,_secretAt,29))
			{
				_secret.SetVisible(false); _secrets |= 1 << _bay; _hull = Math.Min(9,_hull+2); Notice("HIDDEN RESERVE FOUND"); Stop(packet);
			}
			for (int i = 0; i < _drones.Length && packet.Life > 0; i++)
			{
				if (_droneLife[i] <= 0 || !SweptNear(packet.Previous,packet.Position,_drones[i].Transform.Position, i == 5 ? 46 : 25)) continue;
				_droneLife[i]--; _drones[i].SetVisible(_droneLife[i] > 0); Stop(packet); Sound("Hit",0.24f);
				if (i == 5) _boss = _droneLife[i];
			}
		}
		if (_droneLife.All(value => value <= 0))
		{
			_cleared |= 1 << _bay;
			if (_bay == 23) Finish("ABYSS HEART QUIET");
		}
	}
	private void Hurt() { _grace = 0.93f; _hull--; Sound("Miss"); if (_hull <= 0) Finish("DIVE SIGNAL LOST"); }
	private void Notice(string text) { _notice = 2.16f; _message.Text = text; }
	protected override object Snapshot() => new { Bay = _bay, Streams = _streams, Systems = _systems, Visited = BitOperations.PopCount((uint)_visited), Map = _map, Saves = _saves, Restored = _restored, Shots = _shots, Jumps = _jumps, Pickups = _modules, Secrets = _secrets };
}
