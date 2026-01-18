namespace ShapefileBoundariesViewer.Models;

public sealed class FeatureListItem
{
    public FeatureListItem(FeatureRecord record)
    {
        Record = record;
    }

    public FeatureRecord Record { get; }
    public int Index => Record.Index;
    public string Name => Record.Name;
    public string Identifier => Record.Identifier;
    public string GeometryType => Record.GeometryType;
}
