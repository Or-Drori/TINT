using System.Globalization;
using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Utilities;
using NetTopologySuite.IO;
using ProjNet.CoordinateSystems;
using ProjNet.CoordinateSystems.Transformations;
using ProjNet.IO.CoordinateSystems;
using ShapefileBoundariesViewer.Models;

namespace ShapefileBoundariesViewer.Services;

public sealed class ShapefileLoader
{
    public async Task<ShapefileLoadResult> LoadAsync(
        ShapefileLoadRequest request,
        IProgress<LoadProgress>? progress,
        CancellationToken cancellationToken)
    {
        var resolved = ResolveShapefile(request.Path);
        ValidateSidecarFiles(resolved);

        progress?.Report(new LoadProgress("קורא קובץ הפרויקט", 0));
        var projectionInfo = ReadProjection(resolved.PrjPath);

        return await Task.Run(() =>
        {
            var geometryFactory = GeometryFactory.Default;
            var reader = new ShapefileDataReader(resolved.ShpPath, geometryFactory);
            var attributes = reader.DbaseHeader;
            var records = new List<FeatureRecord>();

            var transformer = CreateTransformer(projectionInfo);
            var geometryTransformer = new CoordinateTransformGeometryTransformer(transformer);
            var index = 0;

            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();

                var geometry = reader.Geometry;
                if (geometry is null)
                {
                    continue;
                }

                var transformed = geometryTransformer.Transform(geometry);
                var attributeValues = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < attributes.NumFields; i++)
                {
                    var field = attributes.Fields[i];
                    var value = reader.GetValue(i + 1);
                    attributeValues[field.Name] = value is DBNull ? null : value;
                }

                records.Add(new FeatureRecord(index + 1, transformed, attributeValues));
                index++;

                if (index % 250 == 0)
                {
                    progress?.Report(new LoadProgress(string.Format(CultureInfo.InvariantCulture, "נטענו {0} ישויות", index), null));
                }
            }

            return new ShapefileLoadResult(records, projectionInfo);
        }, cancellationToken);
    }

    public ShapefileResolution ResolveShapefile(string path)
    {
        if (File.Exists(path))
        {
            var extension = Path.GetExtension(path);
            if (!string.Equals(extension, ".shp", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("יש לבחור קובץ .shp או תיקייה עם קובצי Shapefile.");
            }

            var baseName = Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, Path.GetFileNameWithoutExtension(path));
            return new ShapefileResolution(baseName + ".shp", baseName + ".shx", baseName + ".dbf", baseName + ".prj");
        }

        if (Directory.Exists(path))
        {
            var shpFile = Directory.EnumerateFiles(path, "*.shp").FirstOrDefault();
            if (shpFile is null)
            {
                throw new InvalidOperationException("לא נמצא קובץ .shp בתיקייה שנבחרה.");
            }

            var baseName = Path.Combine(Path.GetDirectoryName(shpFile) ?? string.Empty, Path.GetFileNameWithoutExtension(shpFile));
            return new ShapefileResolution(baseName + ".shp", baseName + ".shx", baseName + ".dbf", baseName + ".prj");
        }

        throw new InvalidOperationException("הנתיב שנבחר אינו חוקי.");
    }

    private static void ValidateSidecarFiles(ShapefileResolution resolution)
    {
        if (!File.Exists(resolution.ShpPath))
        {
            throw new FileNotFoundException("קובץ .shp לא נמצא.", resolution.ShpPath);
        }

        if (!File.Exists(resolution.ShxPath) || !File.Exists(resolution.DbfPath))
        {
            throw new InvalidOperationException("חסרים קובצי .shx או .dbf הנדרשים לטעינת ה-Shapefile.");
        }
    }

    private static ProjectionInfo ReadProjection(string prjPath)
    {
        if (!File.Exists(prjPath))
        {
            return ProjectionInfo.CreateDefault();
        }

        var wkt = File.ReadAllText(prjPath);
        return ProjectionInfo.FromWkt(wkt);
    }

    private static MathTransform CreateTransformer(ProjectionInfo projectionInfo)
    {
        var csFactory = new CoordinateSystemFactory();
        var ctFactory = new CoordinateTransformationFactory();
        CoordinateSystem? source = null;

        if (!string.IsNullOrWhiteSpace(projectionInfo.Wkt))
        {
            try
            {
                var reader = new CoordinateSystemWktReader();
                source = reader.Read(projectionInfo.Wkt) as CoordinateSystem;
            }
            catch
            {
                source = GeographicCoordinateSystem.WGS84;
            }
        }

        source ??= GeographicCoordinateSystem.WGS84;
        var target = ProjectedCoordinateSystem.WebMercator;
        var transform = ctFactory.CreateFromCoordinateSystems(source, target);
        return transform.MathTransform;
    }

    private sealed class CoordinateTransformGeometryTransformer : GeometryTransformer
    {
        private readonly MathTransform _transform;

        public CoordinateTransformGeometryTransformer(MathTransform transform)
        {
            _transform = transform;
        }

        public Geometry Transform(Geometry geometry)
        {
            return Transform(geometry, geometry.Factory);
        }

        protected override CoordinateSequence TransformCoordinates(CoordinateSequence coords, Geometry parent)
        {
            var factory = parent.Factory.CoordinateSequenceFactory;
            var sequence = factory.Create(coords.Count, coords.Ordinates);
            var ordinates = new double[2];

            for (var i = 0; i < coords.Count; i++)
            {
                ordinates[0] = coords.GetX(i);
                ordinates[1] = coords.GetY(i);
                var transformed = _transform.Transform(ordinates);
                sequence.SetX(i, transformed[0]);
                sequence.SetY(i, transformed[1]);
            }

            return sequence;
        }
    }
}

public sealed record ShapefileLoadRequest(string Path);

public sealed record LoadProgress(string Message, double? Percentage);

public sealed record ShapefileResolution(string ShpPath, string ShxPath, string DbfPath, string PrjPath);

public sealed record ProjectionInfo(string? Wkt, bool IsAssumedWgs84)
{
    public static ProjectionInfo CreateDefault() => new(null, true);

    public static ProjectionInfo FromWkt(string wkt) => new(wkt, false);
}

public sealed record ShapefileLoadResult(IReadOnlyList<FeatureRecord> Features, ProjectionInfo Projection);
