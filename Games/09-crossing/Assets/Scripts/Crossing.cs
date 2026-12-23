using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class Crossing : ArcadeGame
{
	private const float Step = 1f / 60, HopTime = 0.14f, HalfWidth = 540;
	private const int TrafficLayer = 5, RaftLayer = 6, DockLayer = 7, CourierLayer = 8;
	private static readonly float[] DockX = [-448, -224, 0, 224, 448];
	private static readonly float[] Speeds = [0, 145, -172, 120, 0, 88, -99, 80, 0];
	private readonly Traffic[] _traffic = new Traffic[24];
	private readonly Entity[] _query = new Entity[6], _dock = new Entity[5];
	private readonly SpriteRenderer[] _lamps = new SpriteRenderer[5];
	private readonly Dictionary<Entity, Traffic> _byEntity = [];
	private readonly bool[] _filled = new bool[5];
	private Entity _courier;
	private RigidBody2D _body = null!;
	private TextRenderer _cue = null!;
	private float _clock, _time, _hopAge, _rest, _hudAge;
	private Vector2 _position, _from, _to;
	private int _row, _destinationRow, _route, _attempts, _delivered, _total, _lost, _carried, _triggers, _hops;
	private bool _hopping, _routeTransition;
	private string _cause = "";
	private sealed class Traffic(Entity entity, RigidBody2D body, int row, int index, float width)
	{
		internal readonly Entity Entity = entity;
		internal readonly RigidBody2D Body = body;
		internal readonly int Row = row, Index = index;
		internal readonly float Width = width;
		internal float X, Speed;
	}
	protected override string Title => "Crossing";
	protected override string Subtitle => "GLASSWATER LIGHT RUN";
	protected override string Brief => "LIGHT FIVE MOORINGS / WATCH THE CURRENT";
	protected override string Controls => "WASD OR ARROWS HOP    HOLD TO REPEAT";
	protected override string[] Modes => ["DAY ROUTE / 5 ATTEMPTS", "NIGHT ROUTE / 3 ATTEMPTS"];
	protected override Vector3 Accent => new(0.88f, 0.94f, 0.53f);
	protected override Vector3 Secondary => new(0.43f, 0.88f, 0.87f);
	private static float Y(int row) => -224 + row * 55;
	private float Timer => (Mode == 0 ? 28 : 21) - _route * 2;

	protected override void Build()
	{
		for (int row = 0; row <= 8; row++)
		{
			Vector3 color = row is 0 or 4 or 8 ? new(0.14f, 0.25f, 0.20f) :
				row < 4 ? new(0.13f, 0.16f, 0.19f) : new(0.07f, 0.21f, 0.25f);
			Rect("Lane bed", 0, Y(row), 1102, 54, color, -9);
			for (int i = 0; i < 15 && row != 8; i++)
			{
				float x = (i - 7) * 72 + (row % 2) * 12;
				Rect(row is 0 or 4 ? "Footpath seam" : row < 4 ? "Road marking" : "Water ripple",
					x, Y(row) - 23 + i % 2 * 7, row < 5 ? 30 : 37, 2, color * (row < 5 ? 1.43f : 1.67f), -7);
			}
		}
		_cue = Label("Courier message", "", 0, -278, 15, Paper);
		_courier = Sprite("Marsh courier", "Art/Piece1.png", new(0, Y(0)), new(39), 20, Accent).Entity;
		_body = Box(_courier, new(22), BodyType.Kinematic, layer: CourierLayer, mask: 1u << DockLayer);
		int laneItem = 0;
		for (int row = 1; row <= 7; row++)
		{
			if (row == 4) continue;
			bool water = row >= 5;
			float width = water ? (row == 6 ? 173 : 142) : (row == 2 ? 105 : 83);
			for (int i = 0; i < 4; i++)
			{
				var art = Sprite(water ? "Freight raft" : "Service rover", water ? "Art/Piece3.png" : "Art/Piece2.png",
					new(0, Y(row)), new(width + 8, water ? 46 : 43), 9, water ? Secondary * 0.72f : new Vector3(1, 0.63f + row * 0.075f, 0.41f));
				var body = Box(art.Entity, new(width, 36), BodyType.Kinematic, layer: water ? RaftLayer : TrafficLayer, mask: 0);
				var item = new Traffic(art.Entity, body, row, i, width);
				_traffic[laneItem++] = item;
				_byEntity.Add(item.Entity, item);
			}
		}
		for (int i = 0; i < _dock.Length; i++)
		{
			_lamps[i] = Sprite("Mooring light", "Art/Piece0.png", new(DockX[i], Y(8)), new(25), 12, Dim * 0.52f);
			var sensor = Rect("Mooring occupancy", DockX[i], Y(8), 117, 43, Secondary * 0.29f, 2).Entity;
			sensor.AddComponent<RigidBody2D>(item => item.Configure(BodyType.Static));
			sensor.AddComponent<BoxCollider2D>(shape =>
			{
				shape.Configure(new(117, 43), trigger: true);
				shape.Layer = DockLayer;
				shape.CollidesWith = 1u << CourierLayer;
			});
			sensor.AddBehaviour<MooringSensor>().Entered = other => { if (other == _courier) _triggers++; };
			_dock[i] = sensor;
		}
		_attempts = Mode == 0 ? 5 : 3;
		BeginRoute();
	}

	private void BeginRoute()
	{
		_route++;
		_delivered = 0;
		Array.Clear(_filled);
		foreach (var lamp in _lamps) lamp.SetColor(Dim * 0.52f);
		foreach (var item in _traffic)
		{
			item.X = -490 + item.Index * 275 + (item.Row * 89 % 167);
			item.Speed = Speeds[item.Row] * (1 + (Mode + _route - 1) * 0.24f);
			item.Body.SetPosition(new(item.X, Y(item.Row)));
		}
		_routeTransition = false;
		ResetCourier(_route == 1 ? "FIND AN OPEN MOORING" : "SECOND ROUTE / STRONGER CURRENT");
	}

	private void ResetCourier(string message)
	{
		_row = _destinationRow = 0;
		_hopping = false;
		_rest = 0.78f;
		_time = Timer;
		Place(new(0, Y(0)));
		_cue.Text = message;
		Hud();
	}

	protected override void Tick(float dt)
	{
		_clock += dt;
		while (_clock >= Step && Playing)
		{
			_clock -= Step;
			UpdateLanes();
			Simulate();
		}
	}

	private void UpdateLanes()
	{
		foreach (var item in _traffic)
		{
			item.X += item.Speed * Step;
			if (item.X > 647) item.X -= 1294;
			if (item.X < -647) item.X += 1294;
			item.Body.SetPosition(new(item.X, Y(item.Row)));
		}
	}

	private void Simulate()
	{
		if (_rest > 0)
		{
			_rest -= Step;
			if (_rest <= 0)
			{
				if (_routeTransition) BeginRoute();
				else _cue.Text = "";
			}
			return;
		}
		_time -= Step;
		if (_time <= 0) { Lose("TIME EXPIRED"); return; }
		if ((_hudAge += Step) >= 0.12f) { _hudAge = 0; Hud(); }
		if (_hopping)
		{
			_hopAge += Step;
			float ratio = Math.Min(1, _hopAge / HopTime);
			Place(Vector2.Lerp(_from, _to, ratio));
			_courier.Transform.Scale = new(1 + MathF.Sin(ratio * MathF.PI) * 0.22f);
			if (ratio < 1) return;
			_courier.Transform.Scale = Vector2.One;
			_hopping = false;
			_row = _destinationRow;
		}
		if (!CheckLane()) return;
		Vector2 movement = new(Axis(0, 1) + Axis(4, 5), Axis(3, 2) + Axis(7, 6));
		if (movement == Vector2.Zero) return;
		int xDirection = movement.Y == 0 ? Math.Sign(movement.X) : 0;
		int next = Math.Clamp(_row + Math.Sign(movement.Y), 0, 8);
		var destination = new Vector2(Math.Clamp(_position.X + xDirection * 56, -HalfWidth, HalfWidth), Y(next));
		if (destination == _position) return;
		_from = _position; _to = destination;
		_destinationRow = next;
		_hopping = true;
		_hopAge = 0;
		_hops++;
	}

	private bool CheckLane()
	{
		if (_row is >= 1 and <= 3 &&
			World.OverlapBox(_position, new(19), Span<Entity>.Empty, layers: 1u << TrafficLayer) > 0)
		{
			Lose("SERVICE LANE COLLISION");
			return false;
		}
		if (_row is >= 5 and <= 7)
		{
			int count = World.OverlapBox(_position, new(16, 14), _query, layers: 1u << RaftLayer);
			Traffic? carrier = null;
			for (int i = 0; i < Math.Min(count, _query.Length); i++)
			{
				if (_byEntity.TryGetValue(_query[i], out var raft) && MathF.Abs(raft.X - _position.X) < raft.Width / 2)
				{ carrier = raft; break; }
			}
			if (carrier is null || MathF.Abs(_position.X) > HalfWidth) { Lose("SWEPT DOWNSTREAM"); return false; }
			Place(_position + new Vector2(carrier.Speed * Step, 0));
			_carried++;
		}
		if (_row == 8)
		{
			int count = World.OverlapBox(_position, new(8), _query, layers: 1u << DockLayer);
			if (count == 0) { Lose("MISSED MOORING"); return false; }
			int dock = Array.IndexOf(_dock, _query[0]);
			if (dock < 0 || _filled[dock]) { Lose("MOORING OCCUPIED"); return false; }
			_filled[dock] = true;
			_lamps[dock].SetColor(Accent);
			_delivered++;
			_total++;
			Sound("Clear", 0.59f);
			if (_delivered != 5) ResetCourier("LIGHT DELIVERED");
			else if (_route == 2) Finish("GLASSWATER LIT");
			else { _routeTransition = true; _rest = 1.15f; _cue.Text = "ALL MOORINGS LIT"; Hud(); }
			return false;
		}
		return true;
	}

	private void Place(Vector2 point)
	{
		_position = point;
		_courier.Transform.Position = point;
		_body.SetPosition(point);
	}

	private void Lose(string cause)
	{
		_cause = cause;
		_lost++;
		_attempts--;
		Sound("Miss");
		if (_attempts == 0) { Hud(); Finish("ROUTE CLOSED"); }
		else ResetCourier(cause);
	}

	private void Hud()
	{
		Status(0, $"ROUTE {_route} / 2   LIGHTS {_delivered}");
		Status(1, $"TIME {Math.Max(0, _time):00}");
		Status(2, $"ATTEMPTS {_attempts}   TOTAL {_total}");
	}
	protected override object Snapshot() => new
	{
		Route = _route, Row = _row, TargetRow = _destinationRow, X = _position.X, Y = _position.Y, Hopping = _hopping,
		Ready = _rest <= 0, Time = _time, Attempts = _attempts, Delivered = _delivered, Total = _total, Hops = _hops,
		Carried = _carried, Triggers = _triggers, Lost = _lost, Cause = _cause, Filled = _filled,
		Lanes = _traffic.Select(t => new { t.Row, t.Speed, t.Width, t.X }).ToArray()
	};
}

public sealed class MooringSensor : Behaviour
{
	internal Action<Entity>? Entered { get; set; }
	public override void OnTriggerEnter(Entity other) => Entered?.Invoke(other);
}
