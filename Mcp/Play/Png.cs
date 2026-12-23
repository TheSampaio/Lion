using System.Buffers.Binary;
using System.IO.Compression;

namespace Lion.Mcp.Play;

/// <summary>
/// Turns a captured frame into a small PNG. Image tokens grow with pixel count, so a frame is box-filtered
/// down before encoding; half scale keeps text legible at a quarter of the cost.
/// </summary>
public static class Png
{
	/// <summary>Crops, flips and scales bottom-up RGB rows into a top-down RGB image.</summary>
	/// <param name="crop">x, y, width, height in top-down source pixels.</param>
	public static (byte[] Pixels, int Width, int Height) Prepare(byte[] rgb, int width, int height, (int X, int Y, int Width, int Height) crop, double scale)
	{
		int outWidth = Math.Max(1, (int)Math.Round(crop.Width * scale));
		int outHeight = Math.Max(1, (int)Math.Round(crop.Height * scale));
		var output = new byte[outWidth * outHeight * 3];

		for (int y = 0; y < outHeight; y++)
		{
			int y0 = crop.Y + y * crop.Height / outHeight, y1 = Math.Max(y0 + 1, crop.Y + (y + 1) * crop.Height / outHeight);
			for (int x = 0; x < outWidth; x++)
			{
				int x0 = crop.X + x * crop.Width / outWidth, x1 = Math.Max(x0 + 1, crop.X + (x + 1) * crop.Width / outWidth);
				int r = 0, g = 0, b = 0, count = 0;
				for (int sy = y0; sy < y1; sy++)
				{
					int row = (height - 1 - sy) * width * 3;
					for (int sx = x0; sx < x1; sx++)
					{
						int index = row + sx * 3;
						r += rgb[index]; g += rgb[index + 1]; b += rgb[index + 2];
						count++;
					}
				}
				int target = (y * outWidth + x) * 3;
				output[target] = (byte)(r / count);
				output[target + 1] = (byte)(g / count);
				output[target + 2] = (byte)(b / count);
			}
		}
		return (output, outWidth, outHeight);
	}

	public static byte[] Encode(byte[] rgb, int width, int height)
	{
		using var file = new MemoryStream();
		file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

		var header = new byte[13];
		BinaryPrimitives.WriteInt32BigEndian(header, width);
		BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
		header[8] = 8;  // bits per channel
		header[9] = 2;  // truecolour RGB
		WriteChunk(file, "IHDR", header);

		using (var compressed = new MemoryStream())
		{
			using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
			{
				int stride = width * 3;
				var filtered = new byte[stride + 1];
				for (int y = 0; y < height; y++)
				{
					// The Sub filter: flat game art compresses far better as differences from the left pixel.
					filtered[0] = 1;
					int row = y * stride;
					for (int i = 0; i < stride; i++)
						filtered[i + 1] = (byte)(rgb[row + i] - (i >= 3 ? rgb[row + i - 3] : 0));
					zlib.Write(filtered);
				}
			}
			WriteChunk(file, "IDAT", compressed.ToArray());
		}

		WriteChunk(file, "IEND", []);
		return file.ToArray();
	}

	static void WriteChunk(Stream stream, string type, byte[] data)
	{
		Span<byte> length = stackalloc byte[4];
		BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
		stream.Write(length);
		byte[] typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
		stream.Write(typeBytes);
		stream.Write(data);
		uint crc = Crc32(Crc32(0xFFFFFFFFu, typeBytes), data) ^ 0xFFFFFFFFu;
		Span<byte> checksum = stackalloc byte[4];
		BinaryPrimitives.WriteUInt32BigEndian(checksum, crc);
		stream.Write(checksum);
	}

	static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(n =>
	{
		uint c = (uint)n;
		for (int k = 0; k < 8; k++)
			c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
		return c;
	}).ToArray();

	static uint Crc32(uint crc, ReadOnlySpan<byte> data)
	{
		foreach (byte value in data)
			crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
		return crc;
	}
}
