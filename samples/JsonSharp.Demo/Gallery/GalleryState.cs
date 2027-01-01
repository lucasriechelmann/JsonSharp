using System.ComponentModel;
using System.Runtime.CompilerServices;
using JsonSharp.Core;
using JsonSharp.Core.Markup;
using JsonSharp.Core.State;

namespace JsonSharp.Demo.Gallery;

public sealed record GalleryTableRow(int Id, string Component, string Category, string Version, int Score) : ITableRowAccessor
{
    public object? GetCellValue(string columnKey) => columnKey.ToLowerInvariant() switch
    {
        "id" => Id,
        "component" => Component,
        "category" => Category,
        "version" => Version,
        "score" => Score,
        _ => null
    };
}

public sealed class GalleryState : INotifyPropertyChanged, IThemeAwareState, IToastAwareState
{
    private bool _isDark = true;
    private string _themePreset = "catppuccin";
    private string _activeCodeTab = "json";
    private string _selectedSnippetId = "button";
    private bool _showCodePanel = true;

    // Interactive widget demo states
    private int _clickCount;
    private bool _isAsyncBusy;
    private string _sampleText = "Hello JsonSharp!";
    private string _limitedText = "Max 16 chars";
    private string _notesText = "Line 1: Multi-line TextArea\nLine 2: Supports Enter & Ctrl+Z / Ctrl+Y undo\nLine 3: Scrollable when content overflows!";
    private string _password = "SuperSecret123!";
    private string _strictPassword = "HiddenOnly";
    private float _intNumber = 12f;
    private float _decimalNumber = 4.5f;
    private bool _cbChecked = true;
    private bool _cbUnchecked;
    private bool _cbIndeterminate = true;
    private string _radioVertical = "pro";
    private string _radioHorizontal = "md";
    private bool _toggleA = true;
    private bool _toggleB;
    private float _sliderFine = 64f;
    private float _sliderCoarse = 40f;
    private string _selectStatus = "active";
    private string _selectCountry = "";
    private string _tabUnderline = "overview";
    private string _tabPill = "all";
    private float _progressValue = 68f;
    private string _tableSearch = "";
    private string _tableSortCol = "id";
    private string _tableSortDir = "asc";
    private string _selectedRowId = "1";
    private string _lastDialogResult = "Click any dialog or file picker button to test.";
    private bool _playgroundVisible = true;

    private readonly List<GalleryTableRow> _allRows =
    [
        new(1, "Column / Row / Grid", "Layout", "v1.0", 98),
        new(2, "Button / Text", "Controls", "v1.0", 99),
        new(3, "TextArea / PasswordInput", "Inputs", "v1.2", 95),
        new(4, "NumberInput / Checkbox", "Inputs", "v1.2", 94),
        new(5, "RadioGroup / Tabs", "Selection", "v1.2", 96),
        new(6, "ProgressBar / Spinner", "Feedback", "v1.2", 97),
        new(7, "Table / VirtualList", "Data", "v1.0", 99),
        new(8, "UiRouter / Dialogs", "Navigation", "v1.3", 98),
        new(9, "WPF / WinForms / Web", "Hosts", "v2.0", 100)
    ];

    public ToastHub Toasts { get; } = new();
    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, [CallerMemberName] string? prop = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
    }

    public bool IsDark { get => _isDark; set => Set(ref _isDark, value); }
    public string ActiveTheme => IsDark ? "dark" : "light";
    public string ThemePreset { get => _themePreset; set => Set(ref _themePreset, value); }
    public string ActiveCodeTab { get => _activeCodeTab; set => Set(ref _activeCodeTab, value); }
    public string SelectedSnippetId { get => _selectedSnippetId; set => Set(ref _selectedSnippetId, value); }
    public bool ShowCodePanel { get => _showCodePanel; set => Set(ref _showCodePanel, value); }

    public int ClickCount { get => _clickCount; set => Set(ref _clickCount, value); }
    public bool IsAsyncBusy { get => _isAsyncBusy; set => Set(ref _isAsyncBusy, value); }
    public string SampleText { get => _sampleText; set => Set(ref _sampleText, value); }
    public string LimitedText { get => _limitedText; set => Set(ref _limitedText, value); }
    public string NotesText { get => _notesText; set => Set(ref _notesText, value); }
    public string Password { get => _password; set => Set(ref _password, value); }
    public string StrictPassword { get => _strictPassword; set => Set(ref _strictPassword, value); }
    public float IntNumber { get => _intNumber; set => Set(ref _intNumber, value); }
    public float DecimalNumber { get => _decimalNumber; set => Set(ref _decimalNumber, value); }
    public bool CbChecked { get => _cbChecked; set => Set(ref _cbChecked, value); }
    public bool CbUnchecked { get => _cbUnchecked; set => Set(ref _cbUnchecked, value); }
    public bool CbIndeterminate { get => _cbIndeterminate; set => Set(ref _cbIndeterminate, value); }
    public string RadioVertical { get => _radioVertical; set => Set(ref _radioVertical, value); }
    public string RadioHorizontal { get => _radioHorizontal; set => Set(ref _radioHorizontal, value); }
    public bool ToggleA { get => _toggleA; set => Set(ref _toggleA, value); }
    public bool ToggleB { get => _toggleB; set => Set(ref _toggleB, value); }
    public float SliderFine { get => _sliderFine; set => Set(ref _sliderFine, value); }
    public float SliderCoarse { get => _sliderCoarse; set => Set(ref _sliderCoarse, value); }
    public string SelectStatus { get => _selectStatus; set => Set(ref _selectStatus, value); }
    public string SelectCountry { get => _selectCountry; set => Set(ref _selectCountry, value); }
    public string TabUnderline { get => _tabUnderline; set => Set(ref _tabUnderline, value); }
    public string TabPill { get => _tabPill; set => Set(ref _tabPill, value); }
    public float ProgressValue { get => _progressValue; set => Set(ref _progressValue, value); }
    public string TableSearch { get => _tableSearch; set => Set(ref _tableSearch, value); }
    public string TableSortCol { get => _tableSortCol; set => Set(ref _tableSortCol, value); }
    public string TableSortDir { get => _tableSortDir; set => Set(ref _tableSortDir, value); }
    public string SelectedRowId { get => _selectedRowId; set => Set(ref _selectedRowId, value); }
    public string LastDialogResult { get => _lastDialogResult; set => Set(ref _lastDialogResult, value); }
    public bool PlaygroundVisible { get => _playgroundVisible; set => Set(ref _playgroundVisible, value); }

    public IReadOnlyList<object?> FilteredRows
    {
        get
        {
            IEnumerable<GalleryTableRow> q = _allRows;
            if (!string.IsNullOrWhiteSpace(_tableSearch))
            {
                var term = _tableSearch.Trim();
                q = q.Where(r =>
                    r.Component.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    r.Category.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    r.Version.Contains(term, StringComparison.OrdinalIgnoreCase));
            }
            var desc = string.Equals(_tableSortDir, "desc", StringComparison.OrdinalIgnoreCase);
            q = _tableSortCol.ToLowerInvariant() switch
            {
                "component" => desc ? q.OrderByDescending(r => r.Component) : q.OrderBy(r => r.Component),
                "category" => desc ? q.OrderByDescending(r => r.Category) : q.OrderBy(r => r.Category),
                "version" => desc ? q.OrderByDescending(r => r.Version) : q.OrderBy(r => r.Version),
                "score" => desc ? q.OrderByDescending(r => r.Score) : q.OrderBy(r => r.Score),
                _ => desc ? q.OrderByDescending(r => r.Id) : q.OrderBy(r => r.Id)
            };
            return q.Cast<object?>().ToList();
        }
    }

    public void SortTable(string col)
    {
        if (string.Equals(_tableSortCol, col, StringComparison.OrdinalIgnoreCase))
            TableSortDir = _tableSortDir == "asc" ? "desc" : "asc";
        else
        {
            TableSortCol = col;
            TableSortDir = "asc";
        }
    }

    public async Task SimulateAsyncWork()
    {
        IsAsyncBusy = true;
        await Task.Delay(900);
        ClickCount++;
        IsAsyncBusy = false;
        Toasts.Success("Async Task completed without blocking UI!");
    }

    public void CopySnippet(string snippetId, string tab)
    {
        SelectedSnippetId = snippetId;
        ActiveCodeTab = tab;
        ShowCodePanel = true;
        var entry = ComponentCatalog.Get(snippetId);
        var code = tab switch
        {
            "csharp" => entry.CSharpFluent,
            "codebehind" => entry.CodeBehind,
            _ => entry.Json
        };
        var label = tab switch
        {
            "csharp" => "C# Fluent",
            "codebehind" => "Code-Behind",
            _ => "JSON"
        };
        if (SystemClipboard.SetText(code))
            Toasts.Success($"Copied {entry.Title} ({label}) to clipboard!");
        else
            Toasts.Info($"Opened {entry.Title} ({label}) in Code Inspector.");
    }

    public void InspectSnippet(string snippetId)
    {
        SelectedSnippetId = snippetId;
        ShowCodePanel = true;
    }
}
