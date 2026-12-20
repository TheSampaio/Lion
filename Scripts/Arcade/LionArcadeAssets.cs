using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class LionArcadeAssets
{
	private static readonly string[] Ground = { "#111318", "#19120F", "#0B1720", "#191D13", "#0F1329", "#122333", "#1D1729", "#14242A", "#112B28", "#211630" };
	private static readonly string[] Bright = { "#FFBA59", "#F6976C", "#A3F464", "#E1D674", "#6FF8EE", "#FFC38A", "#F9A6FF", "#8EF0DC", "#DFEF91", "#FFB2DD" };
	private static readonly string[] Cool = { "#71D9FF", "#FFD997", "#51CDBB", "#F89468", "#B48BFF", "#94DFF4", "#FBBE76", "#FFD08B", "#81D4D4", "#92C8FF" };
	private static readonly string[,] TierColors = {
		{"#14291C", "#B4ED67", "#F69383"}, {"#141D34", "#72E4F8", "#FFD486"}, {"#222941", "#FFCB79", "#9BC5F6"},
		{"#261B16", "#FFD293", "#93CEE9"}, {"#192D43", "#FBDD89", "#A4E2FD"}, {"#2D201B", "#FBA576", "#94E6B3"},
		{"#25204A", "#EE8CEB", "#81DDF8"}, {"#142B30", "#B2F786", "#8BB7FC"}, {"#1D1934", "#82F7CA", "#C59EFF"},
		{"#26304A", "#FFD18A", "#83D9FF"}
	};

	public static void Generate(string assets, int game)
	{
		Color ground = ColorTranslator.FromHtml(game <= 10 ? Ground[game - 1] : TierColors[game - 11, 0]);
		Color accent = ColorTranslator.FromHtml(game <= 10 ? Bright[game - 1] : TierColors[game - 11, 1]);
		Color secondary = ColorTranslator.FromHtml(game <= 10 ? Cool[game - 1] : TierColors[game - 11, 2]);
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
						case 6: g.DrawEllipse(hairline, x, y, 2, 2); break;
						case 7: g.DrawLine(hairline, x, y, x + i % 7, y + 2); break;
						case 8: g.DrawLine(hairline, x, y, x + 5, y + 5); break;
						case 9: g.DrawArc(hairline, x, y, 14, 5, 12, 160); break;
						case 10: g.DrawLine(hairline, x, y, x, y + i % 9); break;
						default: g.DrawLine(hairline, x, y, x + 2 + i % (game - 7), y + game % 4); break;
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
		int[] gamePieces = game <= 5 ? pieces[game - 1] : (game == 6 ? new[] {1, 2, 3} : new[] {0, 1, 2, 3});
		foreach (int shape in gamePieces)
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
	private static void Save(Bitmap image, string folder, string name)
	{
		image.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
	}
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
				case 5:
					g.FillPolygon(a, Points(64, 34, 94, 82, 64, 73, 34, 82));
					g.FillEllipse(b, 59, 53, 10, 14); break;
				default:
					var state = g.Save();
					g.TranslateTransform(29, 29); g.ScaleTransform(0.55f, 0.55f);
					using (var dark = new SolidBrush(Color.FromArgb(46, 52, 69))) DrawNewPiece(g, game, 1, a, b, dark);
					g.Restore(state); break;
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
				if (game == 8)
				{
					using (var ring = new Pen(Color.White, 6)) g.DrawEllipse(ring, 4, 4, 120, 120);
					for (int i = 0; i < 4; i++) g.FillEllipse(light, i % 2 == 0 ? 62 : 2 + i / 2 * 119, i % 2 == 0 ? 2 + i / 2 * 119 : 62, 7, 7);
					return;
				}
				g.FillPolygon(shade, Points(64, 2, 109, 21, 126, 64, 109, 106, 64, 126, 20, 108, 2, 64, 20, 20));
				g.FillPolygon(light, Points(64, 9, 108, 44, 104, 77, 69, 110, 33, 79, 27, 45));
				return;
			}
			if (game > 5)
			{
				DrawNewPiece(g, game, shape, light, shade, dark);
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

	private static void DrawNewPiece(Graphics g, int game, int shape, Brush light, Brush shade, Brush dark)
	{
		if (game >= 11)
		{
			DrawTierPiece(g, game, shape, light, shade, dark);
			return;
		}
		if (game == 6)
		{
			if (shape == 1)
			{
				g.FillPolygon(shade, Points(23,114, 31,90, 97,90, 105,114, 92,116, 85,102, 43,102, 36,116));
				g.FillPolygon(light, Points(22,84, 38,49, 48,16, 80,16, 90,49, 106,84, 88,99, 40,99));
				g.FillPolygon(dark, Points(47,28, 81,28, 86,56, 42,56));
			}
			else if (shape == 2) g.FillPolygon(light, Points(64,126, 19,8, 64,24, 109,8));
			else { g.FillRectangle(shade, 3, 40, 122, 68); g.FillRectangle(light, 3, 32, 122, 35); g.FillRectangle(dark, 16, 75, 96, 15); }
			return;
		}
		if (game == 7 && shape == 2)
		{
			g.FillPolygon(shade, Points(5,59, 13,38, 42,14, 88,4, 109,29, 122,69, 107,107, 75,122, 26,103));
			g.FillPolygon(light, Points(13,38, 42,14, 88,4, 79,33, 49,58, 43,86, 5,59));
			g.FillPolygon(dark, Points(79,55, 100,72, 89,92, 62,82)); return;
		}
		if (game == 7 && shape == 3)
		{
			g.FillEllipse(shade, 4, 46, 120, 49); g.FillEllipse(light, 34, 27, 62, 41); g.FillEllipse(dark, 47, 39, 34, 21); return;
		}
		if (game == 8 && shape == 3)
		{
			g.FillPolygon(shade, Points(5,120, 5,76, 19,76, 19,43, 40,43, 40,60, 56,60, 56,17, 79,17, 79,36, 98,36, 98,69, 122,69, 122,120));
			for (int x = 25; x < 113; x += 16) g.FillRectangle(light, x, 84, 7, 13);
			return;
		}
		if (game == 8 && shape == 2)
		{
			g.FillPolygon(shade, Points(64,8, 103,58, 65,116, 25,58)); g.FillPolygon(light, Points(64,8, 90,56, 64,80, 38,56)); return;
		}
		if (game == 9)
		{
			if (shape == 1)
			{
				g.FillEllipse(shade, 14, 19, 100, 95); g.FillEllipse(light, 26, 16, 76, 75);
				g.FillEllipse(dark, 40, 34, 48, 32); g.FillRectangle(shade, 45, 90, 38, 29);
			}
			else
			{
				g.FillRectangle(dark, 17, 24, 80, 83);
				g.FillPolygon(shade, Points(6,49, 20,23, 98,23, 122,54, 122,89, 104,103, 13,103, 6,88));
				g.FillPolygon(light, Points(19,48, 33,32, 91,32, 107,48, 107,74, 19,74));
				if (shape == 3) for (int x = 24; x < 100; x += 20) g.FillRectangle(dark, x, 42, 4, 44);
				else g.FillRectangle(dark, 77, 47, 24, 16);
			}
			return;
		}
		if (game == 10 && shape > 1)
		{
			int crown = shape == 2 ? 31 : 16;
			g.FillPolygon(shade, Points(4,37, 34,55, 42,31, 64,crown, 86,31, 94,55, 124,37, 105,93, 81,103, 64,87, 47,103, 23,93));
			g.FillPolygon(light, Points(20,53, 49,57, 64,crown + 10, 79,57, 108,53, 83,83, 45,83));
			g.FillRectangle(dark, 51, 65, 26, 12); return;
		}
		g.FillPolygon(shade, Points(4,106, 26,63, 44,69, 64,9, 84,69, 102,63, 124,106, 83,93, 64,117, 45,93));
		g.FillPolygon(light, Points(18,94, 47,77, 64,14, 81,77, 110,94, 77,86, 64,102, 51,86));
		g.FillEllipse(dark, 54, 49, 20, 29);
	}

	private static void DrawTierPiece(Graphics g, int game, int shape, Brush light, Brush shade, Brush dark)
	{
		if (shape == 1 && game != 15)
		{
			DrawTierPilot(g, game, light, shade, dark);
			return;
		}
		if (game == 17 && shape == 2)
		{
			g.FillPolygon(light, Points(0,34,64,4,128,34,64,62));
			g.FillPolygon(shade, Points(0,34,64,62,64,123,0,95));
			g.FillPolygon(dark, Points(64,62,128,34,128,95,64,123));
			return;
		}
		if (game == 11 && shape == 2)
		{
			g.FillRectangle(shade, 47, 52, 32, 63);
			g.FillPie(light, 4, 12, 120, 100, 180, 180);
			g.FillEllipse(dark, 34, 36, 12, 12); g.FillEllipse(dark, 77, 28, 17, 17);
			return;
		}
		if (game == 14 && shape == 3)
		{
			g.FillPolygon(shade, Points(28,91,45,110,76,110,97,91,97,61,80,57,77,82,56,82,49,54));
			g.FillRectangle(light, 24, 16, 82, 42); g.FillRectangle(dark, 40, 30, 51, 15);
			return;
		}
		if (game == 16 && shape == 2)
		{
			g.FillPolygon(shade, Points(1,21,21,10,107,5,126,23,121,101,106,124,20,118,4,100));
			g.FillPolygon(light, Points(8,28,51,19,118,12,115,63,74,55,15,77));
			g.FillPolygon(dark, Points(7,92,46,72,79,78,118,70,119,79,78,89,47,82,9,102));
			return;
		}
		if (shape == 2)
		{
			Point[] edge = Points(6,18,18,6,110,6,122,18,122,110,110,122,18,122,6,110);
			g.FillPolygon(dark, edge);
			g.FillPolygon(shade, Points(11,17,21,10,106,10,116,17,116,102,103,113,23,113,11,101));
			g.FillPolygon(light, Points(17,22,25,17,103,17,111,24,111,84,94,104,25,104,17,96));
			g.FillRectangle(shade, 29, 77, 66, 11);
			g.FillRectangle(dark, 34 + game % 6 * 8, 35, 17, 16);
			return;
		}
		if (game == 15 || game == 19)
		{
			int wing = shape == 3 ? 29 : 17;
			g.FillPolygon(shade, Points(1,91,25,49,49,57,64,wing,79,57,103,49,127,91,88,91,64,115,40,91));
			g.FillPolygon(light, Points(13,85,36,64,55,67,64,wing+5,73,67,92,64,115,85,79,82,64,104,49,82));
			g.FillEllipse(dark, 51, 56, 26, 28);
			return;
		}
		if (shape == 3 && game == 20)
		{
			g.FillEllipse(shade, 12, 26, 103, 94); g.FillEllipse(light, 21, 30, 79, 71);
			g.FillRectangle(dark, 57, 8, 16, 29); g.FillEllipse(light, 54, 3, 22, 16);
			return;
		}
		if (shape == 3)
		{
			g.FillPolygon(shade, Points(5,83,16,47,36,39,33,20,59,36,86,18,84,42,112,45,124,83,98,110,29,110));
			g.FillEllipse(light, 24, 37, 80, 62);
			g.FillEllipse(dark, 41, 57, 13, 16); g.FillEllipse(dark, 76, 57, 13, 16);
			return;
		}
		g.FillPolygon(shade, Points(15,109,26,57,43,22,77,13,108,49,113,110,88,110,84,95,44,95,40,110));
		g.FillPolygon(light, Points(23,81,34,52,46,26,78,23,98,47,105,81,89,96,38,95));
		g.FillRectangle(dark, 43, 44, 44, 23);
		g.FillRectangle(shade, 53, 49, 27, 6);
	}

	private static void DrawTierPilot(Graphics g, int game, Brush light, Brush shade, Brush dark)
	{
		switch (game)
		{
			case 11:
				g.FillPolygon(shade, Points(3,107,20,64,52,49,64,12,76,49,108,64,125,107,91,113,64,92,37,113));
				g.FillPolygon(light, Points(16,98,43,69,64,41,85,69,112,98,87,98,64,87,41,98));
				g.FillEllipse(dark, 52, 60, 24, 26); break;
			case 13:
				g.FillPolygon(shade, Points(14,93,14,41,38,12,90,12,114,41,114,93,92,114,37,114));
				g.FillPolygon(light, Points(24,83,24,44,48,23,80,23,105,44,105,83,81,102,48,102));
				g.FillRectangle(dark, 46, 40, 36, 48); g.FillRectangle(shade, 51, 48, 26, 21); break;
			case 14:
				g.FillRectangle(shade, 36, 69, 56, 40); g.FillRectangle(light, 27, 62, 18, 28); g.FillRectangle(light, 83, 62, 18, 28);
				g.FillRectangle(dark, 30, 105, 27, 16); g.FillRectangle(dark, 72, 105, 27, 16);
				g.FillEllipse(light, 34, 5, 60, 60); g.FillRectangle(shade, 28, 41, 71, 13); g.FillRectangle(dark, 46, 43, 36, 15); break;
			case 16:
				g.FillRectangle(dark, 5, 47, 26, 63); g.FillPolygon(shade, Points(27,110,33,57,81,50,103,71,104,111,85,119,42,117));
				g.FillEllipse(light, 25, 10, 78, 81); g.FillEllipse(dark, 43, 27, 51, 36);
				g.FillRectangle(light, 91, 72, 31, 12); g.FillPolygon(shade, Points(115,60,126,78,115,96)); break;
			case 17:
				g.FillPolygon(shade, Points(23,97,25,77,62,7,102,78,104,97,82,120,43,120));
				g.FillPolygon(light, Points(29,80,63,16,95,80,63,104)); g.FillPolygon(dark, Points(46,66,64,52,82,66,64,79));
				g.FillRectangle(shade, 32, 103, 24, 12); g.FillRectangle(shade, 73, 103, 24, 12); break;
			case 18:
				g.FillPolygon(shade, Points(9,85,16,38,45,47,51,18,81,18,88,47,112,38,122,84,94,108,35,108));
				g.FillPolygon(light, Points(24,77,48,60,54,33,77,33,83,60,108,77,87,97,45,97));
				g.FillRectangle(dark, 47, 65, 35, 13); break;
			case 19:
				g.FillPolygon(shade, Points(6,93,13,56,48,71,58,21,64,4,72,21,80,71,115,56,122,93,99,103,75,93,64,118,52,93,30,103));
				g.FillPolygon(light, Points(21,86,51,79,64,10,77,79,107,86,87,92,72,86,64,103,56,86,41,92));
				g.FillEllipse(dark, 56, 46, 16, 29); break;
			default:
				g.FillRectangle(dark, 5, 22, 26, 92); g.FillRectangle(dark, 97, 22, 26, 92);
				g.FillPolygon(shade, Points(24,89,24,31,54,12,77,12,104,31,104,89,90,111,37,111));
				g.FillPolygon(light, Points(36,76,36,40,53,27,78,27,94,40,94,76,80,98,50,98));
				g.FillRectangle(dark, 44, 50, 41, 18); break;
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
			new[] {0,12,10,7, 2,14,12,9, 5,17,15,12, 3,15,14,10},
			new[] {0,7,15,12, 5,12,19,17, 3,10,17,15, 2,9,14,21},
			new[] {0,12,6,13, 3,15,10,18, 0,7,12,19, 5,17,8,20},
			new[] {0,7,16,12, 4,11,14,16, 5,12,17,21, 2,9,14,21},
			new[] {0,4,7,12, 5,9,12,17, 7,11,14,19, 4,7,11,16},
			new[] {0,7,12,19, 1,8,13,20, 5,12,17,24, 3,10,15,22}
		};
		double step = game <= 10 ? new[] {0.44, 0.37, 0.49, 0.31, 0.34, 0.55, 0.28, 0.46, 0.39, 0.29}[game - 1] : 0.28 + (game % 6) * 0.037;
		double root = game <= 10 ? new[] {98.0, 110.0, 87.31, 73.42, 82.41, 65.41, 92.50, 103.83, 116.54, 69.30}[game - 1] : 65.41 * Math.Pow(2, (game - 11) / 12.0);
		int[] notes = game <= 10 ? tracks[game - 1] : ArrangeTierScore(game);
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

	private static int[] ArrangeTierScore(int game)
	{
		int[] result = new int[32];
		int[] chord = {0,3,7,10,12,15,19};
		int[] roots = {0,5,3,7};
		var random = new Random(game * 7919);
		for (int i = 0; i < result.Length; i++)
			result[i] = roots[(i / 8 + game) % roots.Length] + chord[i % 4 == 0 ? 0 : random.Next(1, chord.Length)];
		return result;
	}
}
