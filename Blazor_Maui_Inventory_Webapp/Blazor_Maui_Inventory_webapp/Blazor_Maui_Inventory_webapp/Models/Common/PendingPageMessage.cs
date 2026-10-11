namespace Blazor_Maui_Inventory_webapp.Models.Common;

// A one-shot "mailbox" for handing a single message across a page navigation.
// Not a message service — no list, no timer, no display logic of its own.
// A page sets it right before navigating away; the next page reads it once,
// pushes it through its own normal DisplayMessage(), and clears it immediately
// so it can never reappear on a later visit.
public class PendingPageMessage
{
    public PageMessage? Message { get; set; }
}
