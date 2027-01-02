using System.Numerics;
using System.Text;
using Lion.Engine;

namespace Hearthling;

/// <summary>Shared colours and supported typography for the game interface.</summary>
public static class Palette
{
	public static readonly Vector3 Ink = new(1f, 0.94f, 0.85f);
	public static readonly Vector3 Dim = new(0.85f, 0.75f, 0.80f);
	public static readonly Vector3 Panel = new(0.23f, 0.15f, 0.26f);
	public static readonly Vector3 PanelDark = new(0.12f, 0.08f, 0.16f);
	public static readonly Vector3 Good = new(0.65f, 0.90f, 0.72f);
	public static readonly Vector3 Warn = new(0.98f, 0.78f, 0.30f);
	public static readonly Vector3 Bad = new(0.96f, 0.36f, 0.36f);
	public static readonly Vector3 Accent = new(1f, 0.78f, 0.55f);

	/// <summary>Preserves sentence case and normalizes punctuation outside the atlas.</summary>
	public static string Clean(string text)
	{
		var builder = new StringBuilder(text.Length);
		foreach (char raw in text)
		{
			char c = raw switch { '–' or '—' => '-', '’' => '\'', '…' => '.', _ => raw };
			builder.Append(c is >= ' ' and <= '~' or >= '¡' and <= 'ÿ' or '\n' ? c : ' ');
		}
		return builder.ToString();
	}
}

public sealed class Label
{
	readonly TextRenderer _text;
	string _value = "";
	public Entity Entity { get; }

	internal Label(Entity entity, TextRenderer text, string value)
	{
		Entity = entity;
		_text = text;
		Set(value);
	}

	/// <summary>Changing text rebuilds glyphs, so unchanged text is never re-sent.</summary>
	public void Set(string value)
	{
		string clean = Palette.Clean(value);
		if (clean == _value) return;
		_value = clean;
		_text.Text = clean;
	}

	public void Color(Vector3 color) => _text.SetField("Color", color);
}

public sealed class UiButton
{
	public Vector2 Center;
	public Vector2 Size;
	public Action OnClick = () => { };
	public int Key;
	public bool Enabled = true;
	public bool Toggled;
	internal UiSurface Back = null!;
	public Label Text = null!;
	internal bool Primary;
	float _light = 1;
	bool _highlighted;

	public bool Contains(Vector2 point) => Math.Abs(point.X - Center.X) <= Size.X / 2 && Math.Abs(point.Y - Center.Y) <= Size.Y / 2;

	internal void Paint(bool hovered, float dt)
	{
		bool highlighted = Primary || Toggled;
		if (highlighted != _highlighted)
		{
			_highlighted = highlighted;
			Back.SetStyle(highlighted ? Skin.Accent : Skin.Button);
		}
		float target = !Enabled ? 0.59f : hovered ? 1.15f : 1;
		if (target == _light) return;
		_light = Math.Abs(target - _light) < 0.005f ? target : float.Lerp(_light, target, Art.Blend(24, dt));
		Back.Color(new Vector3(_light));
	}
}

public sealed class Bar
{
	readonly SpriteRenderer _fill;
	readonly Entity _fillEntity;
	readonly float _left, _width, _height;
	float _value = -1;
	Vector3 _color = Palette.Good;
	public Label Caption { get; }
	readonly Label? _number;
	int _percent = -1;

	internal Bar(SpriteRenderer fill, float left, float width, float height, Label caption, Label? number)
	{
		_fill = fill; _fillEntity = fill.Entity; _left = left; _width = width; _height = height; Caption = caption; _number = number;
	}

	public void Set(float value01, float dt, Vector3? color = null)
	{
		value01 = Math.Clamp(value01, 0, 1);
		int percent = (int)MathF.Round(value01 * 100);
		if (_number is not null && percent != _percent)
		{
			_percent = percent;
			_number.Set($"{percent}%");
		}
		var tint = color ?? (value01 < 0.25f ? Palette.Bad : value01 < 0.5f ? Palette.Warn : Palette.Good);
		float blend = Art.Blend(16, dt);
		if (_color != tint)
		{
			_color = Vector3.DistanceSquared(_color, tint) < 0.00001f ? tint : Vector3.Lerp(_color, tint, blend);
			_fill.SetColor(_color);
		}
		if (value01 == _value) return;
		_value = _value < 0 || Math.Abs(value01 - _value) < 0.002f ? value01 : float.Lerp(_value, value01, blend);
		_fillEntity.SetVisible(_value > 0);
		float width = Math.Max(1, _width * _value);
		_fill.SetRegion(Vector2.Zero, Vector2.One, new Vector2(width, _height));
		var y = _fillEntity.Transform.Position.Y;
		_fillEntity.Transform.Position = new Vector2(_left + width / 2, y);
	}
}

/// <summary>Creates and owns one screen's entities, and reads the pointer and keys for its buttons.</summary>
public sealed class Ui
{
	public const string Font = "Fonts/CozyBody.lnfont";
	public const string Bold = "Fonts/CozyBold.lnfont";
	public const string Display = "Fonts/CozyDisplay.lnfont";
	readonly Scene _scene;
	readonly List<Entity> _owned = [];
	readonly List<UiButton> _buttons = [];
	static readonly Dictionary<int, bool> KeyWasDown = [];
	static bool _mouseWasDown;
	static bool _clickThisFrame;
	public int BaseOrder { get; set; }
	/// <summary>Whether this Ui has buttons, so an open overlay can take input from the screen below.</summary>
	public bool Active => _buttons.Count > 0;

	public Ui(Scene scene, int baseOrder = 0)
	{
		_scene = scene;
		BaseOrder = baseOrder;
	}

	public void Clear()
	{
		foreach (var entity in _owned)
			if (entity.IsValid) entity.Destroy();
		_owned.Clear();
		_buttons.Clear();
	}

	Entity Make(string name, float x, float y, Entity parent = default)
	{
		var entity = _scene.CreateEntity(name);
		if (parent.IsValid) entity.SetParent(parent, keepWorldTransform: false);
		entity.Transform.Position = new Vector2(x, y);
		if (!parent.IsValid) _owned.Add(entity);
		return entity;
	}

	public SpriteRenderer Box(float x, float y, float width, float height, Vector3 color, int order = 0, string texture = "Art/Pixel.png")
		=> Sprite(Make("Box", x, y), width, height, color, order, texture);

	SpriteRenderer Sprite(Entity entity, float width, float height, Vector3 color, int order, string texture)
	{
		return entity.AddComponent<SpriteRenderer>(sprite =>
		{
			sprite.Texture = TextureAsset.FromPath(texture);
			sprite.SetRegion(Vector2.Zero, Vector2.One, new Vector2(width, height));
			sprite.Order = BaseOrder + order;
			sprite.SetColor(color);
		});
	}

	internal SpriteRenderer Image(AtlasCell cell, float x, float y, float width, float height, int order, Vector3? tint = null)
	{
		var sprite = Box(x, y, width, height, tint ?? Vector3.One, order, cell.Path);
		cell.Apply(sprite, new(width, height));
		return sprite;
	}

	internal UiSurface Surface(float x, float y, float width, float height, Skin style, int order)
	{
		var root = Make("Panel", x, y);
		var parts = new SpriteRenderer[9];
		var sizes = new Vector2[parts.Length];
		float edge = MathF.Min(14, MathF.Min(width, height) / 3);
		float[] xs = [-width / 2, -width / 2 + edge, width / 2 - edge, width / 2];
		float[] ys = [-height / 2, -height / 2 + edge, height / 2 - edge, height / 2];
		for (int row = 0; row < 3; row++)
		for (int col = 0; col < 3; col++)
		{
			int index = row * 3 + col;
			sizes[index] = new Vector2(xs[col + 1] - xs[col], ys[row + 1] - ys[row]);
			var part = Make("Panel slice", (xs[col + 1] + xs[col]) / 2, (ys[row + 1] + ys[row]) / 2, root);
			parts[index] = Sprite(part, sizes[index].X, sizes[index].Y, Vector3.One, order, UiSurface.Texture);
		}
		var surface = new UiSurface(root, parts, sizes);
		surface.SetStyle(style);
		return surface;
	}

	internal void Panel(float x, float y, float width, float height, int order = -5, bool inset = false)
		=> Surface(x, y, width, height, inset ? Skin.Inset : Skin.Panel, order);

	public Label Text(string text, float x, float y, float size = 20, Vector3? color = null, bool centered = true, int order = 20, string font = Font)
	{
		var entity = Make("Text", x, y);
		var renderer = entity.AddComponent<TextRenderer>(label =>
		{
			label.SetAssetField("Font", font);
			label.SetField("Size", size);
			label.SetField("Color", color ?? Palette.Ink);
			label.SetField("Centered", centered);
			label.SetField("Order", BaseOrder + order);
			label.Text = "";
		});
		return new Label(entity, renderer, text);
	}

	public UiButton Button(string label, float x, float y, float width, float height, Action onClick, int key = 0, float textSize = 18)
	{
		var button = new UiButton { Center = new(x, y), Size = new(width, height), OnClick = onClick, Key = key };
		button.Back = Surface(x, y, width, height, Skin.Button, 10);
		button.Text = Text(label, x, y, textSize, Palette.Ink, true, 12, Bold);
		_buttons.Add(button);
		return button;
	}

	internal UiButton IconButton(string label, AtlasCell icon, float x, float y, float width, float height, Action click,
		int key = 0, string? hint = null, bool stacked = false, bool primary = false, Vector3? tint = null)
	{
		var button = Button(label, x, y, width, height, click, key, primary ? 29 : stacked ? 19 : 18);
		button.Primary = primary;
		float iconSize = stacked ? 28 : primary ? 30 : 20;
		float iconX = stacked ? x : x - width / 2 + (primary ? 40 : 19);
		Image(icon, iconX, y + (stacked ? 17 : 0), iconSize, iconSize, 13, tint);
		button.Text.Entity.Transform.Position = new(x + (stacked ? 0 : 5), y - (stacked ? 7 : 0));
		if (hint is not null)
		{
			float hintX = stacked ? x : x + width / 2 - (primary ? 32 : 16);
			float hintY = stacked ? y - 24 : y;
			Shortcut(hint, hintX, hintY);
		}
		return button;
	}

	internal void Shortcut(string hint, float x, float y)
	{
		if (Art.KeyPrompt(hint) is { } prompt)
		{
			float size = hint.Length > 1 ? 32 : 21;
			Image(prompt, x, y, size, size, 14, Palette.Dim);
			return;
		}
		float width = hint.Length == 1 ? 18 : 40;
		Panel(x, y, width, 16, 12, inset: true);
		Text(hint, x, y, 12, Palette.Dim, order: 14, font: Bold);
	}

	internal Bar Bar(string caption, float x, float y, float width, float height = 14, float captionWidth = 110, Icon? icon = null, bool showValue = false)
	{
		if (icon is { } glyph) Image(Art.Hud(glyph), x + 10, y, 20, 20, 20);
		var label = Text(caption, x + (icon is null ? 0 : 25), y, 17, Palette.Ink, false);
		float left = x + captionWidth;
		float barWidth = width - captionWidth - (showValue ? 46 : 0);
		const string barTexture = "Art/UiBar.png";
		Box(left + barWidth / 2, y, barWidth, height, new Vector3(0.38f, 0.26f, 0.40f), 4, barTexture);
		var fill = Box(left + barWidth / 2, y, barWidth, height, Palette.Good, 5, barTexture);
		var number = showValue ? Text("", x + width - 19, y, 15, Palette.Dim, font: Bold) : null;
		return new Bar(fill, left, barWidth, height, label, number);
	}

	/// <summary>Logical pointer position and a press edge shared by every Ui in the frame.</summary>
	public static Vector2 Pointer => Input.PointerPosition;

	public static void BeginFrame()
	{
		bool down = Input.GetMouseButton(0);
		_clickThisFrame = down && !_mouseWasDown;
		_mouseWasDown = down;
	}

	public static bool Clicked => _clickThisFrame;

	/// <summary>A key press edge, tracked once per key per frame.</summary>
	public static bool Pressed(int key)
	{
		bool down = Input.GetKey(key);
		bool was = KeyWasDown.GetValueOrDefault(key);
		KeyWasDown[key] = down;
		return down && !was;
	}

	/// <summary>Paints hover states and runs at most one button: a click under the pointer or its key.</summary>
	public bool Update(float dt, bool acceptInput = true)
	{
		var pointer = Pointer;
		UiButton? chosen = null;
		foreach (var button in _buttons)
		{
			bool hovered = acceptInput && button.Enabled && button.Contains(pointer);
			button.Paint(hovered, dt);
			if (acceptInput && chosen is null && button.Enabled && ((hovered && _clickThisFrame) || (button.Key != 0 && Pressed(button.Key))))
				chosen = button;
		}
		if (chosen is null) return false;
		_clickThisFrame = false;
		chosen.OnClick();
		return true;
	}
}

/// <summary>GLFW key codes used by the game.</summary>
public static class Keys
{
	public const int F9 = 298, F10 = 299, Space = 32, Escape = 256, Enter = 257, Backspace = 259, Right = 262, Left = 263, Down = 264, Up = 265;
	public static int Letter(char c) => char.ToUpperInvariant(c);
	public static int Digit(int d) => '0' + d;
}
