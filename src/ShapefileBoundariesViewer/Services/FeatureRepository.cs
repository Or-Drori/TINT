using NetTopologySuite.Geometries;
using NetTopologySuite.Index.Strtree;
using ShapefileBoundariesViewer.Models;

namespace ShapefileBoundariesViewer.Services;

public sealed class FeatureRepository
{
    private readonly List<FeatureRecord> _records = new();
    private readonly STRtree<FeatureRecord> _spatialIndex = new();
    private readonly Dictionary<int, FeatureRecord> _lookup = new();

    public void Load(IEnumerable<FeatureRecord> records)
    {
        _records.Clear();
        _spatialIndex.Clear();
        _lookup.Clear();

        foreach (var record in records)
        {
            _records.Add(record);
            _spatialIndex.Insert(record.Geometry.EnvelopeInternal, record);
            _lookup[record.Index] = record;
        }
    }

    public IReadOnlyList<FeatureRecord> GetAll() => _records;

    public FeatureRecord? GetByIndex(int index)
    {
        return _lookup.TryGetValue(index, out var record) ? record : null;
    }

    public IReadOnlyList<FeatureRecord> Query(string searchText, string? geometryType)
    {
        var query = _records.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var token = searchText.Trim();
            query = query.Where(record => record.Attributes.Values.Any(value =>
                value?.ToString()?.Contains(token, StringComparison.OrdinalIgnoreCase) == true));
        }

        if (!string.IsNullOrWhiteSpace(geometryType) && !string.Equals(geometryType, "הכל", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(record => string.Equals(record.GeometryType, geometryType, StringComparison.OrdinalIgnoreCase));
        }

        return query.ToList();
    }

    public IReadOnlyList<FeatureRecord> QueryByEnvelope(Envelope envelope)
    {
        return _spatialIndex.Query(envelope);
    }
}
