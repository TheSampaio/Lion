using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class CircuitKnight : TierFourGame
{
	private static readonly string[] Sites = ["EMBER ARRAY", "LATTICE FOUNDRY", "WAVE VAULT", "PRISM TOWER"];
	private static readonly string[] Tools = ["BASIC", "EMBER", "LATTICE", "WAVE", "PRISM"];
	private static readonly Vector3[] Hues = [new(1,0.62f,0.40f),new(0.89f,0.64f,1),new(0.52f,0.87f,1),new(0.62f,1,0.62f)];
	private readonly Ledge[] _floor = [new(-555, 454, -202), new(542, 1380, -202), new(-75, 284, -73), new(388, 681, 22), new(784, 1070, -72)];
	private readonly float[] _ladders = [125, 580, 891];
	private readonly Entity[] _route = new Entity[4], _towers = new Entity[4], _markers = new Entity[4];
	private readonly TextRenderer[] _cards = new TextRenderer[4];
	private readonly int[] _toolEnergy = [0,18,18,18,18];
	private readonly Vector2[] _towerPositions = [new(-38,-175),new(205,-47),new(619,49),new(847,-175)];
	private readonly int[] _towerHealth = new int[4];
	private Packet[] _shots = [];
	private SpriteRenderer _knight = null!, _boss = null!;
	private Entity _camera, _gate;
	private TextRenderer _selection = null!;
	private Vector2 _foot, _bossPoint;
	private float _fall, _fire, _guard, _bossFire, _phase, _face = 1;
	private int _room = -1, _locked, _weapon, _life, _bossHealth, _jump, _climbs, _fired, _hits, _doors, _bosses;
	private bool _landed, _chart;

	protected override string Title => "Circuit Knight";
	protected override string Subtitle => "THE FOUR SWITCHYARDS";
	protected override string Brief => "PICK A SWITCHYARD / CLAIM ITS TOOL / CLEAR THE GRID";
	protected override string Controls => "A / D MOVE   W / S CLIMB   Z JUMP   SPACE FIRE   Q / E TOOL";
	protected override string[] Modes => ["ROUTE PILOT", "EXPERT CIRCUIT"];
	protected override Vector3 Accent => new(0.69f, 0.94f, 0.67f);
	protected override Vector3 Secondary => new(0.89f, 0.72f, 1);

	protected override void Build()
	{
		_camera = AttachInterfaceToCamera();
		_shots = BuildPackets(80);
		_knight = Piece("Switchyard knight", 1, Vector2.Zero, new(54, 57), Paper, 22);
		_boss = Piece("Harmonic gatekeeper", 3, Vector2.Zero, new(102, 119), Accent, 18);
		_gate = Piece("Final terminals", 2, new(1313, -145), new(62, 113), Secondary, 8).Entity;
		for (int i = 0; i < _floor.Length; i++)
		{
			var floor = _floor[i];
			Piece("Circuit deck", 2, new((floor.Left + floor.Right) / 2, floor.Top - 19), new(floor.Right - floor.Left, 38), Secondary * 0.50f, 7);
			for (float x = floor.Left + 34; x < floor.Right - 15; x += 71)
				Rect("Inspection strip", x, floor.Top - 6, 19, 4, Accent * 0.54f, 8);
		}
		for (int i = 0; i < _ladders.Length; i++)
		{
			float x = _ladders[i];
			Rect("Ladder rail", x - 13, -135, 3, 143, Secondary * 0.81f, 9);
			Rect("Ladder rail", x + 13, -135, 3, 143, Secondary * 0.81f, 9);
			for (int y = -195; y <= -69; y += 14) Rect("Ladder rung", x, y, 26, 3, Secondary * 0.74f, 9);
		}
		for (int i = 0; i < Sites.Length; i++)
		{
			float x = (i - 1.5f) * 252;
			_route[i] = Rect("Switchyard dossier", x, 35, 227, 232, new(0.10f, 0.15f, 0.23f), 76).Entity;
			_markers[i] = Piece("District insignia", 3, new(x, 73), new(75), Hues[i], 77).Entity;
			_cards[i] = Label("Switchyard name", $"{i + 1}  {Sites[i]}", x, -36, 14, Hues[i]);
			_towers[i] = Piece("Static keeper", 3, _towerPositions[i], new(41, 47), Hues[i], 13).Entity;
		}
		_selection = Label("Switchyard selector", "1-4 SELECT A SWITCHYARD", 0, 231, 25, Paper);
		ChooseRoute();
	}

	private void ChooseRoute()
	{
		_chart = true;
		_camera.Transform.Position = Vector2.Zero;
		_knight.Entity.SetVisible(false); _boss.Entity.SetVisible(false); _gate.SetVisible(false);
		foreach (var shot in _shots) Stop(shot);
		for (int i = 0; i < Sites.Length; i++)
		{
			_route[i].SetVisible(true); _markers[i].SetVisible(true); _cards[i].Entity.SetVisible(true); _towers[i].SetVisible(false);
			_cards[i].Text = (_locked & (1 << i)) != 0 ? "TOOL ACQUIRED" : $"{i + 1}  {Sites[i]}";
		}
		_selection.Entity.SetVisible(true);
		Prompt("1-4 PICK A SWITCHYARD   P PAUSE");
		Status(0, "CIRCUIT DOSSIER"); Status(1, $"TOOLS {System.Numerics.BitOperations.PopCount((uint)_locked)} / 4"); Status(2, "SELECT ROUTE");
	}
	private void OpenSite(int site)
	{
		if ((_locked & (1 << site)) != 0) return;
		_chart = false; _room = site; _doors++;
		for (int i = 0; i < Sites.Length; i++)
		{
			_route[i].SetVisible(false); _markers[i].SetVisible(false); _cards[i].Entity.SetVisible(false);
			_towers[i].SetVisible(true); _towerHealth[i] = 2 + (i + site) % 2;
		}
		_selection.Entity.SetVisible(false); _knight.Entity.SetVisible(true); _boss.Entity.SetVisible(true);
		_boss.SetColor(Hues[site]); _bossHealth = 16 + Mode * 5; _phase = 0; _bossFire = 0.8f;
		_foot = new(-326, -202); _fall = 0; _life = Mode == 0 ? 8 : 5; _guard = 1.1f;
		Prompt(Controls + "   P PAUSE"); Sound("Start");
	}
	protected override void Simulate()
	{
		if (_chart)
		{
			for (int site = 0; site < Sites.Length; site++) if (Edge(49 + site)) OpenSite(site);
			return;
		}
		_phase += Step; _guard -= Step; _fire -= Step; _bossFire -= Step;
		var heading = Drive();
		if (heading.X != 0) _face = Math.Sign(heading.X);
		bool ladder = heading.Y != 0 && _ladders.Any(x => MathF.Abs(_foot.X - x) < 31) && _foot.Y < -56;
		Vector2 previous = _foot;
		if (ladder)
		{
			_foot.Y = Math.Clamp(_foot.Y + heading.Y * 174 * Step, -202, -63); _fall = 0; _landed = false; _climbs++;
		}
		else
		{
			if (Edge(90) && _landed) { _fall = 580; _jump++; Sound("Tap", 0.24f); }
			_fall -= 1090 * Step;
			_foot += new Vector2(heading.X * 265 * Step, _fall * Step);
			_landed = false;
			foreach (var ledge in _floor)
			{
				if (!ledge.Land(previous, _foot, out var point)) continue;
				_foot.Y = point.Y; _landed = true; _fall = 0;
			}
		}
		_foot.X = Math.Clamp(_foot.X, -531, 1347);
		if (_foot.Y < -345)
		{
			_guard = 0; Hurt(); _foot = new(-321, -202); _fall = 0;
		}
		var body = _foot + new Vector2(0, 26);
		_knight.Entity.Transform.Position = body;
		_knight.FlipX = _face < 0;
		_camera.Transform.Position = new(Math.Clamp(_foot.X + 220, 0, 780), 0);
		if (Edge(81)) SelectWeapon(-1);
		if (Edge(69)) SelectWeapon(1);
		if (Fire && _fire <= 0)
		{
			int weapon = _weapon != 0 && _toolEnergy[_weapon] == 0 ? 0 : _weapon;
			if (weapon > 0) _toolEnergy[weapon]--;
			_fire = weapon == 2 ? 0.36f : 0.21f; _fired++;
			Launch(_shots, body + new Vector2(_face * 27, 2), new(_face * (weapon == 1 ? 760 : 658), weapon == 3 ? 125 : 0), 1.35f, 0, weapon == 0 ? 1 : 3, weapon == 0 ? Secondary : Hues[weapon - 1]);
			if (weapon == 4) Launch(_shots, body, new(_face * 615, -150), 1.2f, 0, 2, Hues[3]);
			Sound("Tap", 0.21f);
		}
		_bossPoint = new(1151 + MathF.Sin(_phase * (1.7f + _room * 0.23f)) * 73, -149 + MathF.Abs(MathF.Sin(_phase * 1.6f)) * (22 + _room * 16));
		_boss.Entity.Transform.Position = _bossPoint;
		if (_bossHealth > 0 && _foot.X > 669 && _bossFire <= 0)
		{
			_bossFire = 0.69f - _room * 0.075f;
			var speed = Unit(body - _bossPoint) * 382;
			for (int i = -1; i <= 1; i++) Launch(_shots, _bossPoint, speed + new Vector2(0, i * (65 + _room * 19)), 2.2f, 1, 1, Hues[_room]);
		}
		foreach (var shot in _shots)
		{
			if (shot.Life <= 0) continue;
			Move(shot);
			if (shot.Side == 1)
			{
				if (_guard <= 0 && SweptNear(shot.Previous, shot.Position, body, 23)) { Stop(shot); Hurt(); }
				continue;
			}
			for (int i = 0; i < _towers.Length; i++)
			{
				if (_towerHealth[i] <= 0 || !SweptNear(shot.Previous, shot.Position, _towerPositions[i], 22)) continue;
				_towerHealth[i] -= shot.Power; _hits++; Stop(shot); _towers[i].SetVisible(_towerHealth[i] > 0); Sound("Hit", 0.25f); break;
			}
			if (shot.Life <= 0 || _bossHealth <= 0 || !SweptNear(shot.Previous, shot.Position, _bossPoint, 48)) continue;
			_bossHealth -= shot.Power; _hits++; Stop(shot);
			if (_bossHealth <= 0)
			{
				_bosses++; _locked |= 1 << _room; _toolEnergy[_room + 1] = 18; _weapon = _room + 1;
				_boss.Entity.SetVisible(false); Sound("Clear");
			}
		}
		_gate.SetVisible(_bossHealth <= 0);
		if (_bossHealth <= 0 && _foot.X > 1290)
		{
			if (_locked == 15) Finish("ALL CIRCUITS RESTORED"); else ChooseRoute();
		}
		Status(0, $"{Sites[_room]}   LIFE {_life}");
		Status(1, _weapon == 0 ? "BASIC PULSE" : $"{Tools[_weapon]} {_toolEnergy[_weapon]:00}");
		Status(2, _bossHealth <= 0 ? "TOOL ACQUIRED" : _foot.X > 671 ? $"KEEPER {_bossHealth:00}" : "FIND THE KEEPER");
	}
	private void SelectWeapon(int delta)
	{
		for (int i = 0; i < Tools.Length; i++)
		{
			_weapon = (_weapon + delta + Tools.Length) % Tools.Length;
			if (_weapon == 0 || (_locked & (1 << (_weapon - 1))) != 0) return;
		}
	}
	private void Hurt()
	{
		if (_guard > 0) return;
		_guard = 1.15f; _life--; Sound("Miss");
		if (_life <= 0) Finish("CIRCUIT OVERLOAD");
	}
	protected override object Snapshot() => new { Site = _room, Selected = _doors, Shots = _fired, Hits = _hits, Jumps = _jump, Climb = _climbs, Wins = _bosses, Modules = _locked };
}
