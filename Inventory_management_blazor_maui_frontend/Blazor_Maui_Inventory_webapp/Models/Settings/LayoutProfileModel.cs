using System.Text.Json;

namespace Blazor_Maui_Inventory_webapp.Models.Settings;

// DATA-4: one layout profile, as the pages use it (the settings already turned into C# classes).
public class LayoutProfileModel
{
	public int Id { get; set; }
	public string Name { get; set; } = "";
	public LayoutSettings Settings { get; set; } = new();
	public DateTime UpdatedAt { get; set; }
}

// One layout profile exactly as the server sends it (GET layout-profiles/ and every write).
// settings stays raw JSON here: LayoutSettings.FromJson reads it key by key, so one odd value can't break the whole profile.
public class LayoutProfileResponse
{
	public int Id { get; set; }
	public string Name { get; set; } = "";
	public JsonElement Settings { get; set; }
	public DateTime UpdatedAt { get; set; }
}

// POST layout-profiles/create/
public class CreateLayoutProfileRequest
{
	public string Name { get; set; } = "";
	public LayoutSettings Settings { get; set; } = new();
}

// PUT layout-profiles/<id>/update/ with only the name (online only, D3)
public class RenameLayoutProfileRequest
{
	public string Name { get; set; } = "";
}

// PUT layout-profiles/<id>/update/ with only the settings. Also the outbox payload of UpdateLayoutProfile (works offline).
public class UpdateLayoutSettingsRequest
{
	public LayoutSettings Settings { get; set; } = new();
}
