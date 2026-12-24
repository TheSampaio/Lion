using System.Numerics;
using Hearthling.Sim;
using Lion.Engine;

namespace Hearthling;

/// <summary>
/// The placeholder pet, built from circles and boxes (UI-06). It rebuilds only when its look changes and
/// otherwise moves, bobs, blinks and tints the shapes it has. Final art replaces this class alone.
/// </summary>
public sealed class PetView
{
	public static readonly Vector3[] Coats =
	[
		new(0.96f, 0.80f, 0.55f), new(0.85f, 0.85f, 0.90f), new(0.55f, 0.40f, 0.30f), new(0.98f, 0.62f, 0.70f),
		new(0.55f, 0.75f, 0.95f), new(0.60f, 0.85f, 0.55f), new(0.75f, 0.60f, 0.92f), new(0.30f, 0.30f, 0.36f),
	];
	public static readonly string[] CoatNames = ["Honey", "Cloud", "Cocoa", "Blossom", "Sky", "Moss", "Lilac", "Shadow"];
	public static readonly Vector3[] EyeColors =
	[
		new(0.15f, 0.12f, 0.10f), new(0.20f, 0.45f, 0.85f), new(0.25f, 0.65f, 0.30f),
		new(0.80f, 0.55f, 0.10f), new(0.65f, 0.20f, 0.70f), new(0.85f, 0.20f, 0.25f),
	];
	public static readonly string[] EyeNames = ["Dark", "Blue", "Green", "Amber", "Violet", "Ruby"];
	public static readonly string[] PatternNames = ["Plain", "Spots", "Stripes", "Patches"];
	public static readonly string[] BuildNames = ["Small", "Medium", "Large"];

	readonly Scene _scene;
	readonly int _order;
	Entity _root;
	readonly List<(SpriteRenderer Sprite, Vector3 Color)> _body = [];
	readonly List<Entity> _openEyes = [], _closedEyes = [];
	string _key = "";
	float _time, _x, _blink = 3;
	public float TargetX;
	public float BaseY = -150;

	public PetView(Scene scene, int order = 30)
	{
		_scene = scene;
		_order = order;
	}

	public float X => _x;

	public void Destroy()
	{
		if (_root.IsValid) _root.Destroy();
		_root = default;
		_key = "";
		_body.Clear();
		_openEyes.Clear();
		_closedEyes.Clear();
	}

	/// <summary>Draws a pet, or a preview of one at creation, at a fixed spot.</summary>
	public void Update(float dt, Catalog catalog, Pet pet, bool asleep, bool ill, float scaleOverride = 0)
	{
		string equipped = string.Join(",", pet.Equipped.OrderBy(e => e.Key).Select(e => e.Value));
		string key = $"{pet.Species}|{pet.Stage}|{pet.Form}|{pet.Look.Coat}|{pet.Look.Pattern}|{pet.Look.Eyes}|{pet.Look.Build}|{equipped}|{scaleOverride}";
		if (key != _key || !_root.IsValid)
		{
			Destroy();
			_key = key;
			Build(catalog, pet, scaleOverride);
		}
		_time += dt;
		_x += Math.Clamp(TargetX - _x, -140 * dt, 140 * dt);
		float bob = asleep ? MathF.Sin(_time * 1.2f) * 2 : MathF.Abs(MathF.Sin(_time * 3)) * 6;
		_root.Transform.Position = new Vector2(_x, BaseY + bob);

		_blink -= dt;
		bool closed = asleep || _blink < 0.12f;
		if (_blink < 0) _blink = 2.5f + (_time * 7.3f % 2);
		foreach (var e in _openEyes) e.SetVisible(!closed);
		foreach (var e in _closedEyes) e.SetVisible(closed);
		var tint = ill ? new Vector3(0.75f, 0.95f, 0.75f) : Vector3.One;
		foreach (var (sprite, color) in _body) sprite.SetColor(color * tint);
	}

	void Build(Catalog catalog, Pet pet, float scaleOverride)
	{
		_root = _scene.CreateEntity("Pet");
		_root.Transform.Position = new Vector2(_x, BaseY);
		var stage = catalog.Stage(pet.Stage);
		float build = pet.Look.Build switch { 0 => 0.85f, 2 => 1.15f, _ => 1f };
		float s = (scaleOverride > 0 ? scaleOverride : stage.Scale) * build;
		var coat = Coats[pet.Look.Coat % Coats.Length];
		if (pet.Form == Form.Radiant) coat = Vector3.Min(Vector3.One, coat * 1.12f);
		if (pet.Form == Form.Scruffy) coat *= 0.78f;
		var dark = coat * 0.65f;
		var light = Vector3.Min(Vector3.One, coat * 1.18f + new Vector3(0.08f));

		Shape("Shadow", 0, -62 * s, 120 * s, 22 * s, new Vector3(0.05f, 0.05f, 0.08f), -3, circle: true, tinted: false);
		if (pet.Stage == LifeStage.Egg)
		{
			Shape("Egg", 0, 0, 96 * s, 120 * s, new Vector3(0.97f, 0.94f, 0.86f), 0, true);
			Shape("EggSpot", -18 * s, 18 * s, 22 * s, 22 * s, coat, 1, true);
			Shape("EggSpot", 22 * s, -14 * s, 28 * s, 28 * s, coat, 1, true);
			Shape("EggSpot", 4 * s, 40 * s, 14 * s, 14 * s, coat, 1, true);
			return;
		}

		var species = catalog.SpeciesOf(pet.Species);
		switch (species.Tail)
		{
			case "wing":
				Shape("Wing", -70 * s, 20 * s, 80 * s, 110 * s, light, -2, true);
				Shape("Wing", 70 * s, 20 * s, 80 * s, 110 * s, light, -2, true);
				break;
			case "spade":
				Shape("Tail", 66 * s, -30 * s, 50 * s, 10 * s, dark, -2);
				Shape("TailTip", 92 * s, -30 * s, 18 * s, 18 * s, dark, -2, rotation: 45);
				break;
			case "curl":
				Shape("Tail", 62 * s, -20 * s, 22 * s, 22 * s, dark, -2, true);
				break;
			default:
				Shape("Tail", 58 * s, -34 * s, 34 * s, 34 * s, light, -2, true);
				break;
		}
		switch (species.Ears)
		{
			case "long":
				Shape("Ear", -24 * s, 82 * s, 22 * s, 70 * s, coat, -1, true);
				Shape("Ear", 24 * s, 82 * s, 22 * s, 70 * s, coat, -1, true);
				break;
			case "flop":
				Shape("Ear", -52 * s, 30 * s, 28 * s, 44 * s, dark, 2, true);
				Shape("Ear", 52 * s, 30 * s, 28 * s, 44 * s, dark, 2, true);
				break;
			case "antenna":
				Shape("Stalk", -16 * s, 70 * s, 4 * s, 40 * s, dark, -1);
				Shape("Stalk", 16 * s, 70 * s, 4 * s, 40 * s, dark, -1);
				Shape("Tip", -16 * s, 92 * s, 12 * s, 12 * s, Palette.Warn, -1, true);
				Shape("Tip", 16 * s, 92 * s, 12 * s, 12 * s, Palette.Warn, -1, true);
				break;
			case "horn":
				Shape("Horn", -24 * s, 56 * s, 16 * s, 16 * s, light, -1, rotation: 45);
				Shape("Horn", 24 * s, 56 * s, 16 * s, 16 * s, light, -1, rotation: 45);
				break;
			default:
				Shape("Ear", -36 * s, 48 * s, 32 * s, 32 * s, coat, -1, true);
				Shape("Ear", 36 * s, 48 * s, 32 * s, 32 * s, coat, -1, true);
				break;
		}
		Shape("Body", 0, 0, 120 * s, 112 * s, coat, 0, true);
		Shape("Belly", 0, -18 * s, 70 * s, 56 * s, light, 1, true);
		switch (pet.Look.Pattern)
		{
			case 1:
				Shape("Spot", -34 * s, 18 * s, 18 * s, 18 * s, dark, 1, true);
				Shape("Spot", 38 * s, 8 * s, 14 * s, 14 * s, dark, 1, true);
				Shape("Spot", 26 * s, -30 * s, 12 * s, 12 * s, dark, 2, true);
				break;
			case 2:
				for (int i = -1; i <= 1; i++) Shape("Stripe", i * 28 * s, 40 * s, 8 * s, 22 * s, dark, 1);
				break;
			case 3:
				Shape("Patch", -30 * s, 22 * s, 40 * s, 34 * s, light, 1, true);
				break;
		}

		var eye = EyeColors[pet.Look.Eyes % EyeColors.Length];
		foreach (float side in new[] { -1f, 1f })
		{
			_openEyes.Add(Shape("Eye", side * 22 * s, 14 * s, 22 * s, 24 * s, Vector3.One, 3, true, tinted: false).Entity);
			_openEyes.Add(Shape("Pupil", side * 22 * s, 12 * s, 11 * s, 13 * s, eye, 4, true, tinted: false).Entity);
			_closedEyes.Add(Shape("Lid", side * 22 * s, 12 * s, 20 * s, 3 * s, new Vector3(0.1f), 4, tinted: false).Entity);
		}
		Shape("Mouth", 0, -6 * s, 14 * s, 3 * s, new Vector3(0.25f, 0.1f, 0.1f), 4, tinted: false);

		foreach (var (slot, id) in pet.Equipped)
		{
			var color = ItemColor(id);
			switch (slot)
			{
				case "Head":
					Shape("Hat", 0, 60 * s, 70 * s, 18 * s, color, 6, tinted: false);
					Shape("HatTop", 0, 76 * s, 40 * s, 26 * s, color, 6, tinted: false);
					break;
				case "Face":
					Shape("Glasses", 0, 13 * s, 70 * s, 8 * s, color, 6, tinted: false);
					break;
				case "Neck":
					Shape("Collar", 0, -20 * s, 76 * s, 10 * s, color, 6, tinted: false);
					break;
				case "Body":
					Shape("Garment", 0, -36 * s, 104 * s, 34 * s, color, 5, tinted: false);
					break;
			}
		}
	}

	public static Vector3 ItemColor(string id)
	{
		uint hash = 2166136261;
		foreach (char c in id) hash = (hash ^ c) * 16777619;
		return new Vector3(0.35f + (hash & 0xFF) / 400f, 0.35f + ((hash >> 8) & 0xFF) / 400f, 0.35f + ((hash >> 16) & 0xFF) / 400f);
	}

	(SpriteRenderer Sprite, Entity Entity) Shape(string name, float x, float y, float w, float h, Vector3 color, int order, bool circle = false, bool tinted = true, float rotation = 0)
	{
		var entity = _scene.CreateEntity(name);
		entity.SetParent(_root, keepWorldTransform: false);
		entity.Transform.Position = new Vector2(x, y);
		if (rotation != 0) entity.Transform.Rotation = rotation;
		var sprite = entity.AddComponent<SpriteRenderer>(r =>
		{
			r.Texture = TextureAsset.FromPath(circle ? "Art/Circle.png" : "Art/Pixel.png");
			r.SetRegion(Vector2.Zero, Vector2.One, new Vector2(w, h));
			r.Order = _order + order;
			r.SetColor(color);
		});
		if (tinted) _body.Add((sprite, color));
		return (sprite, entity);
	}
}
