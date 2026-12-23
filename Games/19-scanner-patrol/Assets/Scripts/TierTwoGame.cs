using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public abstract class TierTwoGame : ArcadeGame
{
	protected const float Step = 1f / 60;
	private readonly HashSet<int> _held = [];
	private float _accumulator;

	protected sealed override void Tick(float dt)
	{
		_accumulator += dt;
		while (_accumulator >= Step && Playing)
		{
			_accumulator -= Step;
			Simulate();
		}
	}

	protected abstract void Simulate();
	protected static bool Key(int code) => Input.GetKey(code);
	protected bool Edge(int code)
	{
		if (Key(code)) return _held.Add(code);
		_held.Remove(code);
		return false;
	}
	protected Vector2 Drive() => Vector2.Clamp(new(Axis(0, 1) + Axis(4, 5), Axis(3, 2) + Axis(7, 6)), -Vector2.One, Vector2.One);
	protected static Vector2 Unit(Vector2 value) => value.LengthSquared() > 0.0001f ? Vector2.Normalize(value) : Vector2.Zero;
	protected static float Wrap(float x, float extent) => x > extent ? x - extent * 2 : x < -extent ? x + extent * 2 : x;
	protected SpriteRenderer Piece(string name, int index, Vector2 position, Vector2 size, Vector3 color, int order = 10)
		=> Sprite(name, $"Art/Piece{index}.png", position, size, order, color);
	protected static void Paint(SpriteRenderer sprite, Vector2 position, Vector3 color, bool visible = true)
	{
		sprite.Entity.Transform.Position = position;
		sprite.SetColor(color);
		sprite.Entity.SetVisible(visible);
	}
}
