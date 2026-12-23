using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Lion.Mcp.Knowledge;

/// <summary>
/// JSON as short as it can be while staying exact enough to act on: no whitespace, and floats rounded to
/// four significant digits, so 0.20000000298023224 reads as 0.2.
/// </summary>
public static class CompactJson
{
	public static string Write(JsonNode? node)
	{
		var text = new StringBuilder();
		Append(text, node);
		return text.ToString();
	}

	public static string Number(double value)
	{
		if (Math.Abs(value) < 1e-9)
			return "0";
		double rounded = Math.Round(value, Math.Max(0, 3 - (int)Math.Floor(Math.Log10(Math.Abs(value)))));
		return rounded.ToString("0.####", CultureInfo.InvariantCulture);
	}

	static void Append(StringBuilder text, JsonNode? node)
	{
		switch (node)
		{
			case null:
				text.Append("null");
				break;
			case JsonObject value:
				text.Append('{');
				bool first = true;
				foreach (var (key, child) in value)
				{
					if (!first) text.Append(',');
					first = false;
					text.Append(JsonSerializer.Serialize(key)).Append(':');
					Append(text, child);
				}
				text.Append('}');
				break;
			case JsonArray array:
				text.Append('[');
				for (int i = 0; i < array.Count; i++)
				{
					if (i > 0) text.Append(',');
					Append(text, array[i]);
				}
				text.Append(']');
				break;
			case JsonValue value when value.GetValueKind() == JsonValueKind.Number:
				text.Append(value.TryGetValue(out long integer) ? integer.ToString(CultureInfo.InvariantCulture) : Number(value.GetValue<double>()));
				break;
			default:
				text.Append(node.ToJsonString());
				break;
		}
	}
}
