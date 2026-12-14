namespace Blazor_Maui_Inventory_webapp.Components.UI;

// Phase 2 (Task 11): the pieces a <Table> is described with.

// Which side a column's words line up on (numbers line up on the right, End)
public enum ColumnAlign
{
	Start,
	Center,
	End
}

// One column of a <Table>: its header and how it behaves
public class TableColumn
{
	public string Key { get; set; } = "";       // the page's own name for it, e.g. "price" (sorting reports this)
	public string Title { get; set; } = "";     // what the header says
	public ColumnAlign Align { get; set; } = ColumnAlign.Start;
	public string? Width { get; set; }          // e.g. "120px" or "20%"; empty = the table decides
	public bool Sortable { get; set; }          // the header is a button that sorts by this column
}

// "Sort by this column, this way round": what a sort header click hands the page
public class TableSort
{
	public string Key { get; set; } = "";
	public bool Ascending { get; set; } = true;
}
