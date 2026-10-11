using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Blazor_Maui_Inventory_webapp.Http;

/// <summary>
/// Django REST Framework's DecimalField renders as a JSON string by default (e.g. "45.00"
/// instead of 45.00) unless COERCE_DECIMAL_TO_STRING is turned off in Django's settings.
/// Some of this API's endpoints build their response as a raw dict with float(...) — those
/// already send real numbers. Endpoints that return a DRF serializer's .data directly (e.g.
/// create_product's ProductDetailSerializer) send strings instead. System.Text.Json's built-in
/// decimal converter only accepts a JSON number token, so a string here throws.
///
/// These two converters accept either shape, so this side of the wire doesn't care which
/// convention a given Django endpoint happens to use.
/// </summary>
public class LenientDecimalConverter : JsonConverter<decimal>
{
	public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		if (reader.TokenType == JsonTokenType.String)
		{
			var text = reader.GetString();
			return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
				? value
				: 0m;
		}

		return reader.GetDecimal();
	}

	public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options)
		=> writer.WriteNumberValue(value);
}

public class LenientNullableDecimalConverter : JsonConverter<decimal?>
{
	public override decimal? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		if (reader.TokenType == JsonTokenType.Null)
			return null;

		if (reader.TokenType == JsonTokenType.String)
		{
			var text = reader.GetString();
			return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
				? value
				: (decimal?)null;
		}

		return reader.GetDecimal();
	}

	public override void Write(Utf8JsonWriter writer, decimal? value, JsonSerializerOptions options)
	{
		if (value is null) writer.WriteNullValue();
		else writer.WriteNumberValue(value.Value);
	}
}
