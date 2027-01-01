namespace JsonSharp.Demo.Gallery;

public sealed record SnippetEntry(
    string Id,
    string Title,
    string Json,
    string CSharpFluent,
    string CodeBehind);

public static class ComponentCatalog
{
    private static readonly Dictionary<string, SnippetEntry> Entries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["button"] = new(
            "button",
            "Button",
            """
            {
              "type": "Row",
              "style": { "gap": 10 },
              "children": [
                { "type": "Button", "id": "primaryBtn", "class": "btn-primary", "label": "Primary", "onClick": "Save" },
                { "type": "Button", "label": "Danger", "style": { "background": "@danger", "color": "@bg", "borderRadius": 8 } },
                { "type": "Button", "label": "Pill", "style": { "background": "@purple", "color": "@bg", "borderRadius": 999 } },
                { "type": "Button", "label": "Disabled", "disabled": true }
              ]
            }
            """,
            """
            Row(
                Button("Primary", state.Save).Id("primaryBtn").Background("@accent").Color("@accentText").Bold().Radius(8),
                Button("Danger", state.Delete).Background("@danger").Color("@accentText").Radius(8),
                Button("Pill", state.Ping).Background("@purple").Color("@accentText").Radius(999),
                Button("Disabled").Disabled()
            ).Gap(10)
            """,
            """
            // Access by ID or Roslyn-generated AppView.Attach(session).PrimaryBtn
            var btn = session["primaryBtn"];
            btn.Label = "Saved!";
            btn.Background = "#22C55E";
            btn.Click += () => session.Notify("Clicked from code-behind!");
            """),

        ["text"] = new(
            "text",
            "Text",
            """
            {
              "type": "Column",
              "style": { "gap": 6 },
              "children": [
                { "type": "Text", "id": "heroText", "text": "Display Heading", "style": { "fontSize": 24, "fontWeight": "bold", "color": "@purple" } },
                { "type": "Text", "text": "Body with binding: {{ClickCount}}", "style": { "fontSize": 14, "color": "@text" } },
                { "type": "Text", "text": "Muted caption", "style": { "fontSize": 12, "color": "@muted" } }
              ]
            }
            """,
            """
            Column(
                Text("Display Heading").Id("heroText").FontSize(24).Bold().Color("@purple"),
                Text($"Body with binding: {state.ClickCount}").FontSize(14).Color("@text"),
                Text("Muted caption").FontSize(12).Color("@muted")
            ).Gap(6)
            """,
            """
            session["heroText"].Text = "Updated Heading";
            session["heroText"].Color = "#22C55E";
            """),

        ["textinput"] = new(
            "textinput",
            "TextInput",
            """
            {
              "type": "Column",
              "style": { "gap": 10 },
              "children": [
                { "type": "TextInput", "id": "nameInput", "bind": "SampleText", "placeholder": "Type anything...", "style": { "width": 280 } },
                { "type": "TextInput", "bind": "LimitedText", "maxLength": 16, "placeholder": "Max 16 chars", "style": { "width": 280 } },
                { "type": "TextInput", "placeholder": "Validation error", "errorText": "Required field", "style": { "width": 280 } }
              ]
            }
            """,
            """
            Column(
                TextInput(state.SampleText, v => state.SampleText = v, "Type anything...").Id("nameInput").Width(280),
                TextInput(state.LimitedText, v => state.LimitedText = v, "Max 16 chars").MaxLength(16).Width(280),
                TextInput("Validation error").Error("Required field").Width(280)
            ).Gap(10)
            """,
            """
            var input = session["nameInput"];
            input.Focus();
            input.SelectAll();
            input.TextChanged += txt => Console.WriteLine($"Typed: {txt}");
            """),

        ["textarea"] = new(
            "textarea",
            "TextArea",
            """
            {
              "type": "TextArea",
              "id": "notesEditor",
              "bind": "NotesText",
              "placeholder": "Write multi-line notes...",
              "rows": 4,
              "maxLength": 500,
              "style": { "width": "100%" }
            }
            """,
            """
            TextArea(state.NotesText, v => state.NotesText = v, "Write multi-line notes...", rows: 4)
                .Id("notesEditor")
                .MaxLength(500)
                .Width("100%")
            """,
            """
            session["notesEditor"].Focus();
            // Ctrl+Z / Ctrl+Y undo & redo work automatically!
            session.UndoInput(session.FindById("notesEditor")!);
            """),

        ["passwordinput"] = new(
            "passwordinput",
            "PasswordInput",
            """
            {
              "type": "Row",
              "style": { "gap": 12 },
              "children": [
                { "type": "PasswordInput", "id": "pwReveal", "bind": "Password", "revealToggle": true, "style": { "width": 230 } },
                { "type": "PasswordInput", "bind": "StrictPassword", "revealToggle": false, "style": { "width": 210 } }
              ]
            }
            """,
            """
            Row(
                PasswordInput(state.Password, v => state.Password = v, "Password...", revealToggle: true).Id("pwReveal").Width(230),
                PasswordInput(state.StrictPassword, v => state.StrictPassword = v, "Strict", revealToggle: false).Width(210)
            ).Gap(12)
            """,
            """
            // Toggle visibility programmatically
            session.TogglePasswordReveal(session.FindById("pwReveal")!);
            """),

        ["numberinput"] = new(
            "numberinput",
            "NumberInput",
            """
            {
              "type": "Row",
              "style": { "gap": 12 },
              "children": [
                { "type": "NumberInput", "id": "intQty", "bind": "IntNumber", "min": 0, "max": 100, "step": 1, "format": "F0", "style": { "width": 160 } },
                { "type": "NumberInput", "bind": "DecimalNumber", "min": 0, "max": 20, "step": 0.5, "format": "F1", "style": { "width": 160 } }
              ]
            }
            """,
            """
            Row(
                NumberInput(state.IntNumber, v => state.IntNumber = v, min: 0, max: 100, step: 1).Id("intQty").Format("F0").Width(160),
                NumberInput(state.DecimalNumber, v => state.DecimalNumber = v, min: 0, max: 20, step: 0.5f).Format("F1").Width(160)
            ).Gap(12)
            """,
            """
            session["intQty"].NumericValue = 42f;
            session.StepNumberInput(session.FindById("intQty")!, +5);
            """),

        ["checkbox"] = new(
            "checkbox",
            "Checkbox",
            """
            {
              "type": "Row",
              "style": { "gap": 18 },
              "children": [
                { "type": "Checkbox", "id": "cbAccept", "bind": "CbChecked", "label": "Checked" },
                { "type": "Checkbox", "bind": "CbUnchecked", "label": "Unchecked" },
                { "type": "Checkbox", "bind": "CbIndeterminate", "label": "Indeterminate", "indeterminate": true },
                { "type": "Checkbox", "label": "Disabled", "disabled": true }
              ]
            }
            """,
            """
            Row(
                Checkbox("Checked", state.CbChecked, v => state.CbChecked = v).Id("cbAccept"),
                Checkbox("Unchecked", state.CbUnchecked, v => state.CbUnchecked = v),
                Checkbox("Indeterminate", state.CbIndeterminate, v => state.CbIndeterminate = v).Indeterminate(state.CbIndeterminate),
                Checkbox("Disabled").Disabled()
            ).Gap(18)
            """,
            """
            session["cbAccept"].IsChecked = true;
            session["cbAccept"].Label = "Accepted!";
            """),

        ["radiogroup"] = new(
            "radiogroup",
            "RadioGroup",
            """
            {
              "type": "RadioGroup",
              "id": "planRadio",
              "bind": "RadioVertical",
              "direction": "row",
              "options": [
                { "value": "free", "label": "Free" },
                { "value": "pro", "label": "Pro" },
                { "value": "enterprise", "label": "Enterprise" }
              ]
            }
            """,
            """
            RadioGroup(state.RadioVertical, v => state.RadioVertical = v,
                [new("free", "Free"), new("pro", "Pro"), new("enterprise", "Enterprise")],
                direction: "row").Id("planRadio")
            """,
            """
            session.SelectRadioOption(session.FindById("planRadio")!, "enterprise");
            """),

        ["toggle"] = new(
            "toggle",
            "Toggle",
            """
            {
              "type": "Row",
              "style": { "gap": 18 },
              "children": [
                { "type": "Toggle", "id": "autoSaveToggle", "bind": "ToggleA", "label": "Auto-Save", "style": { "background": "@accent" } },
                { "type": "Toggle", "bind": "ToggleB", "label": "Beta Mode", "style": { "background": "@success" } },
                { "type": "Toggle", "label": "Disabled", "disabled": true }
              ]
            }
            """,
            """
            Row(
                Toggle("Auto-Save", state.ToggleA, v => state.ToggleA = v).Id("autoSaveToggle").Background("@accent"),
                Toggle("Beta Mode", state.ToggleB, v => state.ToggleB = v).Background("@success"),
                Toggle("Disabled").Disabled()
            ).Gap(18)
            """,
            """
            session["autoSaveToggle"].IsChecked = true;
            """),

        ["slider"] = new(
            "slider",
            "Slider",
            """
            {
              "type": "Column",
              "style": { "gap": 10 },
              "children": [
                { "type": "Slider", "id": "fineSlider", "bind": "SliderFine", "min": 0, "max": 100, "step": 1, "style": { "width": 260, "background": "@accent" } },
                { "type": "Slider", "bind": "SliderCoarse", "min": 0, "max": 100, "step": 10, "style": { "width": 260, "background": "@purple" } }
              ]
            }
            """,
            """
            Column(
                Slider(state.SliderFine, v => state.SliderFine = v, 0, 100, 1).Id("fineSlider").Width(260).Background("@accent"),
                Slider(state.SliderCoarse, v => state.SliderCoarse = v, 0, 100, 10).Width(260).Background("@purple")
            ).Gap(10)
            """,
            """
            session["fineSlider"].NumericValue = 75f;
            """),

        ["select"] = new(
            "select",
            "Select",
            """
            {
              "type": "Select",
              "id": "statusSelect",
              "bind": "SelectStatus",
              "placeholder": "Choose status...",
              "options": [
                { "value": "all", "label": "All Items" },
                { "value": "active", "label": "Active" },
                { "value": "done", "label": "Completed" }
              ],
              "style": { "width": 220 }
            }
            """,
            """
            Select(state.SelectStatus, v => state.SelectStatus = v,
                [new("all", "All Items"), new("active", "Active"), new("done", "Completed")],
                "Choose status...").Id("statusSelect").Width(220)
            """,
            """
            session.SelectDropdownOption(session.FindById("statusSelect")!, "done");
            """),

        ["tabs"] = new(
            "tabs",
            "Tabs",
            """
            {
              "type": "Column",
              "style": { "gap": 12 },
              "children": [
                { "type": "Tabs", "id": "navTabs", "bind": "TabUnderline", "variant": "underline", "tabs": ["Overview", "Metrics", "Settings"] },
                { "type": "Tabs", "bind": "TabPill", "variant": "pill", "tabs": ["All", "Open", "Closed"] }
              ]
            }
            """,
            """
            Column(
                Tabs(state.TabUnderline, v => state.TabUnderline = v, [new("overview","Overview"), new("metrics","Metrics"), new("settings","Settings")], "underline").Id("navTabs"),
                Tabs(state.TabPill, v => state.TabPill = v, [new("all","All"), new("open","Open"), new("closed","Closed")], "pill")
            ).Gap(12)
            """,
            """
            session.SelectTab(session.FindById("navTabs")!, "metrics");
            """),

        ["progressbar"] = new(
            "progressbar",
            "ProgressBar",
            """
            {
              "type": "Column",
              "style": { "gap": 10 },
              "children": [
                { "type": "ProgressBar", "id": "dlBar", "bind": "ProgressValue", "max": 100, "showLabel": true, "style": { "width": 300, "background": "@accent" } },
                { "type": "ProgressBar", "value": 85, "max": 100, "showLabel": true, "style": { "width": 300, "background": "@success" } },
                { "type": "ProgressBar", "indeterminate": true, "style": { "width": 300, "background": "@purple" } }
              ]
            }
            """,
            """
            Column(
                ProgressBar(state.ProgressValue, 100f, showLabel: true).Id("dlBar").Width(300).Background("@accent"),
                ProgressBar(85f, 100f, showLabel: true).Width(300).Background("@success"),
                ProgressBar().Indeterminate().Width(300).Background("@purple")
            ).Gap(10)
            """,
            """
            session["dlBar"].NumericValue = 100f;
            session["dlBar"].Background = "@success";
            """),

        ["spinner"] = new(
            "spinner",
            "Spinner & Divider",
            """
            {
              "type": "Column",
              "style": { "gap": 12 },
              "children": [
                {
                  "type": "Row",
                  "style": { "gap": 18, "align": "center" },
                  "children": [
                    { "type": "Spinner", "size": 18, "strokeWidth": 2.5, "style": { "color": "@accent" } },
                    { "type": "Spinner", "size": 28, "strokeWidth": 3, "style": { "color": "@purple" } },
                    { "type": "Spinner", "size": 38, "strokeWidth": 4, "style": { "color": "@success" } }
                  ]
                },
                { "type": "Divider", "label": "SECTION BREAK", "style": { "width": "100%" } }
              ]
            }
            """,
            """
            Column(
                Row(
                    Spinner(18f, 2.5f).Color("@accent"),
                    Spinner(28f, 3f).Color("@purple"),
                    Spinner(38f, 4f).Color("@success")
                ).Gap(18).Align("center"),
                Divider("SECTION BREAK").Width("100%")
            ).Gap(12)
            """,
            """
            session["loadingSpinner"].IsVisible = false;
            """),

        ["layout"] = new(
            "layout",
            "Layout (Grid, Wrap, Row, Column, Box)",
            """
            {
              "type": "Column",
              "style": { "gap": 12 },
              "children": [
                {
                  "type": "Grid",
                  "columns": 3,
                  "style": { "gap": 10, "width": "100%" },
                  "children": [
                    { "type": "Box", "style": { "padding": 14, "background": "@surfaceAlt", "borderRadius": 8 }, "children": [{ "type": "Text", "text": "Grid 1" }] },
                    { "type": "Box", "style": { "padding": 14, "background": "@surfaceAlt", "borderRadius": 8 }, "children": [{ "type": "Text", "text": "Grid 2" }] },
                    { "type": "Box", "style": { "padding": 14, "background": "@surfaceAlt", "borderRadius": 8 }, "children": [{ "type": "Text", "text": "Grid 3" }] }
                  ]
                },
                {
                  "type": "Wrap",
                  "style": { "gap": 8 },
                  "children": [
                    { "type": "Text", "text": ".NET 11", "style": { "padding": [4, 10], "background": "@surfaceAlt", "borderRadius": 999 } },
                    { "type": "Text", "text": "SkiaSharp", "style": { "padding": [4, 10], "background": "@surfaceAlt", "borderRadius": 999 } },
                    { "type": "Text", "text": "NativeAOT", "style": { "padding": [4, 10], "background": "@surfaceAlt", "borderRadius": 999 } }
                  ]
                }
              ]
            }
            """,
            """
            Column(
                Grid(3,
                    Box(Text("Grid 1")).Padding(14).Background("@surfaceAlt").Radius(8),
                    Box(Text("Grid 2")).Padding(14).Background("@surfaceAlt").Radius(8),
                    Box(Text("Grid 3")).Padding(14).Background("@surfaceAlt").Radius(8)
                ).Gap(10).Width("100%"),
                Wrap(
                    ForEach([".NET 11", "SkiaSharp", "NativeAOT"], tag =>
                        Text(tag).Padding(4, 10).Background("@surfaceAlt").Radius(999))
                ).Gap(8)
            ).Gap(12)
            """,
            """
            session["demoSlot"].SetChildren(
                Text("Injected dynamically via ElementRef.SetChildren!").Color("@success")
            );
            """),

        ["table"] = new(
            "table",
            "Table, Svg, Image & Custom Skia",
            """
            {
              "type": "Table",
              "id": "galleryTable",
              "items": "FilteredRows",
              "rowKey": "id",
              "sortBy": "{{TableSortCol}}",
              "sortDir": "{{TableSortDir}}",
              "selectedRow": "{{SelectedRowId}}",
              "onSort": "SortTable",
              "columns": [
                { "key": "id", "header": "ID", "width": 56, "align": "right" },
                { "key": "component", "header": "Component", "flex": 1 },
                { "key": "category", "header": "Category", "width": 110 },
                { "key": "version", "header": "Since", "width": 72 },
                { "key": "score", "header": "Score", "width": 70, "align": "right" }
              ],
              "style": { "width": "100%", "height": 240 }
            }
            """,
            """
            Table(
                [
                    new TableColumn("id", "ID", Width: 56, Align: TextAlign.Right),
                    new TableColumn("component", "Component", Flex: 1),
                    new TableColumn("category", "Category", Width: 110),
                    new TableColumn("version", "Since", Width: 72),
                    new TableColumn("score", "Score", Width: 70, Align: TextAlign.Right)
                ],
                state.FilteredRows
            ).RowKey("id").SortBy(state.TableSortCol, state.TableSortDir)
             .SelectedRow(state.SelectedRowId).OnSort(state.SortTable)
             .Width("100%").Height(240)
            """,
            """
            // Zero-reflection NativeAOT table rows via ITableRowAccessor:
            public sealed record GalleryTableRow(int Id, string Component, ...) : ITableRowAccessor
            {
                public object? GetCellValue(string key) => key switch { "id" => Id, ... };
            }
            """),

        ["dialogs"] = new(
            "dialogs",
            "Dialogs, Native File Pickers & ElementRef",
            """
            {
              "type": "Button",
              "id": "playgroundTarget",
              "label": "Target Element (id: playgroundTarget)",
              "style": { "background": "@surfaceAlt", "color": "@text", "padding": [10, 18], "borderRadius": 8 }
            }
            """,
            """
            // Awaitable Modal Dialogs + Native OS File Pickers
            bool ok = await session.Dialogs.ConfirmAsync("Delete Item?", "This cannot be undone.", isDanger: true);
            string? input = await session.Dialogs.PromptAsync("Rename", defaultValue: "MyView");
            string? file = await session.NativeDialogs!.OpenFileAsync(new FileDialogOptions("Open View"));
            """,
            """
            // Live ElementRef mutations survive reactive state re-renders!
            var el = session["playgroundTarget"];
            el.Label = "Mutated from Code-Behind!";
            el.Background = "#22C55E";
            el.Color = "#11111B";
            // Restore back to template defaults:
            el.ClearOverrides();
            """)
    };

    public static SnippetEntry Get(string id) =>
        Entries.TryGetValue(id, out var entry) ? entry : Entries["button"];
}
