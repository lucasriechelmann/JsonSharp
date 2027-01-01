using System.Runtime.Serialization;
using Microsoft.VisualStudio.Extensibility.UI;

namespace JsonSharp.VisualStudio;

[DataContract]
internal sealed class ToolboxWidgetItem : NotifyPropertyChangedObject
{
    public ToolboxWidgetItem(string name, string glyph, string category, string description, Func<CancellationToken, Task> onInsert)
    {
        Name = name;
        Glyph = glyph;
        Category = category;
        Description = description;
        InsertCommand = new AsyncCommand((_, ct) => onInsert(ct));
    }

    [DataMember]
    public string Name { get; }

    [DataMember]
    public string Glyph { get; }

    [DataMember]
    public string Category { get; }

    [DataMember]
    public string Description { get; }

    [DataMember]
    public AsyncCommand InsertCommand { get; }
}

[DataContract]
internal sealed class CanvasHitTargetItem : NotifyPropertyChangedObject
{
    private bool _isSelected;

    public CanvasHitTargetItem(
        string nodeId,
        double x,
        double y,
        double width,
        double height,
        string tooltipLabel,
        bool isSelected,
        Func<CancellationToken, Task> onSelect)
    {
        NodeId = nodeId;
        X = x;
        Y = y;
        Width = width;
        Height = height;
        TooltipLabel = tooltipLabel;
        _isSelected = isSelected;
        SelectCommand = new AsyncCommand((_, ct) => onSelect(ct));
    }

    [DataMember]
    public string NodeId { get; }

    [DataMember]
    public double X { get; }

    [DataMember]
    public double Y { get; }

    [DataMember]
    public double Width { get; }

    [DataMember]
    public double Height { get; }

    [DataMember]
    public string TooltipLabel { get; }

    [DataMember]
    public bool IsSelected { get => _isSelected; set => SetProperty(ref _isSelected, value); }

    [DataMember]
    public AsyncCommand SelectCommand { get; }
}

[DataContract]
internal sealed class OutlineNodeItem : NotifyPropertyChangedObject
{
    private bool _isSelected;

    public OutlineNodeItem(
        string nodeId,
        string displayText,
        string metaText,
        bool isSelected,
        Func<CancellationToken, Task> onSelect)
    {
        NodeId = nodeId;
        DisplayText = displayText;
        MetaText = metaText;
        _isSelected = isSelected;
        SelectCommand = new AsyncCommand((_, ct) => onSelect(ct));
    }

    [DataMember]
    public string NodeId { get; }

    [DataMember]
    public string DisplayText { get; }

    [DataMember]
    public string MetaText { get; }

    [DataMember]
    public bool IsSelected { get => _isSelected; set => SetProperty(ref _isSelected, value); }

    [DataMember]
    public AsyncCommand SelectCommand { get; }
}

[DataContract]
internal sealed class ColorSwatchItem : NotifyPropertyChangedObject
{
    public ColorSwatchItem(string value, string previewHex, string tooltipText, Func<CancellationToken, Task> onPick)
    {
        Value = value;
        PreviewHex = previewHex;
        TooltipText = tooltipText;
        PickCommand = new AsyncCommand((_, ct) => onPick(ct));
    }

    [DataMember]
    public string Value { get; }

    [DataMember]
    public string PreviewHex { get; }

    [DataMember]
    public string TooltipText { get; }

    [DataMember]
    public AsyncCommand PickCommand { get; }
}

[DataContract]
internal sealed class ClassChipItem : NotifyPropertyChangedObject
{
    private bool _isChecked;

    public ClassChipItem(string name, bool isChecked, Func<CancellationToken, Task> onToggle)
    {
        Name = name;
        _isChecked = isChecked;
        ToggleCommand = new AsyncCommand((_, ct) => onToggle(ct));
    }

    [DataMember]
    public string Name { get; }

    [DataMember]
    public bool IsChecked { get => _isChecked; set => SetProperty(ref _isChecked, value); }

    [DataMember]
    public AsyncCommand ToggleCommand { get; }
}
