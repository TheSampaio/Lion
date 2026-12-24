using System.Numerics;
using System.Text;
using Lion.Engine;

namespace Hearthling;

/// <summary>Shared colours and the font's character set.</summary>
public static class Palette
{
	public static readonly Vector3 Ink = new(0.95f, 0.96f, 1f);
	public static readonly Vector3 Dim = new(0.62f, 0.68f, 0.78f);
	public static readonly Vector3 Panel = new(0.13f, 0.15f, 0.22f);
	public static readonly Vector3 PanelDark = new(0.08f, 0.09f, 0.14f);
	public static readonly Vector3 Button = new(0.24f, 0.30f, 0.46f);
	public static readonly Vector3 ButtonHover = new(0.34f, 0.43f, 0.64f);
	public static readonly Vector3 ButtonOn = new(0.92f, 0.58f, 0.22f);
	public static readonly Vector3 ButtonOff = new(0.17f, 0.19f, 0.25f);
	public static readonly Vector3 Good = new(0.40f, 0.85f, 0.48f);
	public static readonly Vector3 Warn = new(0.98f, 0.78f, 0.30f);
	public static readonly Vector3 Bad = new(0.96f, 0.36f, 0.36f);
	public static readonly Vector3 Accent = new(0.92f, 0.58f, 0.22f);

	const string FontCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789:!?-+.</>'* ";

	/// <summary>Upper-cases text and replaces what the bitmap font cannot draw (UI-05).</summary>
	public static string Clean(string text)
	{
		var builder = new StringBuilder(text.Length);
		foreach (char raw in text.ToUpperInvariant())
		{
			char c = raw switch { ',' or ';' => '.', '(' or '[' => '<', ')' or ']' => '>', '%' => ' ', '_' => ' ', '…' => '.', _ => raw };
			builder.Append(FontCharacters.Contains(c) || c is >= 'À' and <= 'Ü' ? c : ' ');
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
	public SpriteRenderer Back = null!;
	public Label Text = null!;
	bool _hovered;
	Vector3 _color;

	public bool Contains(Vector2 point) => Math.Abs(point.X - Center.X) <= Size.X / 2 && Math.Abs(point.Y - Center.Y) <= Size.Y / 2;

	internal void Paint(bool hovered)
	{
		_hovered = hovered;
		var color = !Enabled ? Palette.ButtonOff : Toggled ? Palette.ButtonOn : _hovered ? Palette.ButtonHover : Palette.Button;
		if (color == _color) return;
		_color = color;
		Back.SetColor(color);
	}
}

public sealed class Bar
{
	readonly SpriteRenderer _fill;
	readonly Entity _fillEntity;
	readonly float _left, _width, _height;
	float _value = -1;
	public Label Caption { get; }

	internal Bar(SpriteRenderer fill, Entity fillEntity, float left, float width, float height, Label caption)
	{
		_fill = fill; _fillEntity = fillEntity; _left = left; _width = width; _height = height; Caption = caption;
	}

	public void Set(float value01, Vector3? color = null)
	{
		value01 = Math.Clamp(value01, 0, 1);
		var tint = color ?? (value01 < 0.25f ? Palette.Bad : value01 < 0.5f ? Palette.Warn : Palette.Good);
		_fill.SetColor(tint);
		if (Math.Abs(value01 - _value) < 0.002f) return;
		_value = value01;
		float width = Math.Max(1, _width * value01);
		_fill.SetRegion(Vector2.Zero, Vector2.One, new Vector2(width, _height));
		var y = _fillEntity.Transform.Position.Y;
		_fillEntity.Transform.Position = new Vector2(_left + width / 2, y);
	}
}

/// <summary>Creates and owns one screen's entities, and reads the pointer and keys for its buttons.</summary>
public sealed class Ui
{
	public const string Font = "Fonts/Arcade.lnfont";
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

	Entity Make(string name, float x, float y)
	{
		var entity = _scene.CreateEntity(name);
		entity.Transform.Position = new Vector2(x, y);
		_owned.Add(entity);
		return entity;
	}

	public SpriteRenderer Box(float x, float y, float width, float height, Vector3 color, int order = 0, string texture = "Art/Pixel.png")
	{
		var entity = Make("Box", x, y);
		return entity.AddComponent<SpriteRenderer>(sprite =>
		{
			sprite.Texture = TextureAsset.FromPath(texture);
			sprite.SetRegion(Vector2.Zero, Vector2.One, new Vector2(width, height));
			sprite.Order = BaseOrder + order;
			sprite.SetColor(color);
		});
	}

	public Label Text(string text, float x, float y, float size = 20, Vector3? color = null, bool centered = true, int order = 20)
	{
		var entity = Make("Text", x, y);
		var renderer = entity.AddComponent<TextRenderer>(label =>
		{
			label.SetAssetField("Font", Font);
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
		button.Back = Box(x, y, width, height, Palette.Button, 10);
		button.Text = Text(label, x, y - textSize * 0.35f, textSize, Palette.Ink, true, 12);
		_buttons.Add(button);
		return button;
	}

	public Bar Bar(string caption, float x, float y, float width, float height = 14, float captionWidth = 110)
	{
		var label = Text(caption, x, y - 6, 15, Palette.Dim, false, 20);
		float left = x + captionWidth;
		float barWidth = width - captionWidth;
		Box(left + barWidth / 2, y, barWidth, height, Palette.PanelDark, 4);
		var fill = Box(left + barWidth / 2, y, barWidth, height, Palette.Good, 5);
		return new Bar(fill, _owned[^1], left, barWidth, height, label);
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
	public bool Update()
	{
		var pointer = Pointer;
		UiButton? chosen = null;
		foreach (var button in _buttons)
		{
			bool hovered = button.Enabled && button.Contains(pointer);
			button.Paint(hovered);
			if (chosen is null && button.Enabled && ((hovered && _clickThisFrame) || (button.Key != 0 && Pressed(button.Key))))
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
