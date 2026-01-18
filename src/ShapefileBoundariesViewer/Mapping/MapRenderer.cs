using Mapsui;
using Mapsui.Layers;
using Mapsui.Nts.Extensions;
using Mapsui.Providers;
using Mapsui.Styles;
using Mapsui.UI.WPF;
using NetTopologySuite.Geometries;
using ShapefileBoundariesViewer.Models;
using ShapefileBoundariesViewer.Services;

namespace ShapefileBoundariesViewer.Mapping;

public sealed class MapRenderer
{
    private readonly FeatureRepository _repository;
    private MemoryLayer? _highlightLayer;
    private RepositoryProvider? _provider;

    public MapRenderer(FeatureRepository repository)
    {
        _repository = repository;
    }

    public void Initialize(MapControl mapControl)
    {
        var map = new Map();
        _provider = new RepositoryProvider(_repository);
        var layer = new MemoryLayer
        {
            Name = "Boundaries",
            DataSource = _provider,
            Style = CreateDefaultTheme(),
        };

        _highlightLayer = new MemoryLayer
        {
            Name = "Highlight",
            DataSource = new MemoryProvider(Array.Empty<IFeature>()),
            Style = CreateHighlightStyle(),
        };

        map.Layers.Add(layer);
        map.Layers.Add(_highlightLayer);
        mapControl.Map = map;
        mapControl.Refresh();
    }

    public void UpdateData()
    {
        _provider?.Reload();
    }

    public void HighlightFeature(FeatureRecord? record)
    {
        if (_highlightLayer == null)
        {
            return;
        }

        if (record is null)
        {
            _highlightLayer.DataSource = new MemoryProvider(Array.Empty<IFeature>());
        }
        else
        {
            var feature = new Mapsui.Features.Feature
            {
                Geometry = record.Geometry.ToMapsui(),
            };
            _highlightLayer.DataSource = new MemoryProvider(new[] { feature });
        }
    }

    public void ZoomToExtent(MapControl mapControl, Envelope extent)
    {
        var rect = new MRect(extent.MinX, extent.MinY, extent.MaxX, extent.MaxY);
        mapControl.Map?.Navigator.NavigateTo(rect, mapControl.Map?.Viewport?.Resolution ?? 1, 0);
    }

    public void ZoomToFeature(MapControl mapControl, FeatureRecord record)
    {
        var env = record.Geometry.EnvelopeInternal;
        var rect = new MRect(env.MinX, env.MinY, env.MaxX, env.MaxY);
        mapControl.Map?.Navigator.NavigateTo(rect, mapControl.Map?.Viewport?.Resolution ?? 1, 0);
    }

    private static IStyle CreateDefaultTheme()
    {
        return new VectorStyle
        {
            Fill = new Brush(new Color(64, 21, 140, 217)),
            Outline = new Pen(new Color(255, 21, 140, 217), 1.2f),
        };
    }

    private static IStyle CreateHighlightStyle()
    {
        return new VectorStyle
        {
            Fill = new Brush(new Color(96, 255, 140, 0)),
            Outline = new Pen(new Color(255, 255, 140, 0), 3f),
        };
    }

    private sealed class RepositoryProvider : IProvider
    {
        private readonly FeatureRepository _repository;

        public RepositoryProvider(FeatureRepository repository)
        {
            _repository = repository;
        }

        public string? CRS => "EPSG:3857";

        public MRect? GetExtent()
        {
            var all = _repository.GetAll();
            if (all.Count == 0)
            {
                return null;
            }

            var env = new Envelope();
            foreach (var record in all)
            {
                env.ExpandToInclude(record.Geometry.EnvelopeInternal);
            }

            return new MRect(env.MinX, env.MinY, env.MaxX, env.MaxY);
        }

        public async Task<IEnumerable<IFeature>> GetFeaturesAsync(FetchInfo fetchInfo)
        {
            return await Task.Run(() =>
            {
                var envelope = new Envelope(fetchInfo.Extent.MinX, fetchInfo.Extent.MaxX, fetchInfo.Extent.MinY, fetchInfo.Extent.MaxY);
                var records = _repository.QueryByEnvelope(envelope);
                var simplified = Simplify(records, fetchInfo.Resolution);
                return simplified.Select(record =>
                {
                    var feature = new Mapsui.Features.Feature
                    {
                        Geometry = record.Geometry.ToMapsui(),
                    };
                    feature["RecordIndex"] = record.Index;
                    return feature;
                }).ToList();
            });
        }

        public void Reload()
        {
        }

        private static IEnumerable<FeatureRecord> Simplify(IEnumerable<FeatureRecord> records, double resolution)
        {
            var tolerance = resolution * 2;
            if (tolerance <= 0)
            {
                return records;
            }

            return records.Select(record =>
            {
                if (record.Geometry is Geometry geometry)
                {
                    var simplified = NetTopologySuite.Simplify.TopologyPreservingSimplifier.Simplify(geometry, tolerance);
                    return new FeatureRecord(record.Index, simplified, record.Attributes);
                }

                return record;
            }).ToList();
        }
    }
}
