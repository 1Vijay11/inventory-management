using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using NLog;

namespace Blazor_Maui_Inventory_webapp.Http;

/// <summary>
/// Shared JSON helpers for every service's HttpClient calls.
///
/// Why this exists: HttpClient.PostAsJsonAsync() (from System.Net.Http.Json) doesn't always
/// pre-compute a Content-Length, and can end up sending the body as chunked transfer-encoding
/// instead. Django's dev server (runserver) can't parse chunked request bodies at all — it
/// silently drops the data (fields come back as None) and throws "Bad request syntax" on the
/// leftover chunk-framing text. This bit AuthService.LoginAsync first; without a shared fix,
/// every other POST/PUT (create_product, sale_complete, cart_add_item, etc.) would hit the
/// exact same bug one at a time.
///
/// The fix: build requests manually with StringContent, which always knows its byte length up
/// front, so HttpClient sends a proper Content-Length header instead of chunking.
/// </summary>
public static class HttpClientJsonExtensions
{
	// Static logger — these are extension methods with no DI container to pull LogService
	// from, but NLog's LogManager is process-wide and already configured by the time any
	// HTTP call fires (LogService is constructed first thing in MauiProgram.CreateMauiApp).
	private static readonly Logger Log = LogManager.GetLogger("Http.Json");

	/// <summary>
	/// Single shared JSON options instance — snake_case naming to match DRF's serializer output
	/// (stock_quantity, sub_category, total_stock_value, etc.). Reuse this everywhere instead of
	/// creating a new JsonSerializerOptions per service.
	/// </summary>
	public static readonly JsonSerializerOptions JsonOptions = new()
	{
		PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
		// DRF renders DecimalField as a JSON string by default (COERCE_DECIMAL_TO_STRING),
		// which trips System.Text.Json's normal decimal converter — it only accepts a JSON
		// number token, not a string. These two accept either, so a wire-format inconsistency
		// on the Django side (some endpoints already send numbers via manual dict responses,
		// others send strings via a DRF serializer) doesn't crash deserialization here.
		Converters = { new LenientDecimalConverter(), new LenientNullableDecimalConverter() }
	};

	public static Task<HttpResponseMessage> PostJsonAsync<TRequest>(this HttpClient http, string requestUri, TRequest body)
		=> http.SendJsonAsync(HttpMethod.Post, requestUri, body);

	public static Task<HttpResponseMessage> PutJsonAsync<TRequest>(this HttpClient http, string requestUri, TRequest body)
		=> http.SendJsonAsync(HttpMethod.Put, requestUri, body);

	private static async Task<HttpResponseMessage> SendJsonAsync<TRequest>(this HttpClient http, HttpMethod method, string requestUri, TRequest body)
	{
		string json;
		try
		{
			json = JsonSerializer.Serialize(body, JsonOptions);
		}
		catch (Exception ex)
		{
			Log.Error(ex, "Failed to serialize {0} body for {1} {2}.", typeof(TRequest).Name, method, requestUri);
			throw;
		}

		var content = new StringContent(json, Encoding.UTF8, "application/json");
		var request = new HttpRequestMessage(method, requestUri) { Content = content };
		return await http.SendAsync(request);
	}

	/// <summary>
	/// Deserializes a response body using the shared snake_case JsonOptions.
	/// Use this instead of response.Content.ReadFromJsonAsync&lt;T&gt;() directly, so every
	/// service reads with the same options rather than each redeclaring them.
	///
	/// Swallows deserialization failures and returns default (null) rather than throwing —
	/// every call site already treats a null result as "this call didn't give us anything
	/// usable," so a malformed/unexpected body (e.g. Django's HTML error page instead of JSON)
	/// now falls into that same, already-handled path instead of throwing an unhandled
	/// exception up through the service and the page.
	/// </summary>
	public static async Task<TResponse?> ReadJsonAsync<TResponse>(this HttpContent content)
	{
		try
		{
			return await content.ReadFromJsonAsync<TResponse>(JsonOptions);
		}
		catch (Exception ex)
		{
			Log.Error(ex, "Failed to deserialize response body as {0}.", typeof(TResponse).Name);
			return default;
		}
	}
}
