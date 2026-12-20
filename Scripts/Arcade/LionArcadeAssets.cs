using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class LionArcadeAssets
{
	private static readonly string[] Ground = { "#111318", "#19120F", "#0B1720", "#191D13", "#0F1329" };
	private static readonly string[] Bright = { "#FFBA59", "#F6976C", "#A3F464", "#E1D674", "#6FF8EE" };
	private static readonly string[] Cool = { "#71D9FF", "#FFD997", "#51CDBB", "#F89468", "#B48BFF" };

	public static void Generate(string assets, int game)
	{
		Color ground = ColorTranslator.FromHtml(Ground[game - 1]);
		Color accent = ColorTranslator.FromHtml(Bright[game - 1]);
		Color secondary = ColorTranslator.FromHtml(Cool[game - 1]);
		string art = Path.Combine(assets, "Art");
		using (var pixel = new Bitmap(1, 1))
		{
			pixel.SetPixel(0, 0, Color.White);
			Save(pixel, art, "Pixel");
		}
		using (var backdrop = new Bitmap(1280, 720))
		using (var g = Graphics.FromImage(backdrop))
		{
			g.Clear(ground);
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using (var wash = new LinearGradientBrush(new Rectangle(0, 0, 1280, 720), Color.FromArgb(38, accent), Color.FromArgb(4, secondary), 65))
				g.FillRectangle(wash, 0, 0, 1280, 720);
			using (var field = new SolidBrush(Color.FromArgb(175, ground))) g.FillRectangle(field, 46, 87, 1188, 546);
			using (var hairline = new Pen(Color.FromArgb(58, accent), 1))
			using (var mark = new Pen(Color.FromArgb(145, accent), 2))
			{
				g.DrawRectangle(hairline, 46, 87, 1188, 546);
				g.DrawLine(hairline, 46, 25, 1234, 25);
				g.DrawLine(hairline, 46, 695, 1234, 695);
				var random = new Random(179 * game);
				for (int i = 0; i < 160; ++i)
				{
					int x = random.Next(50, 1230), y = random.Next(90, 632);
					switch (game)
					{
						case 1: g.DrawLine(hairline, x, y, x + 8, y); break;
						case 2: g.DrawLines(hairline, Points(x, y, x + 6, y - 4, x + 12, y)); break;
						case 3: g.DrawEllipse(hairline, x, y, 2, 2); break;
						case 4: g.DrawLine(hairline, x, y, x + 13, y - 3); break;
						case 5: g.DrawRectangle(hairline, x, y, i % 7 == 0 ? 3 : 1, i % 7 == 0 ? 3 : 1); break;
					}
				}
				foreach (int x in new[] {46, 1234})
					foreach (int y in new[] {87, 633})
					{
						g.DrawLine(mark, x, y, x + (x == 46 ? 22 : -22), y);
						g.DrawLine(mark, x, y, x, y + (y == 87 ? 22 : -22));
					}
			}
			Save(backdrop, art, "Backdrop");
		}

		using (var badge = Tile())
		using (var g = Canvas(badge))
		using (var rim = new Pen(accent, 3))
		using (var fill = new SolidBrush(ground))
		{
			Point[] hex = Points(64, 6, 114, 34, 114, 94, 64, 122, 14, 94, 14, 34);
			g.FillPolygon(fill, hex);
			g.DrawPolygon(rim, hex);
			using (var inner = new Pen(Color.FromArgb(90, secondary), 1)) g.DrawPolygon(inner, Points(64, 14, 106, 39, 106, 89, 64, 114, 22, 89, 22, 39));
			DrawGlyph(g, game, accent, secondary);
			Save(badge, art, "Badge");
		}

		int[][] pieces = { new[] {0, 1}, new[] {0, 1, 2}, new[] {0, 1, 2, 3}, new[] {0, 1, 3}, new[] {1, 2, 3} };
		foreach (int shape in pieces[game - 1])
			using (var image = Tile())
			using (var g = Canvas(image))
			{
				DrawPiece(g, game, shape);
				Save(image, art, "Piece" + shape);
			}
		string audio = Path.Combine(assets, "Audio");
		WriteCue(audio, "Tap", game, 0.11, 0.24, 392, 554);
		WriteCue(audio, "Hit", game, 0.16, 0.39, 302, 660);
		WriteCue(audio, "Break", game, 0.22, 0.42, 164, 415);
		WriteCue(audio, "Miss", game, 0.35, 0.34, 293, 146);
		WriteCue(audio, "Start", game, 0.42, 0.34, 440, 660, 880);
		WriteCue(audio, "Clear", game, 0.85, 0.36, 392, 523, 659, 784);
		WriteScore(audio, game);
	}

	private static Bitmap Tile() { return new Bitmap(128, 128, PixelFormat.Format32bppArgb); }
	private static Graphics Canvas(Bitmap tile)
	{
		var graphics = Graphics.FromImage(tile);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		return graphics;
	}
	private static Point[] Points(params int[] xy)
	{
		var points = new Point[xy.Length / 2];
		for (int i = 0; i < points.Length; i++) points[i] = new Point(xy[2 * i], xy[2 * i + 1]);
		return points;
	}
	private static void Save(Bitmap image, string folder, string name) => image.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
	private static void DrawGlyph(Graphics g, int game, Color accent, Color secondary)
	{
		using (var a = new SolidBrush(accent))
		using (var b = new SolidBrush(secondary))
		using (var p = new Pen(accent, 7) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
		{
			switch (game)
			{
				case 1:
					g.FillRectangle(a, 34, 42, 8, 45); g.FillRectangle(b, 86, 42, 8, 45);
					g.DrawLines(p, Points(46, 75, 62, 59, 79, 59)); g.FillEllipse(b, 64, 51, 16, 16); break;
				case 2:
					g.FillPolygon(a, Points(62, 31, 91, 58, 68, 83, 48, 62));
					g.FillPolygon(b, Points(58, 65, 77, 86, 55, 94, 35, 77)); break;
				case 3:
					g.DrawLines(p, Points(84, 48, 50, 48, 50, 64, 78, 64, 78, 82, 47, 82));
					g.FillEllipse(b, 81, 43, 11, 11); break;
				case 4:
					g.FillPolygon(a, Points(43, 45, 77, 45, 87, 59, 87, 86, 40, 86, 40, 54));
					g.DrawLine(p, 61, 63, 89, 35); g.FillEllipse(b, 53, 55, 19, 19); break;
				default:
					g.FillPolygon(a, Points(64, 34, 94, 82, 64, 73, 34, 82));
					g.FillEllipse(b, 59, 53, 10, 14); break;
			}
		}
	}
	private static void DrawPiece(Graphics g, int game, int shape)
	{
		using (var light = new SolidBrush(Color.White))
		using (var shade = new SolidBrush(Color.FromArgb(175, 198, 216)))
		using (var dark = new SolidBrush(Color.FromArgb(73, 93, 110)))
		{
			if (shape == 0)
			{
				g.FillPolygon(shade, Points(64, 2, 109, 21, 126, 64, 109, 106, 64, 126, 20, 108, 2, 64, 20, 20));
				g.FillPolygon(light, Points(64, 9, 108, 44, 104, 77, 69, 110, 33, 79, 27, 45));
				return;
			}
			if (game == 5 && shape <= 3)
			{
				int inset = shape * 6;
				g.FillPolygon(shade, Points(3, 82, 22, 37 + inset, 49, 50, 64, 12, 79, 50, 106, 37 + inset, 125, 82, 102, 112, 80, 94, 48, 94, 26, 112));
				g.FillPolygon(light, Points(14, 79, 42, 63, 64, 33, 86, 63, 114, 79, 84, 88, 44, 88));
				g.FillRectangle(dark, 55, 68, 18, 12);
				return;
			}
			if (game == 4 && shape <= 2)
			{
				g.FillRectangle(dark, 6, 23, 115, 82);
				for (int x = 11; x < 120; x += 16) { g.FillRectangle(shade, x, 24, 5, 17); g.FillRectangle(shade, x, 88, 5, 17); }
				g.FillPolygon(light, Points(12, 48, 42, 32, 107, 40, 123, 64, 107, 89, 42, 97, 12, 80));
				g.FillEllipse(shade, 41, 41, 48, 48);
				return;
			}
			g.FillPolygon(shade, Points(6, 24, 24, 5, 109, 5, 122, 24, 122, 104, 106, 123, 20, 123, 6, 104));
			g.FillPolygon(light, Points(12, 26, 26, 11, 102, 11, 114, 26, 114, 79, 96, 99, 28, 99, 12, 82));
			g.FillRectangle(dark, shape * 7 + 15, 103, 61, 8);
			if (game == 3 && shape == 1)
			{
				g.FillRectangle(dark, 29, 29, 16, 21); g.FillRectangle(dark, 83, 29, 16, 21);
			}
		}
	}

	private static void WriteWave(string path, double length, Func<double,double> sample)
	{
		const int rate = 22050;
		int count = (int)(rate * length);
		using (var writer = new BinaryWriter(File.Create(path)))
		{
			writer.Write(0x46464952); writer.Write(36 + count * 2); writer.Write(0x45564157);
			writer.Write(0x20746d66); writer.Write(16); writer.Write((ushort)1); writer.Write((ushort)1);
			writer.Write(rate); writer.Write(rate * 2); writer.Write((ushort)2); writer.Write((ushort)16);
			writer.Write(0x61746164); writer.Write(count * 2);
			for (int i = 0; i < count; i++) writer.Write((short)(32767 * Math.Max(-1, Math.Min(1, sample(i / (double)rate)))));
		}
	}
	private static double Osc(double t, double hz) { return Math.Sin(2 * Math.PI * t * hz); }
	private static double Envelope(double t, double width)
	{
		return Math.Max(0, Math.Min(1, t / 0.014) * Math.Min(1, (width - t) / 0.046) * Math.Exp(-2 * t / width));
	}
	private static void WriteCue(string folder, string name, int game, double length, double gain, params double[] notes)
	{
		WriteWave(Path.Combine(folder, name + ".wav"), length, t =>
		{
			double step = length / notes.Length;
			double u = t % step;
			double hz = notes[(int)(t / step)] * (1 + (game - 3) * 0.045);
			return gain * Envelope(u, step) * (Osc(u, hz) + 0.20 * Osc(u, hz * (game % 2 + 2)));
		});
	}
	private static void WriteScore(string folder, int game)
	{
		int[][] tracks =
		{
			new[] {0,7,12,3, 0,10,7,15, 2,5,12,7, 2,10,14,5},
			new[] {0,3,7,12, 3,10,15,10, 5,12,17,8, 2,5,14,7},
			new[] {0,12,5,7, 0,15,7,5, 3,15,10,8, 5,17,8,12},
			new[] {0,7,0,10, 3,7,3,14, 5,12,5,15, 2,9,2,14},
			new[] {0,12,10,7, 2,14,12,9, 5,17,15,12, 3,15,14,10}
		};
		double step = new[] {0.44, 0.37, 0.49, 0.31, 0.34}[game - 1];
		double root = new[] {98.0, 110.0, 87.31, 73.42, 82.41}[game - 1];
		int[] notes = tracks[game - 1];
		WriteWave(Path.Combine(folder, "Score.wav"), step * notes.Length, t =>
		{
			int index = (int)(t / step);
			double u = t % step;
			double hz = root * Math.Pow(2, notes[index] / 12.0);
			double bass = root * Math.Pow(2, notes[index / 4 * 4] / 12.0);
			return Envelope(u, step) * (0.22 * Osc(u, hz * 2) + 0.06 * Osc(u, hz * 4))
				+ Envelope(t % (step * 2), step * 2) * 0.19 * Osc(t % (step * 2), bass)
				+ (index % 2 == 0 ? 0.08 * Envelope(u, 0.09) * Osc(u, 67) : 0);
		});
	}
}
