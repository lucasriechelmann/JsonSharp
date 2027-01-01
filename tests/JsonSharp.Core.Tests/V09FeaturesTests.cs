using JsonSharp.Core;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;

namespace JsonSharp.Core.Tests;

public sealed class V09FeaturesTests
{
    private sealed class InteractionState
    {
        public List<string> Items { get; } = ["Alpha", "Beta", "Gamma"];
        public bool PaletteOpen { get; private set; }
        public string? LastAction { get; private set; }

        public void Reorder(string fromKey, string toKey)
        {
            var src = Items.IndexOf(fromKey);
            var dst = Items.IndexOf(toKey);
            if (src < 0 || dst < 0 || src == dst) return;
            var item = Items[src];
            Items.RemoveAt(src);
            Items.Insert(dst, item);
            LastAction = $"moved:{fromKey}->{toKey}";
        }

        public void TogglePalette() => PaletteOpen = !PaletteOpen;
        public void DeleteItem(string name)
        {
            Items.Remove(name);
            LastAction = $"deleted:{name}";
        }
    }

    [Fact]
    public void DragAndDrop_DispatchesPayloadAndTarget_AndReordersItems()
    {
        const string markup = """
        {
          "type": "Column",
          "children": [
            {
              "type": "Text",
              "for": "item in items",
              "key": "{{item}}",
              "text": "{{item}}",
              "draggable": true,
              "dragData": "{{item}}",
              "onDrop": "Reorder($dragData, item)"
            }
          ]
        }
        """;

        var state = new InteractionState();
        using var session = new UiSession(JsonMarkupParser.Parse(markup), state);
        session.Update(new Size(400, 300));

        var first = session.Root!.Children[0];
        var third = session.Root!.Children[2];
        Assert.True(first.IsDraggable);
        Assert.Equal("Alpha", first.DragData);

        Assert.True(session.DispatchDrop(third, first.DragData!));
        Assert.Equal(["Beta", "Gamma", "Alpha"], state.Items);
        Assert.Equal("moved:Alpha->Gamma", state.LastAction);
    }

    [Fact]
    public void ContextMenu_OpensDispatchesScopedAction_AndCloses()
    {
        const string markup = """
        {
          "type": "Column",
          "children": [
            {
              "type": "Text",
              "for": "item in items",
              "key": "{{item}}",
              "text": "{{item}}",
              "contextMenu": [
                { "label": "Delete {{item}}", "danger": true, "onClick": "DeleteItem(item)" }
              ]
            }
          ]
        }
        """;

        var state = new InteractionState();
        using var session = new UiSession(JsonMarkupParser.Parse(markup), state);
        session.Update(new Size(400, 300));

        var second = session.Root!.Children[1];
        Assert.Single(second.ContextMenu);
        Assert.Equal("Delete Beta", second.ContextMenu[0].Label);
        Assert.True(second.ContextMenu[0].Danger);

        session.OpenContextMenu(second, 120, 80);
        Assert.NotNull(session.ActiveContextMenu);

        Assert.True(session.DispatchContextMenuItem(0));
        Assert.Null(session.ActiveContextMenu);
        Assert.Equal(["Alpha", "Gamma"], state.Items);
        Assert.Equal("deleted:Beta", state.LastAction);
    }

    [Fact]
    public void Shortcuts_NormalizeChords_AndDispatchActions()
    {
        Assert.Equal("Ctrl+Shift+K", ShortcutNormalizer.Normalize("shift + ctrl + k"));
        Assert.Equal("Ctrl+1", ShortcutNormalizer.Normalize("control+1"));

        const string markup = """
        {
          "type": "Column",
          "role": "application",
          "ariaLabel": "Main App",
          "shortcuts": {
            "ctrl+k": "TogglePalette"
          },
          "children": [
            {
              "type": "Button",
              "label": "Help",
              "tooltip": "Press Ctrl+K",
              "role": "button",
              "ariaLabel": "Open Help"
            }
          ]
        }
        """;

        var state = new InteractionState();
        using var session = new UiSession(JsonMarkupParser.Parse(markup), state);
        session.Update(new Size(400, 300));

        Assert.Equal("application", session.Root!.Role);
        Assert.Equal("Main App", session.Root!.AriaLabel);
        Assert.Equal("Press Ctrl+K", session.Root!.Children[0].Tooltip);
        Assert.Equal("Open Help", session.Root!.Children[0].AriaLabel);

        Assert.True(session.DispatchShortcut("CTRL+K"));
        Assert.True(state.PaletteOpen);
        Assert.True(session.DispatchShortcut("ctrl + k"));
        Assert.False(state.PaletteOpen);
    }
}
