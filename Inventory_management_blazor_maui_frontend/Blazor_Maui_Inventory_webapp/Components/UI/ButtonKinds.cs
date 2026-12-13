namespace Blazor_Maui_Inventory_webapp.Components.UI;

// Phase 2 (Task 7): the kinds and sizes of Button / IconButton. What each one is for: .claude/skills/app-design-system/
// reference/components.md ("Buttons").
public enum ButtonVariant
{
	Primary,     // coral: the ONE main thing to do on a screen
	Secondary,   // outlined: Cancel and other choices
	Ghost,       // just coral text: small actions (Export, Clear)
	Danger       // soft red: Delete
}

public enum ButtonSize
{
	Small,       // 44 px tall (still big enough to tap)
	Medium,      // 48 px tall: the usual one
	Large        // 56 px tall: a big main action (Save sale)
}
