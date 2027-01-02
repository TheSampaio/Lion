using System.Numerics;
using Lion.Engine;

namespace Hearthling;

internal enum Icon
{
	Hunger, Thirst, Energy, Hygiene, Bladder, Fun, Social, Comfort,
	Mood, Health, Coin, Treat, Pebble, Basket, Card, Egg
}

internal enum Backdrop { CardboardBox, WoodenHut, Cottage, Manor, Orchard, CraftRoom }

internal enum Glyph
{
	Fire, Home, Shop, Bag, Shirt, Meds, Games, Chart,
	Settings, Paw, Calendar, Clock, Weather, Sprout, Hand, Broom,
	Moon, WateringCan, Dice, Feather, Book, Spark, Heart, Bowl
}

internal readonly record struct PetAnchors(float FaceX, float BrowY, float EyeY, float EyeWidth, float NeckY);

internal readonly record struct AtlasCell(string Path, int Columns, int Rows, int Index)
{
	public void Apply(SpriteRenderer sprite, Vector2 size)
	{
		int column = Index % Columns;
		int row = Rows - 1 - Index / Columns;
		sprite.SetRegion(new Vector2((float)column / Columns, (float)row / Rows),
			new Vector2((float)(column + 1) / Columns, (float)(row + 1) / Rows), size);
	}
}

internal static class Art
{
	static readonly string[] KeyLabels = ["F", "D", "P", "G", "B", "C", "S", "M", "W", "1", "2", "3", "4", "5", "6", "7", "Enter", "Esc"];

	public static AtlasCell Symbol(Glyph glyph) => new("Art/UiIcons.png", 8, 3, (int)glyph);
	public static AtlasCell? KeyPrompt(string label)
	{
		int index = Array.IndexOf(KeyLabels, label);
		return index < 0 ? null : new AtlasCell("Art/UiKeys.png", 8, 3, index);
	}
	public static AtlasCell Hud(Icon icon) => new("Art/Hud.png", 4, 4, (int)icon);
	public static AtlasCell Scene(Backdrop backdrop) => new("Art/Scenes.png", 2, 3, (int)backdrop);
	public static AtlasCell Furniture(int index) => new("Art/Furniture.png", 2, 2, index);
	public static AtlasCell Pet(string species, int frame)
	{
		string name = species switch
		{
			"snoutling" or "glimmoth" or "burrowbun" or "emberkit" => species,
			_ => "puffkin"
		};
		return new($"Art/Pets/{name}.png", 2, 4, frame);
	}

	// Face landmarks are measured in the same world pixels as the 190 px pet canvas.
	public static PetAnchors Anchors(string species) => species switch
	{
		"snoutling" => new(3, 121, 101, 67, 58),
		"glimmoth" => new(2, 91, 73, 48, 51),
		"burrowbun" => new(-1, 81, 66, 43, 37),
		"emberkit" => new(-11, 106, 86, 61, 52),
		_ => new(2, 92, 73, 64, 52)
	};

	public static Backdrop House(string id) => id switch
	{
		"wooden_hut" => Backdrop.WoodenHut,
		"cottage" => Backdrop.Cottage,
		"manor" => Backdrop.Manor,
		_ => Backdrop.CardboardBox
	};

	public static float Blend(float speed, float dt) => 1 - MathF.Exp(-speed * dt);
}
