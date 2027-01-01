using JsonSharp.Core;
using JsonSharp.Core.Builder;
using JsonSharp.Core.Markup;
using JsonSharp.Core.Platform;
using JsonSharp.Core.State;
using JsonSharp.Core.Styling;
using static JsonSharp.Core.UI;

namespace JsonSharp.Demo.Gallery;

public static class ComponentGalleryView
{
    public static void ConfigureRoutes(UiSession session, GalleryState state, string? logoPath)
    {
        session.Router
            .Map("/buttons", () => BuildButtonsAndTextPage(state))
            .Map("/inputs", () => BuildInputsPage(state))
            .Map("/selection", () => BuildSelectionPage(state))
            .Map("/feedback", () => BuildFeedbackPage(state))
            .Map("/layout", () => BuildLayoutPage(state))
            .Map("/data", () => BuildDataAndMediaPage(state, logoPath))
            .Map("/dialogs", () => BuildDialogsAndCodeBehindPage(session, state));

        session.Router.Navigate("/buttons");
    }

    public static ElementBuilder BuildShell(GalleryState state, Func<UiSession?> getSession, Action<string> applyPreset)
    {
        var activeSnippet = ComponentCatalog.Get(state.SelectedSnippetId);
        var activeCode = state.ActiveCodeTab switch
        {
            "csharp" => activeSnippet.CSharpFluent,
            "codebehind" => activeSnippet.CodeBehind,
            _ => activeSnippet.Json
        };

        return Row(
            // ── Left Navigation Sidebar ──────────────────────────────
            Column(
                Text("JsonSharp v2.0").FontSize(19).Bold().Color("@purple"),
                Text("Component Gallery").FontSize(12).Color("@muted"),
                Divider().Width("100%"),
                NavItem("Buttons & Text", "/buttons", "button", state, getSession),
                NavItem("Text & Number Inputs", "/inputs", "textinput", state, getSession),
                NavItem("Selection Controls", "/selection", "checkbox", state, getSession),
                NavItem("Feedback & Dividers", "/feedback", "progressbar", state, getSession),
                NavItem("Layout Containers", "/layout", "layout", state, getSession),
                NavItem("Data, Media & Skia", "/data", "table", state, getSession),
                NavItem("Dialogs & Code-Behind", "/dialogs", "dialogs", state, getSession),
                Spacer(),
                Divider("Theme").Width("100%"),
                Select(
                    state.ThemePreset,
                    preset => { state.ThemePreset = preset; applyPreset(preset); },
                    [
                        new("catppuccin", "Catppuccin"),
                        new("fluent", "Fluent (Win11)"),
                        new("nord", "Nord"),
                        new("minimallight", "Minimal Light"),
                        new("highcontrast", "High Contrast")
                    ]
                ).Width("100%"),
                Toggle(state.IsDark ? "Dark Palette" : "Light Palette", state.IsDark, v => state.IsDark = v),
                Button(state.ShowCodePanel ? "Hide Code Panel" : "Show Code Panel", () => state.ShowCodePanel = !state.ShowCodePanel)
                    .Width("100%").Padding(7, 10).Radius(6).Background("@surfaceAlt").Color("@text").FontSize(12)
            )
            .Width(220).Height("100%").Padding(16).Gap(8)
            .Background("@surface").Border(1, "@border"),

            // ── Center Routed Showcase Area ──────────────────────────
            RouterOutlet().Flex(1).Height("100%"),

            // ── Right Live Code Inspector Drawer ─────────────────────
            When(state.ShowCodePanel, () =>
                Column(
                    Row(
                        Column(
                            Text("LIVE CODE INSPECTOR").FontSize(10).Bold().Color("@accent"),
                            Text(activeSnippet.Title).FontSize(15).Bold().Color("@text")
                        ).Flex(1).Gap(2),
                        Button("Copy", () => state.CopySnippet(activeSnippet.Id, state.ActiveCodeTab))
                            .Padding(6, 12).Radius(6).Background("@accent").Color("@accentText").Bold().FontSize(12)
                    ).Width("100%").Align("center").Gap(8),
                    Tabs(
                        state.ActiveCodeTab,
                        tab => state.ActiveCodeTab = tab,
                        [
                            new("json", "JSONC"),
                            new("csharp", "C# Fluent"),
                            new("codebehind", "Code-Behind")
                        ],
                        variant: "pill"
                    ).Width("100%"),
                    ScrollView(
                        Text(activeCode)
                            .FontFamily("Consolas")
                            .FontSize(12)
                            .Color("@text")
                    )
                    .Flex(1).Width("100%").Padding(12)
                    .Background("@bg").Border(1, "@border").Radius(8),
                    Row(
                        SmallCopyBtn("Copy JSON", () => state.CopySnippet(activeSnippet.Id, "json")),
                        SmallCopyBtn("Copy C#", () => state.CopySnippet(activeSnippet.Id, "csharp")),
                        SmallCopyBtn("Copy Code-Behind", () => state.CopySnippet(activeSnippet.Id, "codebehind"))
                    ).Gap(6).Width("100%")
                )
                .Width(390).Height("100%").Padding(16).Gap(10)
                .Background("@surface").Border(1, "@border")
            )
        ).Fill().Background("@bg");
    }

    // ── Page 1: Buttons & Text ────────────────────────────────────────
    private static ElementBuilder BuildButtonsAndTextPage(GalleryState s) =>
        PageContainer("Buttons & Text", "Interactive button variants (async busy, pill, danger, outline, disabled, icon+label) and typography styles.",
            ShowcaseCard(s, "button", "Button — Configurations", "Primary, Secondary, Danger, Pill, Outline, Disabled, Async Task, and Icon + Label child buttons.",
                Wrap(
                    Button($"Primary ({s.ClickCount})", () => s.ClickCount++)
                        .Background("@accent").Color("@accentText").Bold().Padding(9, 18).Radius(8),
                    Button("Secondary", () => s.Toasts.Info("Secondary button clicked"))
                        .Background("@surfaceAlt").Color("@text").Padding(9, 18).Radius(8),
                    Button("Danger", () => s.Toasts.Error("Danger action triggered!"))
                        .Background("@danger").Color("@accentText").Bold().Padding(9, 18).Radius(8),
                    Button("Pill Accent", () => s.Toasts.Success("Pill button clicked!"))
                        .Background("@purple").Color("@accentText").Bold().Padding(9, 20).Radius(999),
                    Button("Outlined", () => s.Toasts.Info("Outlined clicked"))
                        .Background("transparent").Border(1.5f, "@accent").Color("@accent").Padding(8, 16).Radius(8),
                    Button(s.IsAsyncBusy ? "Running..." : "Async Task (900ms)", s.SimulateAsyncWork)
                        .Background("@success").Color("@accentText").Bold().Padding(9, 18).Radius(8),
                    Button("Disabled").Disabled().Padding(9, 18).Radius(8),
                    Button(
                        Svg("M12 2L15 8L22 9L17 14L18 21L12 18L6 21L7 14L2 9L9 8Z", "0 0 24 24").Size(16, 16).Color("@warning"),
                        Text("Starred").FontSize(14).Bold().Color("@text")
                    ).OnClick(() => s.Toasts.Success("Starred!")).Background("@surfaceAlt").Padding(8, 14).Radius(8).Gap(6)
                ).Gap(10)
            ),
            ShowcaseCard(s, "text", "Text — Typography & Semantic Colors", "Font sizes, weights, and @theme semantic tokens.",
                Column(
                    Text("Display Heading (26px Bold @purple)").FontSize(26).Bold().Color("@purple"),
                    Text("Section Subtitle (18px SemiBold @text)").FontSize(18).SemiBold().Color("@text"),
                    Text($"Interpolated / Reactive Body — Button clicks: {s.ClickCount}").FontSize(14).Color("@subtext"),
                    Row(
                        Text("@accent").Color("@accent").Bold(),
                        Text("@success").Color("@success").Bold(),
                        Text("@warning").Color("@warning").Bold(),
                        Text("@danger").Color("@danger").Bold(),
                        Text("@muted").Color("@muted")
                    ).Gap(16)
                ).Gap(8)
            )
        );

    // ── Page 2: Text & Number Inputs ─────────────────────────────────
    private static ElementBuilder BuildInputsPage(GalleryState s) =>
        PageContainer("Text & Numeric Inputs", "Single-line TextInput, multi-line TextArea with undo/redo, masked PasswordInput, and NumberInput steppers.",
            ShowcaseCard(s, "textinput", "TextInput — Standard, MaxLength, Validation Error & Disabled", "Try typing, Ctrl+A/C/V/X, and Ctrl+Z/Y undo/redo.",
                Wrap(
                    Column(
                        Text("Standard Binding").FontSize(12).Color("@muted"),
                        TextInput(s.SampleText, v => s.SampleText = v, "Type anything...").Width(240)
                    ).Gap(4),
                    Column(
                        Text($"MaxLength(16) — {s.LimitedText.Length}/16").FontSize(12).Color("@muted"),
                        TextInput(s.LimitedText, v => s.LimitedText = v, "Max 16 chars").MaxLength(16).Width(220)
                    ).Gap(4),
                    Column(
                        Text("Validation Error Badge").FontSize(12).Color("@muted"),
                        TextInput("Invalid field").Error("Email address is required").Width(230)
                    ).Gap(4),
                    Column(
                        Text("Disabled").FontSize(12).Color("@muted"),
                        TextInput("Read-only disabled").Disabled().Width(200)
                    ).Gap(4)
                ).Gap(14)
            ),
            ShowcaseCard(s, "textarea", "TextArea — Multi-Line Scrollable Editor", "Press Enter for newlines, Up/Down to move lines, Ctrl+Z/Y to undo/redo.",
                Column(
                    TextArea(s.NotesText, v => s.NotesText = v, "Write notes...", rows: 4).MaxLength(500).Width("100%"),
                    Text($"Characters: {s.NotesText.Length} / 500").FontSize(12).Color("@muted")
                ).Gap(6).Width("100%")
            ),
            ShowcaseCard(s, "passwordinput", "PasswordInput — Reveal Toggle vs. Strict Mask", "Click the eye icon to toggle password visibility.",
                Wrap(
                    Column(
                        Text("revealToggle: true").FontSize(12).Color("@muted"),
                        PasswordInput(s.Password, v => s.Password = v, "Password...", revealToggle: true).Width(230)
                    ).Gap(4),
                    Column(
                        Text("revealToggle: false").FontSize(12).Color("@muted"),
                        PasswordInput(s.StrictPassword, v => s.StrictPassword = v, "Strict masked", revealToggle: false).Width(220)
                    ).Gap(4)
                ).Gap(14)
            ),
            ShowcaseCard(s, "numberinput", "NumberInput — Integer & Decimal Steppers", "Click - / + buttons or press Up / Down arrows.",
                Wrap(
                    Column(
                        Text($"Integer (0..100, step 1): {s.IntNumber:F0}").FontSize(12).Color("@muted"),
                        NumberInput(s.IntNumber, v => s.IntNumber = v, min: 0, max: 100, step: 1).Format("F0").Width(170)
                    ).Gap(4),
                    Column(
                        Text($"Decimal (0..20, step 0.5): {s.DecimalNumber:F1}").FontSize(12).Color("@muted"),
                        NumberInput(s.DecimalNumber, v => s.DecimalNumber = v, min: 0, max: 20, step: 0.5f).Format("F1").Width(170)
                    ).Gap(4),
                    Column(
                        Text("Disabled").FontSize(12).Color("@muted"),
                        NumberInput(0, 100, 1).Value(50).Disabled().Width(150)
                    ).Gap(4)
                ).Gap(16)
            )
        );

    // ── Page 3: Selection Controls ────────────────────────────────────
    private static ElementBuilder BuildSelectionPage(GalleryState s) =>
        PageContainer("Selection Controls", "Checkbox, RadioGroup, Toggle, Slider, Select dropdown (with type-ahead), and Tabs.",
            ShowcaseCard(s, "checkbox", "Checkbox — Checked, Unchecked, Indeterminate & Disabled", "Click or press Space when focused.",
                Wrap(
                    Checkbox("Checked", s.CbChecked, v => s.CbChecked = v),
                    Checkbox("Unchecked", s.CbUnchecked, v => s.CbUnchecked = v),
                    Checkbox("Indeterminate", s.CbIndeterminate, v => s.CbIndeterminate = v).Indeterminate(s.CbIndeterminate),
                    Checkbox("Disabled").Disabled()
                ).Gap(20)
            ),
            ShowcaseCard(s, "radiogroup", "RadioGroup — Column vs. Row Direction", "Click an option or use arrow keys when focused.",
                Wrap(
                    Column(
                        Text($"Column ({s.RadioVertical})").FontSize(12).Color("@muted"),
                        RadioGroup(s.RadioVertical, v => s.RadioVertical = v,
                            [new("free", "Free Plan"), new("pro", "Pro Plan"), new("enterprise", "Enterprise")],
                            direction: "column")
                    ).Gap(6),
                    Column(
                        Text($"Row ({s.RadioHorizontal})").FontSize(12).Color("@muted"),
                        RadioGroup(s.RadioHorizontal, v => s.RadioHorizontal = v,
                            [new("sm", "Small"), new("md", "Medium"), new("lg", "Large")],
                            direction: "row")
                    ).Gap(6)
                ).Gap(32)
            ),
            ShowcaseCard(s, "toggle", "Toggle — Accent & Custom Colors", "Smoothly animated spring-like thumb interpolation.",
                Wrap(
                    Toggle("Auto-Save", s.ToggleA, v => s.ToggleA = v).Background("@accent"),
                    Toggle("Green Accent", s.ToggleB, v => s.ToggleB = v).Background("@success"),
                    Toggle("Disabled").Disabled()
                ).Gap(20)
            ),
            ShowcaseCard(s, "slider", "Slider — Fine Step vs. Coarse Step (Shift+Arrow = 10x)", "Drag thumb or use Left/Right arrows.",
                Column(
                    Row(
                        Slider(s.SliderFine, v => s.SliderFine = v, 0, 100, 1).Width(260).Background("@accent"),
                        Text($"Fine (step 1): {s.SliderFine:F0}").FontSize(13).Color("@text")
                    ).Gap(14).Align("center"),
                    Row(
                        Slider(s.SliderCoarse, v => s.SliderCoarse = v, 0, 100, 10).Width(260).Background("@purple"),
                        Text($"Coarse (step 10): {s.SliderCoarse:F0}").FontSize(13).Color("@text")
                    ).Gap(14).Align("center")
                ).Gap(10)
            ),
            ShowcaseCard(s, "select", "Select — Dropdown with Keyboard & Type-Ahead Search", "Focus and press a letter or Up/Down arrows.",
                Wrap(
                    Select(s.SelectStatus, v => s.SelectStatus = v,
                        [new("all", "All Items"), new("active", "Active"), new("done", "Completed")],
                        "Filter...").Width(200),
                    Select(s.SelectCountry, v => s.SelectCountry = v,
                        [new("br", "Brazil"), new("ca", "Canada"), new("de", "Germany"), new("jp", "Japan"), new("us", "United States")],
                        "Pick a country...").Width(220)
                ).Gap(14)
            ),
            ShowcaseCard(s, "tabs", "Tabs — Underline vs. Pill Variants", "Click tabs or press Left/Right when focused.",
                Column(
                    Tabs(s.TabUnderline, v => s.TabUnderline = v,
                        [new("overview", "Overview"), new("metrics", "Metrics"), new("settings", "Settings")],
                        variant: "underline").Width("100%"),
                    Tabs(s.TabPill, v => s.TabPill = v,
                        [new("all", "All"), new("open", "Open"), new("closed", "Closed")],
                        variant: "pill")
                ).Gap(14).Width("100%")
            )
        );

    // ── Page 4: Feedback & Dividers ───────────────────────────────────
    private static ElementBuilder BuildFeedbackPage(GalleryState s) =>
        PageContainer("Feedback & Dividers", "Determinate & indeterminate ProgressBar, animated Spinner sizes, Dividers, and ToastHub notifications.",
            ShowcaseCard(s, "progressbar", "ProgressBar — Determinate, Colored & Indeterminate", "Drag the slider below to animate the determinate bar live.",
                Column(
                    Row(
                        Slider(s.ProgressValue, v => s.ProgressValue = v, 0, 100, 1).Width(200),
                        Text($"{s.ProgressValue:F0}%").FontSize(13).Bold().Color("@accent")
                    ).Gap(12).Align("center"),
                    ProgressBar(s.ProgressValue, 100f, showLabel: true).Width(340).Background("@accent"),
                    ProgressBar(92f, 100f, showLabel: true).Width(340).Background("@success"),
                    ProgressBar(35f, 100f, showLabel: false).Width(340).Background("@warning"),
                    ProgressBar().Indeterminate().Width(340).Background("@purple")
                ).Gap(10)
            ),
            ShowcaseCard(s, "spinner", "Spinner, Divider & ToastHub", "GPU-antialiased continuous spinners, horizontal/vertical dividers, and live toast severities.",
                Column(
                    Row(
                        Spinner(18f, 2.5f).Color("@accent"),
                        Spinner(26f, 3f).Color("@purple"),
                        Spinner(36f, 4f).Color("@success"),
                        Divider(orientation: "vertical").Height(32),
                        Button("Info Toast", () => s.Toasts.Info("Informational message")).Padding(6, 12).Radius(6).Background("@surfaceAlt").Color("@text"),
                        Button("Success", () => s.Toasts.Success("Saved successfully!")).Padding(6, 12).Radius(6).Background("@success").Color("@accentText"),
                        Button("Warning", () => s.Toasts.Warning("Disk space running low")).Padding(6, 12).Radius(6).Background("@warning").Color("@accentText"),
                        Button("Error", () => s.Toasts.Error("Network connection lost")).Padding(6, 12).Radius(6).Background("@danger").Color("@accentText")
                    ).Gap(12).Align("center"),
                    Divider().Width("100%"),
                    Divider("LABELED DIVIDER").Width("100%")
                ).Gap(14).Width("100%")
            )
        );

    // ── Page 5: Layout Containers ─────────────────────────────────────
    private static ElementBuilder BuildLayoutPage(GalleryState s) =>
        PageContainer("Layout Containers", "2-pass Flexbox (Row, Column, Spacer), responsive Grid, Wrap chips, and elevated Box cards.",
            ShowcaseCard(s, "layout", "Grid (3-col), Wrap Chips & Elevated Box Cards", "Resize the window below 640px to watch Grid auto-collapse to 1 column.",
                Column(
                    Grid(3,
                        Box(Column(Text("Grid Cell 1").Bold(), Text("Auto-equal width").FontSize(12).Color("@muted")).Gap(4))
                            .Padding(14).Background("@surfaceAlt").Border(1, "@border").Radius(8),
                        Box(Column(Text("Grid Cell 2").Bold(), Text("With shadow").FontSize(12).Color("@muted")).Gap(4))
                            .Padding(14).Background("@surfaceAlt").Border(1, "@border").Radius(8).Shadow("0 6 16 @shadow"),
                        Box(Column(Text("Grid Cell 3").Bold(), Text("Responsive").FontSize(12).Color("@muted")).Gap(4))
                            .Padding(14).Background("@surfaceAlt").Border(1, "@border").Radius(8)
                    ).Gap(10).Width("100%"),
                    Wrap(
                        ForEach([".NET 11", "SkiaSharp", "Zero-Reflection", "NativeAOT", "JSONC", "Pure C#", "WPF Host", "WinForms Host", "Web Canvas"], tag =>
                            Text(tag).FontSize(12).Color("@accent").Padding(5, 11).Background("@surfaceAlt").Border(1, "@border").Radius(999))
                    ).Gap(8),
                    Row(
                        Text("Left item").Color("@text"),
                        Spacer(),
                        Text("Right item pushed by Spacer()").Color("@purple").Bold()
                    ).Width("100%").Padding(10, 14).Background("@bg").Border(1, "@border").Radius(8)
                ).Gap(14).Width("100%")
            )
        );

    // ── Page 6: Data, Media & Custom Skia ─────────────────────────────
    private static ElementBuilder BuildDataAndMediaPage(GalleryState s, string? logoPath) =>
        PageContainer("Data, Media & Custom Skia", "Virtualized sortable DataTable (ITableRowAccessor), vector Svg icons, Image, and custom ICustomSkiaWidget.",
            ShowcaseCard(s, "table", "Table + Svg + Image + Custom Sparkline Widget", "Click any column header to sort, type to filter, or click a row to select.",
                Column(
                    Row(
                        TextInput(s.TableSearch, v => s.TableSearch = v, "Filter components...").Width(240),
                        Spacer(),
                        Text($"Showing {s.FilteredRows.Count} rows • Selected ID: {s.SelectedRowId}").FontSize(12).Color("@muted")
                    ).Width("100%").Align("center"),
                    Table(
                        [
                            new TableColumn("id", "ID", Width: 56, Align: TextAlign.Right),
                            new TableColumn("component", "Component", Flex: 1),
                            new TableColumn("category", "Category", Width: 110),
                            new TableColumn("version", "Since", Width: 72),
                            new TableColumn("score", "Score", Width: 70, Align: TextAlign.Right)
                        ],
                        s.FilteredRows
                    )
                    .RowKey("id")
                    .SortBy(s.TableSortCol, s.TableSortDir)
                    .SelectedRow(s.SelectedRowId)
                    .OnSort(s.SortTable)
                    .OnRowClick(row => { if (row is GalleryTableRow r) { s.SelectedRowId = r.Id.ToString(); s.Toasts.Info($"Selected {r.Component}"); } })
                    .Width("100%").Height(230).Background("@bg").Border(1, "@border").Radius(8),
                    Row(
                        Column(
                            Text("Vector Svg Icons").FontSize(12).Color("@muted"),
                            Row(
                                Svg("M12 2L15 8L22 9L17 14L18 21L12 18L6 21L7 14L2 9L9 8Z", "0 0 24 24").Size(26, 26).Color("@warning"),
                                Svg("M13 2L3 14H12L11 22L21 10H12L13 2Z", "0 0 24 24").Size(26, 26).Color("@accent"),
                                Svg("M12 21.35L10.55 20.03C5.4 15.36 2 12.28 2 8.5C2 5.42 4.42 3 7.5 3C9.24 3 10.91 3.81 12 5.09C13.09 3.81 14.76 3 16.5 3C19.58 3 22 5.42 22 8.5C22 12.28 18.6 15.36 13.45 20.04L12 21.35Z", "0 0 24 24").Size(26, 26).Color("@danger")
                            ).Gap(12)
                        ).Gap(6),
                        When(!string.IsNullOrEmpty(logoPath), () =>
                            Column(
                                Text("Image Widget").FontSize(12).Color("@muted"),
                                Image(logoPath!, "contain").Size(40, 40).Radius(8)
                            ).Gap(6)),
                        Column(
                            Text("Custom Skia Widget (Sparkline)").FontSize(12).Color("@muted"),
                            Component("Sparkline").Width(180).Height(42)
                        ).Gap(6)
                    ).Gap(28).Align("center")
                ).Gap(12).Width("100%")
            )
        );

    // ── Page 7: Dialogs, Native Pickers & ElementRef Code-Behind ─────
    private static ElementBuilder BuildDialogsAndCodeBehindPage(UiSession session, GalleryState s) =>
        PageContainer("Dialogs, Native Pickers & Code-Behind", "Test awaitable modal dialogs, real Windows/macOS/Linux file pickers, and live ElementRef mutations.",
            ShowcaseCard(s, "dialogs", "UiDialogService + NativeFileDialogs + ElementRef Playground", "All mutations below run directly through session[\"playgroundTarget\"] and survive state updates.",
                Column(
                    Text("1. Awaitable Modal Dialogs (session.Dialogs)").FontSize(13).Bold().Color("@accent"),
                    Wrap(
                        Button("ConfirmAsync", async () =>
                        {
                            var ok = await session.Dialogs.ConfirmAsync("Delete Demo Item?", "This modal was opened with 1 line of async C#.", isDanger: true);
                            s.LastDialogResult = $"ConfirmAsync returned: {ok}";
                        }).Padding(8, 14).Radius(6).Background("@accent").Color("@accentText").Bold(),
                        Button("PromptAsync", async () =>
                        {
                            var name = await session.Dialogs.PromptAsync("Rename View", "Type a new name and press Enter:", defaultValue: "MainView");
                            s.LastDialogResult = name is null ? "PromptAsync cancelled." : $"PromptAsync returned: \"{name}\"";
                        }).Padding(8, 14).Radius(6).Background("@purple").Color("@accentText").Bold(),
                        Button("AlertAsync", async () =>
                        {
                            await session.Dialogs.AlertAsync("JsonSharp v2.0", "All dialogs render on the GPU with focus trapping and Escape dismissal.");
                            s.LastDialogResult = "AlertAsync dismissed.";
                        }).Padding(8, 14).Radius(6).Background("@surfaceAlt").Color("@text")
                    ).Gap(10),

                    Text("2. Native OS File & Folder Pickers (session.NativeDialogs)").FontSize(13).Bold().Color("@accent"),
                    Wrap(
                        Button("Open File...", async () =>
                        {
                            var path = await session.NativeDialogs!.OpenFileAsync(new FileDialogOptions("Open JsonSharp File", Filters: [new FileFilter("JSON / JsonSharp", "jui.json", "json")]));
                            s.LastDialogResult = path is null ? "OpenFile cancelled." : $"Opened: {path}";
                        }).Padding(8, 14).Radius(6).Background("@surfaceAlt").Color("@text"),
                        Button("Save File...", async () =>
                        {
                            var path = await session.NativeDialogs!.SaveFileAsync(new FileDialogOptions("Save View", DefaultFileName: "view.jui.json"));
                            s.LastDialogResult = path is null ? "SaveFile cancelled." : $"Save target: {path}";
                        }).Padding(8, 14).Radius(6).Background("@surfaceAlt").Color("@text"),
                        Button("Pick Folder...", async () =>
                        {
                            var dir = await session.NativeDialogs!.PickFolderAsync(new FileDialogOptions("Choose Project Folder"));
                            s.LastDialogResult = dir is null ? "PickFolder cancelled." : $"Folder: {dir}";
                        }).Padding(8, 14).Radius(6).Background("@surfaceAlt").Color("@text")
                    ).Gap(10),

                    Box(Text(s.LastDialogResult).FontSize(13).Color("@text")).Width("100%").Padding(10, 14).Background("@bg").Border(1, "@border").Radius(8),

                    Divider("Live ElementRef Code-Behind Playground").Width("100%"),
                    Button("Target Button (id: playgroundTarget)", () => s.Toasts.Info("You clicked playgroundTarget!"))
                        .Id("playgroundTarget").Padding(10, 18).Radius(8).Background("@surfaceAlt").Color("@text"),
                    Wrap(
                        Button("Set Green + Label", () =>
                        {
                            var el = session["playgroundTarget"];
                            el.Label = "Mutated via ElementRef!";
                            el.Background = "#22C55E";
                            el.Color = "#11111B";
                        }).Padding(6, 12).Radius(6).Background("@success").Color("@accentText"),
                        Button("Toggle Visible", () =>
                        {
                            s.PlaygroundVisible = !s.PlaygroundVisible;
                            session["playgroundTarget"].IsVisible = s.PlaygroundVisible;
                        }).Padding(6, 12).Radius(6).Background("@warning").Color("@accentText"),
                        Button("ClearOverrides()", () =>
                        {
                            s.PlaygroundVisible = true;
                            session["playgroundTarget"].ClearOverrides();
                        }).Padding(6, 12).Radius(6).Background("@surfaceAlt").Color("@text"),
                        Button("Inject C# Children", () =>
                        {
                            session["dynamicSlot"].SetChildren(
                                Text("Injected live via session[\"dynamicSlot\"].SetChildren(...)!").Color("@success").Bold()
                            );
                        }).Padding(6, 12).Radius(6).Background("@purple").Color("@accentText")
                    ).Gap(8),
                    Row(Text("(Empty container id: dynamicSlot)").FontSize(12).Color("@muted"))
                        .Id("dynamicSlot").Width("100%").Padding(10, 14).Background("@bg").Border(1, "@border").Radius(8)
                ).Gap(12).Width("100%")
            )
        );

    // ── Shared Layout Chrome Helpers ──────────────────────────────────

    private static ElementBuilder PageContainer(string title, string subtitle, params ElementBuilder[] cards) =>
        ScrollView(
            Column(
                Column(
                    Text(title).FontSize(26).Bold().Color("@text"),
                    Text(subtitle).FontSize(13.5f).Color("@subtext")
                ).Gap(4),
                Fragment(cards)
            ).Width("100%").Padding(24).Gap(18)
        ).Fill();

    private static ElementBuilder ShowcaseCard(GalleryState s, string snippetId, string title, string desc, ElementBuilder preview)
    {
        var isSelected = string.Equals(s.SelectedSnippetId, snippetId, StringComparison.OrdinalIgnoreCase);
        return Column(
            Row(
                Column(
                    Text(title).FontSize(16).Bold().Color("@text"),
                    Text(desc).FontSize(12.5f).Color("@muted")
                ).Flex(1).Gap(2),
                Row(
                    SmallCopyBtn("Copy JSON", () => s.CopySnippet(snippetId, "json")),
                    SmallCopyBtn("Copy C#", () => s.CopySnippet(snippetId, "csharp")),
                    SmallCopyBtn("Copy Code-Behind", () => s.CopySnippet(snippetId, "codebehind")),
                    Button("View", () => s.InspectSnippet(snippetId))
                        .Padding(5, 10).Radius(6).FontSize(11.5f)
                        .Background(isSelected ? "@accent" : "@surfaceAlt")
                        .Color(isSelected ? "@accentText" : "@text")
                ).Gap(6)
            ).Width("100%").Align("center").Gap(10),
            Divider().Width("100%"),
            preview
        )
        .Width("100%").Padding(18).Gap(12)
        .Background("@surface")
        .Border(isSelected ? 1.5f : 1f, isSelected ? "@accent" : "@border")
        .Radius(12);
    }

    private static ElementBuilder SmallCopyBtn(string label, Action onClick) =>
        Button(label, onClick)
            .Padding(5, 9).Radius(6).FontSize(11.5f)
            .Background("@surfaceAlt").Color("@text");

    private static ElementBuilder NavItem(string label, string route, string defaultSnippet, GalleryState s, Func<UiSession?> getSession)
    {
        var active = string.Equals(getSession()?.Router.CurrentPath, route, StringComparison.OrdinalIgnoreCase);
        return Button(label, () =>
        {
            s.SelectedSnippetId = defaultSnippet;
            getSession()?.Router.Navigate(route);
        })
        .Width("100%").Padding(9, 12).Radius(8).FontSize(13)
        .Background(active ? "@accent" : "transparent")
        .Color(active ? "@accentText" : "@text");
    }
}
