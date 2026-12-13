using SQLite;

namespace Blazor_Maui_Inventory_webapp.Models.Settings;

// DATA-4: the phone's copies of the three settings tables, in the per-user cache file (like CategoryCacheEntry).

// The account settings: always one row, Id = 1.
[Table("AccountSettingsCache")]
public class AccountSettingsCacheEntry
{
	[PrimaryKey]
	public int Id { get; set; } = 1;
	public bool UseCategories { get; set; } = true;
	public bool UseSubcategories { get; set; } = true;
	public int? LowStockDefault { get; set; }
	public DateTime UpdatedAt { get; set; }
}

// The business profile: always one row, Id = 1.
[Table("BusinessProfileCache")]
public class BusinessProfileCacheEntry
{
	[PrimaryKey]
	public int Id { get; set; } = 1;
	public string DisplayName { get; set; } = "";
	public string BusinessName { get; set; } = "";
	public string BusinessType { get; set; } = "";
	public string? LogoUrl { get; set; }
	public DateTime UpdatedAt { get; set; }
}

// One row per layout profile. The settings are kept as JSON text (LayoutSettings.ToJson / FromJson).
[Table("LayoutProfileCache")]
public class LayoutProfileCacheEntry
{
	[PrimaryKey]
	public int Id { get; set; }   // always the server's id: profiles are only made online (plan decision D3)
	public string Name { get; set; } = "";
	public string SettingsJson { get; set; } = "";
	public DateTime UpdatedAt { get; set; }
}

// DATA-4 Task 5: which layout profile THIS device uses. Phone-only, never sent anywhere. Always one row, Id = 1.
// It lives in the per-user cache file, so two accounts on one device each have their own (KI-1).
// Not in CacheSchema.CacheTableNames on purpose: a cache rebuild doesn't make the profile id wrong, so it's kept.
[Table("DeviceState")]
public class DeviceStateEntry
{
	[PrimaryKey]
	public int Id { get; set; } = 1;
	public int? LayoutProfileId { get; set; }
}
