using System.Diagnostics;
using JsonSharp.Core;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.State;

namespace JsonSharp.Core.Tests;

public sealed class V08FeaturesTests
{
    private sealed record RowItem(int Id, string Name, int Score);

    private sealed class BigListState
    {
        public List<RowItem> Items { get; }
        public State<string> SortBy { get; } = new("id");
        public State<string> SortDir { get; } = new("asc");
        public State<int> SelectedId { get; } = new(0);

        public string? LastSortedCol { get; private set; }
        public RowItem? LastClickedRow { get; private set; }

        public BigListState(int count)
        {
            Items = Enumerable.Range(1, count)
                .Select(i => new RowItem(i, $"Item #{i}", (i * 17) % 100))
                .ToList();
        }

        public void HandleSort(string col)
        {
            LastSortedCol = col;
            if (SortBy.Value == col)
                SortDir.Value = SortDir.Value == "asc" ? "desc" : "asc";
            else
            {
                SortBy.Value = col;
                SortDir.Value = "asc";
            }
        }

        public void HandleRowClick(RowItem row)
        {
            LastClickedRow = row;
            SelectedId.Value = row.Id;
        }
    }

    [Fact]
    public void VirtualList_WithTenThousandItems_MaterializesOnlyVisibleWindowAndScrollsCleanly()
    {
        const string markup = """
        {
          "type": "VirtualList",
          "id": "vlist",
          "itemHeight": 40,
          "overscan": 2,
          "style": { "width": 500, "height": 400 },
          "children": [
            {
              "type": "Text",
              "for": "row in items",
              "key": "{{row.id}}",
              "text": "{{row.name}}"
            }
          ]
        }
        """;

        var state = new BigListState(10_000);
        using var session = new UiSession(JsonMarkupParser.Parse(markup), state);

        var sw = Stopwatch.StartNew();
        session.Update(new Size(500, 400));
        sw.Stop();

        var vlist = session.Root!;
        Assert.Equal(10_000, vlist.VirtualTotalCount);
        Assert.Equal(400_000f, vlist.ScrollContentHeight);
        // Initial viewport defaults to 600px -> ~20 nodes; way below 30 (not 10,000!)
        Assert.InRange(vlist.Children.Count, 10, 26);

        // Scroll halfway down (~row 5000 -> y = 200,000)
        Assert.True(session.ApplyScroll(vlist, 200_000f));
        session.Update(new Size(500, 400));

        Assert.InRange(vlist.VirtualStartIndex, 4995, 5000);
        Assert.InRange(vlist.Children.Count, 12, 20);
        Assert.Contains("Item #500", vlist.Children[3].Text);
        Assert.Equal(vlist.VirtualStartIndex * 40f, vlist.VirtualTopOffset);
    }

    [Fact]
    public void Table_ParsesColumns_VirtualizesScrollBounds_AndDispatchesSortAndRowClick()
    {
        const string markup = """
        {
          "type": "Table",
          "id": "tbl",
          "items": "items",
          "rowHeight": 36,
          "headerHeight": 40,
          "rowKey": "id",
          "sortBy": "{{sortBy}}",
          "sortDir": "{{sortDir}}",
          "selectedRow": "{{selectedId}}",
          "onSort": "HandleSort",
          "onRowClick": "HandleRowClick",
          "columns": [
            { "key": "id", "header": "ID", "width": 70, "sortable": true, "align": "right" },
            { "key": "name", "header": "Name", "flex": 1, "sortable": true },
            { "key": "score", "header": "Score", "width": 80, "sortable": true, "align": "center" }
          ],
          "style": { "width": 600, "height": 400 }
        }
        """;

        var state = new BigListState(5_000);
        using var session = new UiSession(JsonMarkupParser.Parse(markup), state);
        session.Update(new Size(600, 400));

        var table = session.Root!;
        Assert.True(table.IsTable);
        Assert.True(table.IsScrollable);
        Assert.Equal(3, table.TableColumns.Count);
        Assert.Equal(5_000, table.TableItems.Count);
        Assert.Equal(5_000 * 36f, table.ScrollContentHeight);
        // Body viewport is 400 - 40 (headerHeight) = 360 -> MaxScrollY = 180,000 - 360 = 179,640
        Assert.Equal(180_000f - 360f, table.MaxScrollY);

        // Sort dispatch
        Assert.True(session.DispatchTableSort(table, "score"));
        Assert.Equal("score", state.LastSortedCol);
        Assert.Equal("score", state.SortBy.Value);
        Assert.Equal("asc", state.SortDir.Value);

        Assert.True(session.DispatchTableSort(table, "score"));
        Assert.Equal("desc", state.SortDir.Value);

        // Row click dispatch
        Assert.True(session.DispatchTableRowClick(table, 42));
        Assert.NotNull(state.LastClickedRow);
        Assert.Equal(43, state.LastClickedRow!.Id);
        Assert.Equal(43, state.SelectedId.Value);

        session.Update(new Size(600, 400));
        Assert.Equal("43", table.SelectedRowKey);
    }

    [Fact]
    public void TableValueAccessor_ComputesFixedAndFlexWidths_AndReadsRecordsAndDictionaries()
    {
        var cols = new TableColumn[]
        {
            new("id", "ID", Width: 80f),
            new("title", "Title", Flex: 2f),
            new("owner", "Owner", Flex: 1f)
        };

        var widths = TableValueAccessor.ComputeColumnWidths(cols, 380f);
        Assert.Equal(80f, widths[0], 1);
        Assert.Equal(200f, widths[1], 1);
        Assert.Equal(100f, widths[2], 1);

        var rec = new RowItem(7, "Alpha", 99);
        Assert.Equal("Alpha", TableValueAccessor.GetCellText(rec, "name"));

        var dict = new Dictionary<string, object?> { ["Title"] = "Mock Row", ["Pts"] = 5 };
        Assert.Equal("Mock Row", TableValueAccessor.GetCellText(dict, "title"));
        Assert.Equal("5", TableValueAccessor.GetCellText(dict, "pts"));
    }
}
