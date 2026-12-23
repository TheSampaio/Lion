using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public sealed class Walkers : TierFourGame
{
	private const int W = 284, H = 131, Total = 46;
	private const float Scale = 3.92f;
	private static readonly Vector2 Origin = new(-557, -246);
	private static readonly string[] Names = ["DIG", "BRIDGE", "BLOCK", "FLOAT", "CLIMB"];
	private static readonly Vector3[] Earth = [new(0.34f,0.34f,0.55f),new(0.44f,0.41f,0.65f),new(0.57f,0.50f,0.74f),new(0.71f,0.62f,0.81f)];
	private readonly PixelMask _terrain = new(W, H);
	private readonly List<SpriteRenderer>[] _rows = new List<SpriteRenderer>[H];
	private readonly bool[] _dirty = new bool[H];
	private readonly Walker[] _walkers = new Walker[Total];
	private readonly int[] _supplies = new int[5];
	private readonly SpriteRenderer[] _tool = new SpriteRenderer[5];
	private SpriteRenderer _focus = null!;
	private Entity _port, _exit;
	private TextRenderer _message = null!;
	private Vector2 _start, _end;
	private float _spawnTick, _beat, _timer, _hint;
	private int _stage, _born, _rescued, _lost, _selected, _skill, _assigned, _carved, _placed, _goal;
	private bool _fast;
	private sealed class Walker(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public int X, Y, Facing, Fall, Job, Progress;
		public bool Active, Floater, Climber;
	}

	protected override string Title => "Walkers";
	protected override string Subtitle => "BEACON RIDGE RESCUE";
	protected override string Brief => "GUIDE THE SURVEY CREW THROUGH EDITABLE TERRAIN";
	protected override string Controls => "1-5 TOOLS   CLICK WALKER   TAB NEXT   SPACE ASSIGN   Q SPEED";
	protected override string[] Modes => ["RESCUE PLANNER", "SHORT SHIFT"];
	protected override Vector3 Accent => new(1, 0.80f, 0.51f);
	protected override Vector3 Secondary => new(0.72f, 0.78f, 1);

	private static Vector2 WorldPoint(float x, float y) => Origin + new Vector2(x, y) * Scale;
	protected override void Build()
	{
		for (int row = 0; row < H; row++) _rows[row] = [];
		for (int i = 0; i < _walkers.Length; i++)
		{
			var art = Piece("Survey walker", 1, Vector2.Zero, new(23, 31), Accent, 16);
			art.Entity.SetVisible(false); _walkers[i] = new(art);
		}
		_port = Piece("Rescue airlift hatch", 2, Vector2.Zero, new(47), Secondary, 9).Entity;
		_exit = Piece("Signal beacon", 2, Vector2.Zero, new(53, 67), Accent, 12).Entity;
		_focus = Piece("Selected worker marker", 0, Vector2.Zero, new(11), Accent, 20);
		for (int i = 0; i < _tool.Length; i++)
		{
			float x = (i - 2) * 148;
			_tool[i] = Rect("Skill tray", x, -269, 140, 23, Secondary * 0.31f, 11);
			Label("Skill label", $"{i + 1} {Names[i]}", x, -268, 13, Paper);
		}
		_message = Label("Rescue notice", "", 0, 263, 14, Secondary);
		LoadRidge();
	}

	private void LoadRidge()
	{
		_stage++; _born = _rescued = _lost = 0; _selected = 0; _spawnTick = 0.10f;
		_goal = Mode == 0 ? 21 + _stage * 2 : 26 + _stage * 2;
		_timer = Mode == 0 ? 102 : 78;
		int[] stock = [8, 10, 5, 9, 7]; stock.CopyTo(_supplies, 0);
		_terrain.Clear();
		_terrain.Fill(0, 0, W, 11, true);
		_terrain.Fill(4, 11, 79, 43, true);
		_terrain.Fill(89, 11, 52, 32 + _stage * 2, true);
		_terrain.Fill(139, 11, 36, 50 - _stage * 3, true);
		_terrain.Fill(174, 11, 46, 26, true);
		_terrain.Fill(225, 11, 55, 38 + _stage, true);
		_terrain.Fill(62 + _stage * 5, 54, 9 + _stage, 21 + _stage, true);
		_terrain.Disk(141 + _stage * 3, 67, 16, true);
		_terrain.Disk(170, 48 + _stage * 2, 9, false);
		_terrain.Fill(216, 11, 12, 16, false);
		_start = new(22, 66); _end = new(260, 50 + _stage);
		_port.Transform.Position = WorldPoint(_start.X, _start.Y + 7);
		_exit.Transform.Position = WorldPoint(_end.X, _end.Y + 7);
		Array.Fill(_dirty, true);
		foreach (var walker in _walkers) { walker.Active = false; walker.Art.Entity.SetVisible(false); }
		Notice("OPEN A ROUTE TO THE BEACON");
	}
	protected override void Simulate()
	{
		float clock = Step * (_fast ? 2.6f : 1);
		_timer -= clock;
		_hint -= Step;
		if (Edge(81)) _fast = !_fast;
		for (int i = 0; i < Names.Length; i++) if (Edge(49 + i)) _skill = i;
		if (Edge(258)) NextWalker();
		if (MouseEdge(0)) Pick(Input.PointerPosition);
		if (Edge(32)) Assign(_selected);
		if ((_spawnTick -= clock) <= 0 && _born < Total)
		{
			var walker = _walkers[_born++];
			walker.X = (int)_start.X; walker.Y = (int)_start.Y; walker.Active = true; walker.Facing = 1; walker.Fall = 0; walker.Job = 0; walker.Progress = 0; walker.Floater = walker.Climber = false;
			walker.Art.Entity.SetVisible(true); _spawnTick = 0.53f - _stage * 0.04f;
		}
		_beat += clock;
		while (_beat >= 0.071f)
		{
			_beat -= 0.071f;
			foreach (var walker in _walkers) if (walker.Active) Act(walker);
		}
		for (int row = 0; row < H; row++) if (_dirty[row]) RepaintRow(row);
		var selected = _walkers[_selected];
		_focus.Entity.SetVisible(selected.Active);
		if (selected.Active) _focus.Entity.Transform.Position = WorldPoint(selected.X, selected.Y + 11);
		for (int i = 0; i < _tool.Length; i++) _tool[i].SetColor(i == _skill ? Accent * 0.58f : Secondary * 0.26f);
		Status(0, $"RIDGE {_stage}/4   {Math.Max(0,(int)Math.Ceiling(_timer)):000}S");
		Status(1, $"SAFE {_rescued:00} / {_goal}   LOST {_lost:00}");
		Status(2, $"{Names[_skill]} {_supplies[_skill]:00}   {(_fast ? "FAST" : "LIVE")}");
		if (_rescued >= _goal) Prompt("QUOTA MET   N NEXT RIDGE   OR KEEP RESCUING");
		if (_hint <= 0) _message.Text = "";
		if (_rescued >= _goal && (_born == Total && _rescued + _lost == Total || _timer <= 0 || Edge(78)))
		{
			if (_stage == 4) Finish("RIDGE CREW RESCUED"); else { Sound("Clear"); LoadRidge(); }
		}
		else if (_timer <= 0 || _lost > Total - _goal) Finish("RESCUE WINDOW CLOSED");
	}
	private void Pick(Vector2 pointer)
	{
		if (pointer.Y is > -282 and < -254)
		{
			int index = (int)MathF.Floor((pointer.X + 366) / 148);
			if ((uint)index < Names.Length) _skill = index;
			return;
		}
		float best = 44 * 44;
		int closest = -1;
		for (int i = 0; i < _born; i++)
		{
			if (!_walkers[i].Active) continue;
			float distance = Vector2.DistanceSquared(WorldPoint(_walkers[i].X, _walkers[i].Y + 3), pointer);
			if (distance >= best) continue;
			best = distance; closest = i;
		}
		if (closest >= 0) { _selected = closest; Assign(closest); }
	}
	private void NextWalker()
	{
		for (int i = 0; i < Total; i++)
		{
			_selected = (_selected + 1) % Total;
			if (_walkers[_selected].Active) return;
		}
	}
	private void Assign(int index)
	{
		var walker = _walkers[index];
		if (!walker.Active || _supplies[_skill] == 0 || walker.Job == _skill + 1
			|| _skill == 3 && walker.Floater || _skill == 4 && walker.Climber) return;
		_supplies[_skill]--; _assigned++;
		if (_skill == 3) walker.Floater = true;
		else if (_skill == 4) walker.Climber = true;
		else { walker.Job = _skill + 1; walker.Progress = 0; }
		Notice($"{Names[_skill]} ASSIGNED"); Sound("Tap", 0.32f);
	}
	private void Act(Walker walker)
	{
		if (walker.Y < 11 || walker.Fall > (walker.Floater ? 78 : 33))
		{
			Retire(walker, false); return;
		}
		if (Math.Abs(walker.X - _end.X) < 7 && Math.Abs(walker.Y - _end.Y) < 12)
		{
			Retire(walker, true); return;
		}
		if (walker.Job == 1)
		{
			int x = walker.X + walker.Facing * 3, y = walker.Y + 2;
			int edits = _terrain.Disk(x, y, 7, false);
			_carved += edits;
			if (edits > 0) Dirty(y - 7, y + 7);
			if (++walker.Progress > 14) walker.Job = 0;
		}
		if (walker.Job == 2 && walker.Progress < 24)
		{
			int left = walker.X + (walker.Facing > 0 ? 0 : -6);
			_placed += _terrain.Fill(left, walker.Y - 1, 7, 2, true);
			Dirty(walker.Y - 1, walker.Y);
			walker.X = Math.Clamp(walker.X + walker.Facing * 2, 3, W - 4); walker.Y++;
			if (++walker.Progress >= 24) walker.Job = 0;
		}
		else if (!_terrain.IsSolid(walker.X, walker.Y - 1))
		{
			int drop = walker.Floater ? 1 : 2;
			for (int i = 0; i < drop && !_terrain.IsSolid(walker.X, walker.Y - 1); i++) { walker.Y--; walker.Fall++; }
		}
		else if (walker.Job != 3)
		{
			walker.Fall = 0;
			int next = walker.X + walker.Facing;
			if (_walkers.Any(other => other != walker && other.Active && other.Job == 3 && Math.Abs(other.X - next) <= 2 && Math.Abs(other.Y - walker.Y) < 5))
				walker.Facing *= -1;
			else if (next < 3 || next >= W - 3) walker.Facing *= -1;
			else if (!_terrain.IsSolid(next, walker.Y) && !_terrain.IsSolid(next, walker.Y + 3)) walker.X = next;
			else if (!_terrain.IsSolid(next, walker.Y + 2) && !_terrain.IsSolid(next, walker.Y + 4)) { walker.X = next; walker.Y += 2; }
			else if (walker.Climber && walker.Y < H - 5) walker.Y += 2;
			else walker.Facing *= -1;
		}
		walker.Art.Entity.Transform.Position = WorldPoint(walker.X, walker.Y + 3);
		walker.Art.FlipX = walker.Facing < 0;
		walker.Art.SetColor(walker.Job > 0 ? Secondary : walker.Floater ? new(0.54f,1,0.77f) : Accent);
	}
	private void Retire(Walker walker, bool rescued)
	{
		walker.Active = false; walker.Art.Entity.SetVisible(false);
		if (rescued) { _rescued++; Sound("Hit", 0.19f); } else _lost++;
	}
	private void Dirty(int first, int last)
	{
		for (int row = Math.Max(0, first); row <= Math.Min(H - 1, last); row++) _dirty[row] = true;
	}
	private void RepaintRow(int row)
	{
		_dirty[row] = false;
		var cells = _terrain.Row(row);
		var spans = _rows[row];
		int used = 0;
		for (int x = 0; x < W;)
		{
			if (!cells[x]) { x++; continue; }
			int left = x;
			while (x < W && cells[x]) x++;
			var point = WorldPoint((x + left) * 0.5f, row + 0.5f);
			Vector3 tint = Earth[row % Earth.Length] * (row > 35 ? 0.91f : 0.69f);
			if (used == spans.Count) spans.Add(Rect("Terrain span", point.X, point.Y, 2, Scale, tint, 6));
			var sprite = spans[used++];
			sprite.SetRegion(Vector2.Zero, Vector2.One, new((x - left) * Scale + 0.012f, Scale + 0.012f));
			Paint(sprite, point, tint);
		}
		for (int i = used; i < spans.Count; i++) spans[i].Entity.SetVisible(false);
	}
	private void Notice(string text) { _hint = 3.0f; _message.Text = text; }
	protected override object Snapshot() => new { Ridge = _stage, Born = _born, Safe = _rescued, Lost = _lost, Assigned = _assigned, PixelsCarved = _carved, PixelsPlaced = _placed, Fast = _fast };
}
