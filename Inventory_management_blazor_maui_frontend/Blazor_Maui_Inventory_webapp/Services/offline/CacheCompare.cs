using System.Text.Json;
using System.Text.Json.Serialization;

namespace Blazor_Maui_Inventory_webapp.Services.Offline;

// Answers "is the server's list the same as what we already showed from the cache?"
//
// We turn both lists into JSON text and compare the text (the same idea ProductService and CategoryService use).
// One catch: SQLite saves a decimal as a floating point number, so the server's 23.0 comes back from the cache
// as 23. Same value, different text ("23.0" vs "23"), and the plain compare would say "different" every time.
// So here every decimal is written as a double while comparing, which makes 23.0 and 23 the same text.
public static class CacheCompare
{
	private static readonly JsonSerializerOptions CompareOptions = new()
	{
		Converters = { new DecimalAsDoubleConverter() }
	};

	public static bool IsSame<T>(List<T> fresh, List<T> cached)
	{
		var freshJson = JsonSerializer.Serialize(fresh, CompareOptions);
		var cachedJson = JsonSerializer.Serialize(cached, CompareOptions);
		return freshJson == cachedJson;
	}

	// Only used for writing (comparing), never for reading server replies.
	private class DecimalAsDoubleConverter : JsonConverter<decimal>
	{
		public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
		{
			return reader.GetDecimal();
		}

		public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options)
		{
			writer.WriteNumberValue((double)value);
		}
	}
}
