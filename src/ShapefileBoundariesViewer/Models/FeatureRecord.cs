using NetTopologySuite.Geometries;

namespace ShapefileBoundariesViewer.Models;

public sealed class FeatureRecord
{
    public FeatureRecord(int index, Geometry geometry, IReadOnlyDictionary<string, object?> attributes)
    {
        Index = index;
        Geometry = geometry;
        Attributes = attributes;
    }

    public int Index { get; }
    public Geometry Geometry { get; }
    public IReadOnlyDictionary<string, object?> Attributes { get; }

    public string GeometryType => Geometry.GeometryType;

    public string Name => TryGetAttribute("name") ?? TryGetAttribute("שם") ?? string.Empty;

    public string Identifier => TryGetAttribute("id") ?? TryGetAttribute("מספר") ?? string.Empty;

    public string DisplayLabel => string.IsNullOrWhiteSpace(Name) ? Identifier : Name;

    private string? TryGetAttribute(string key)
    {
        if (!Attributes.TryGetValue(key, out var value) || value is null)
        {
            return null;
        }

        return value.ToString();
    }
}
