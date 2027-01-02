using System.Numerics;
using Hearthling.Sim;
using Lion.Engine;

namespace Hearthling;

/// <summary>Renders the current pose and blends motion between simulation activities.</summary>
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
	readonly (string Slot, string Id)[] _worn = new (string, string)[4];
	Entity _root, _motion;
	SpriteRenderer _pet = null!, _eyes = null!;
	string _species = "";
	int _frame = -1, _pattern = -1;
	bool _egg;
	float _time, _x, _scale, _energy, _blink = 3;
	Vector3 _coat;
	public float TargetX;
	public float BaseY = -150;
	public float PresentationScale = 1;

	public PetView(Scene scene, int order = 30)
	{
		_scene = scene;
		_order = order;
	}

	public void Destroy()
	{
		if (_root.IsValid) _root.Destroy();
		_root = default;
	}

	public void Update(float dt, Catalog catalog, Pet pet, float scaleOverride = 0)
	{
		bool egg = pet.Stage == LifeStage.Egg;
		float build = pet.Look.Build switch { 0 => 0.85f, 2 => 1.15f, _ => 1f };
		float size = (scaleOverride > 0 ? scaleOverride : catalog.Stage(pet.Stage).Scale) * build * PresentationScale;
		if (!_root.IsValid)
		{
			_x = TargetX;
			_scale = size;
		}
		var coat = Coats[pet.Look.Coat % Coats.Length];
		if (!_root.IsValid || _species != pet.Species || _egg != egg || _pattern != pet.Look.Pattern ||
			_coat != coat || !Wearing(pet))
		{
			Destroy();
			Build(pet, egg, coat);
		}

		_time += dt;
		float distance = TargetX - _x;
		float travel = Math.Clamp(distance * Art.Blend(5, dt), -170 * dt, 170 * dt);
		_x += travel;
		_root.SetVisible(!pet.Away);
		_root.Transform.Position = new(_x, BaseY);
		_scale = float.Lerp(_scale, size, Art.Blend(9, dt));
		_root.Transform.Scale = new(_scale, _scale);

		string? id = pet.Current?.Id;
		bool resting = pet.Collapsed || (pet.Asleep && MathF.Abs(distance) < 8);
		bool eating = id is "eat" or "feed" or "raid_snacks";
		bool cheerful = id is "pet" or "play_toy" or "play_together" or "bathe";
		float energy = resting ? 0 : cheerful ? 1 : Math.Clamp(MathF.Abs(distance) / 30, 0.12f, 0.72f);
		_energy = float.Lerp(_energy, energy, Art.Blend(8, dt));
		float stride = MathF.Sin(_time * 6);
		float breath = MathF.Sin(_time * (egg ? 2.0f : 2.7f));
		_motion.Transform.Position = new(0, _energy * 13 * stride * stride);
		float stretch = breath * 0.025f + _energy * stride * 0.035f;
		_motion.Transform.Scale = new(1 - stretch, 1 + stretch);

		_blink -= dt;
		if (_blink < 0) _blink = 2.7f + _time * 0.53f % 2;
		int frame = resting || _blink < 0.13f ? 1 : eating ? 3 : cheerful ? 2 : 0;
		if (!egg && frame != _frame)
		{
			Art.Pet(_species, frame).Apply(_pet, new(190));
			Art.Pet(_species, frame + 4).Apply(_eyes, new(190));
			_frame = frame;
		}

		var color = egg ? Vector3.Lerp(Vector3.One, coat, 0.4f) : coat;
		if (pet.Form == Form.Radiant) color = Vector3.Min(Vector3.One, color * 1.15f);
		if (pet.Form == Form.Scruffy) color *= 0.78f;
		if (pet.Illness is not null) color *= new Vector3(0.8f, 0.98f, 0.85f);
		_pet.SetColor(color);
		if (!egg) _eyes.SetColor(EyeColors[pet.Look.Eyes % EyeColors.Length]);
	}

	bool Wearing(Pet pet)
	{
		if (_egg) return true;
		int count = 0;
		foreach (var (slot, id) in _worn)
		{
			if (slot is null) break;
			if (pet.Equipped.GetValueOrDefault(slot) != id) return false;
			count++;
		}
		return count == pet.Equipped.Count;
	}

	void Build(Pet pet, bool egg, Vector3 coat)
	{
		_root = _scene.CreateEntity("Pet");
		_motion = _scene.CreateEntity("Pet motion");
		_motion.SetParent(_root, keepWorldTransform: false);
		_coat = coat;
		_species = pet.Species;
		_pattern = pet.Look.Pattern;
		_egg = egg;
		_frame = -1;
		Array.Clear(_worn);

		Sprite(_root, "Shadow", 0, 0, 130, 18, -2, new(0.26f, 0.20f, 0.24f), "Art/Circle.png");
		if (egg)
		{
			var cell = Art.Hud(Icon.Egg);
			_pet = Sprite(_motion, "Egg", 0, 57, 130, 130, 0, Vector3.One, cell.Path);
			cell.Apply(_pet, new(130));
			return;
		}

		var sheet = Art.Pet(_species, 0);
		_pet = Sprite(_motion, "Coat", 0, 74, 190, 190, 0, coat, sheet.Path);
		_eyes = Sprite(_motion, "Eyes", 0, 74, 190, 190, 2, Vector3.One, sheet.Path);
		var anchors = Art.Anchors(_species);
		DrawMarkings(anchors, coat);

		int index = 0;
		foreach (var (slot, id) in pet.Equipped)
		{
			DrawAccessory(slot, id, anchors);
			if (index < _worn.Length) _worn[index++] = (slot, id);
		}
	}

	void DrawMarkings(PetAnchors anchors, Vector3 coat)
	{
		var dark = coat * 0.69f;
		const string circle = "Art/Circle.png";
		switch (_pattern)
		{
			case 1:
				Sprite(_motion, "Spot", anchors.FaceX - 10, anchors.BrowY, 8, 7, 1, dark, circle);
				Sprite(_motion, "Spot", anchors.FaceX + 2, anchors.BrowY + 5, 5, 5, 1, dark, circle);
				Sprite(_motion, "Spot", anchors.FaceX + 10, anchors.BrowY - 2, 6, 5, 1, dark, circle);
				break;
			case 2:
				for (int i = -1; i <= 1; i++)
					Sprite(_motion, "Stripe", anchors.FaceX + i * 10, anchors.BrowY, 5, 11 - Math.Abs(i) * 3, 1, dark, circle)
						.Entity.Transform.Rotation = -16 * i;
				break;
			case 3:
				Sprite(_motion, "Patch", anchors.FaceX - 11, anchors.BrowY, 23, 13, 1, dark, circle)
					.Entity.Transform.Rotation = 15;
				break;
		}
	}

	void DrawAccessory(string slot, string id, PetAnchors anchors)
	{
		var color = ItemColor(id);
		const string circle = "Art/Circle.png";
		float x = anchors.FaceX;
		switch (slot)
		{
			case "Head":
				Sprite(_motion, "Hat brim", x, anchors.BrowY + 15, 58, 9, 6, color * 0.8f, circle);
				Sprite(_motion, "Hat", x, anchors.BrowY + 22, 42, 23, 6, color, circle);
				break;
			case "Face":
				Sprite(_motion, "Glasses", x, anchors.EyeY, anchors.EyeWidth, 4, 6, color, circle);
				break;
			case "Neck":
				Sprite(_motion, "Collar", x, anchors.NeckY, 57, 10, 6, color, circle);
				Sprite(_motion, "Tag", x, anchors.NeckY - 6, 10, 10, 7, Palette.Warn, circle);
				break;
			case "Body":
				Sprite(_motion, "Garment", x, anchors.NeckY - 15, 68, 25, 5, color, circle);
				break;
		}
	}

	public static Vector3 ItemColor(string id)
	{
		uint hash = 2166136261;
		foreach (char c in id) hash = (hash ^ c) * 16777619;
		return new Vector3(0.35f + (hash & 0xFF) / 400f, 0.35f + ((hash >> 8) & 0xFF) / 400f, 0.35f + ((hash >> 16) & 0xFF) / 400f);
	}

	SpriteRenderer Sprite(Entity parent, string name, float x, float y, float w, float h, int order, Vector3 color, string texture)
	{
		var entity = _scene.CreateEntity(name);
		entity.SetParent(parent, keepWorldTransform: false);
		entity.Transform.Position = new(x, y);
		return entity.AddComponent<SpriteRenderer>(sprite =>
		{
			sprite.Texture = TextureAsset.FromPath(texture);
			sprite.SetRegion(Vector2.Zero, Vector2.One, new(w, h));
			sprite.Order = _order + order;
			sprite.SetColor(color);
		});
	}
}
