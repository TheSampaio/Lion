using System.Numerics;
using Lion.Engine;

namespace LionArcade;

public abstract class TierFourGame : TierThreeGame
{
	protected sealed class Packet(SpriteRenderer art)
	{
		public readonly SpriteRenderer Art = art;
		public Vector2 Position, Previous, Velocity;
		public float Life;
		public int Side, Power;
	}

	protected Packet[] BuildPackets(int capacity, int order = 17)
	{
		var packets = new Packet[capacity];
		for (int i = 0; i < capacity; i++)
		{
			var art = Rect("Projectile", 0, 0, 13, 5, Paper, order);
			art.Entity.SetVisible(false);
			packets[i] = new Packet(art);
		}
		return packets;
	}

	protected static bool Launch(Packet[] pool, Vector2 from, Vector2 speed, float life, int side, int power, Vector3 tint)
	{
		foreach (var packet in pool)
		{
			if (packet.Life > 0) continue;
			packet.Position = packet.Previous = from;
			packet.Velocity = speed;
			packet.Life = life;
			packet.Side = side;
			packet.Power = power;
			packet.Art.Entity.Transform.State = new() { Position = from, Scale = new(1 + (power - 1) * 0.35f, 1), Rotation = MathF.Atan2(speed.Y, speed.X) * 180 / MathF.PI };
			packet.Art.SetColor(tint);
			packet.Art.Entity.SetVisible(true);
			return true;
		}
		return false;
	}

	protected static void Move(Packet packet)
	{
		packet.Previous = packet.Position;
		packet.Position += packet.Velocity * Step;
		packet.Life -= Step;
		packet.Art.Entity.Transform.Position = packet.Position;
		if (packet.Life <= 0) Stop(packet);
	}

	protected static void Stop(Packet packet)
	{
		packet.Life = 0;
		packet.Art.Entity.SetVisible(false);
	}

	protected static bool SweptNear(Vector2 from, Vector2 to, Vector2 center, float radius)
	{
		Vector2 segment = to - from;
		float length = segment.LengthSquared();
		float along = length > 0 ? Math.Clamp(Vector2.Dot(center - from, segment) / length, 0, 1) : 0;
		return Near(from + segment * along, center, radius);
	}

	protected bool MouseEdge(int button)
	{
		bool pressed = Input.GetMouseButton(button);
		if (pressed && !_mouse[button]) { _mouse[button] = true; return true; }
		if (!pressed) _mouse[button] = false;
		return false;
	}
	private readonly bool[] _mouse = new bool[8];
}
