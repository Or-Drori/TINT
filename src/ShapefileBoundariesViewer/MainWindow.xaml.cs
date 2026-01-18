using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Mapsui.UI.WPF;
using Microsoft.Win32;
using ShapefileBoundariesViewer.Mapping;
using ShapefileBoundariesViewer.Models;
using ShapefileBoundariesViewer.Services;

namespace ShapefileBoundariesViewer;

public partial class MainWindow : Window
{
    private readonly ShapefileLoader _loader = new();
    private readonly FeatureRepository _repository = new();
    private readonly MapRenderer _renderer;
    private readonly SettingsService _settingsService = new();
    private readonly ObservableCollection<FeatureListItem> _featureItems = new();
    private CancellationTokenSource? _loadCts;
    private string? _currentPath;

    public MainWindow()
    {
        InitializeComponent();
        _renderer = new MapRenderer(_repository);
        MapControl.Info += OnMapInfo;
        FeaturesGrid.ItemsSource = _featureItems;
        PopulateDrives();
        LoadSettings();
        GeometryTypeFilter.ItemsSource = new[] { "הכל" };
        GeometryTypeFilter.SelectedIndex = 0;
        _renderer.Initialize(MapControl);
    }

    private void PopulateDrives()
    {
        DrivePicker.Items.Clear();
        foreach (var drive in DriveInfo.GetDrives())
        {
            DrivePicker.Items.Add(drive.Name);
        }
    }

    private void LoadSettings()
    {
        var settings = _settingsService.Load();
        if (!string.IsNullOrWhiteSpace(settings.LastOpenedPath))
        {
            _currentPath = settings.LastOpenedPath;
        }
    }

    private void SaveSettings(string path)
    {
        _settingsService.Save(new AppSettings { LastOpenedPath = path });
    }

    private async void OnPickFile(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Shapefile (*.shp)|*.shp|All Files (*.*)|*.*",
            Title = "בחר קובץ Shapefile",
            InitialDirectory = GetInitialDirectory()
        };

        if (dialog.ShowDialog() == true)
        {
            await LoadShapefileAsync(dialog.FileName);
            return;
        }

        var folderDialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "בחר תיקייה עם קובצי Shapefile",
            UseDescriptionForTitle = true,
            SelectedPath = GetInitialDirectory()
        };

        if (folderDialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            await LoadShapefileAsync(folderDialog.SelectedPath);
        }
    }

    private string GetInitialDirectory()
    {
        if (!string.IsNullOrWhiteSpace(_currentPath))
        {
            if (File.Exists(_currentPath))
            {
                return Path.GetDirectoryName(_currentPath) ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            }

            if (Directory.Exists(_currentPath))
            {
                return _currentPath;
            }
        }

        return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    }

    private async Task LoadShapefileAsync(string path)
    {
        try
        {
            _loadCts?.Cancel();
            _loadCts = new CancellationTokenSource();
            CancelButton.Visibility = Visibility.Visible;
            StatusText.Text = "טוען Shapefile...";
            LoadProgress.IsIndeterminate = true;

            var progress = new Progress<LoadProgress>(update =>
            {
                StatusText.Text = update.Message;
                if (update.Percentage.HasValue)
                {
                    LoadProgress.IsIndeterminate = false;
                    LoadProgress.Value = update.Percentage.Value;
                }
                else
                {
                    LoadProgress.IsIndeterminate = true;
                }
            });

            var result = await _loader.LoadAsync(new ShapefileLoadRequest(path), progress, _loadCts.Token);
            _repository.Load(result.Features);
            _renderer.UpdateData();
            MapControl.Refresh();
            UpdateGeometryTypes();
            UpdateFeatureList();
            UpdateMapExtent();
            _currentPath = path;
            SaveSettings(path);

            if (result.Projection.IsAssumedWgs84)
            {
                MessageBox.Show("קובץ .prj לא נמצא. הונחה מערכת WGS84 (EPSG:4326).", "אזהרה", MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            StatusText.Text = "הטעינה הושלמה";
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "הטעינה בוטלה";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "שגיאה", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = "שגיאה בטעינה";
        }
        finally
        {
            CancelButton.Visibility = Visibility.Collapsed;
            LoadProgress.IsIndeterminate = false;
            LoadProgress.Value = 0;
        }
    }

    private void UpdateGeometryTypes()
    {
        var types = _repository.GetAll()
            .Select(record => record.GeometryType)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(type => type)
            .ToList();
        types.Insert(0, "הכל");
        GeometryTypeFilter.ItemsSource = types;
        GeometryTypeFilter.SelectedIndex = 0;
    }

    private void UpdateFeatureList()
    {
        var search = SearchBox.Text ?? string.Empty;
        var geometryType = GeometryTypeFilter.SelectedItem as string;
        var filtered = _repository.Query(search, geometryType);

        _featureItems.Clear();
        foreach (var record in filtered)
        {
            _featureItems.Add(new FeatureListItem(record));
        }

        FeatureCountText.Text = $"סה\"כ ישויות: {_featureItems.Count}";
    }

    private void UpdateMapExtent()
    {
        var all = _repository.GetAll();
        if (all.Count == 0)
        {
            return;
        }

        var envelope = new NetTopologySuite.Geometries.Envelope();
        foreach (var record in all)
        {
            envelope.ExpandToInclude(record.Geometry.EnvelopeInternal);
        }

        _renderer.ZoomToExtent(MapControl, envelope);
    }

    private void OnDriveChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DrivePicker.SelectedItem is string drive)
        {
            _currentPath = drive;
            SaveSettings(drive);
        }
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        UpdateFeatureList();
    }

    private void OnFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateFeatureList();
    }

    private void OnFeatureSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (FeaturesGrid.SelectedItem is FeatureListItem item)
        {
            _renderer.HighlightFeature(item.Record);
            _renderer.ZoomToFeature(MapControl, item.Record);
        }
        else
        {
            _renderer.HighlightFeature(null);
        }
    }

    private void OnMapInfo(object? sender, MapInfoEventArgs e)
    {
        if (e.MapInfo?.Feature is null)
        {
            return;
        }

        if (e.MapInfo.Feature["RecordIndex"] is int index)
        {
            var record = _repository.GetByIndex(index);
            if (record is null)
            {
                return;
            }

            var item = _featureItems.FirstOrDefault(feature => feature.Index == record.Index);
            if (item != null)
            {
                FeaturesGrid.SelectedItem = item;
                FeaturesGrid.ScrollIntoView(item);
            }
        }
    }

    private void OnCancelLoad(object sender, RoutedEventArgs e)
    {
        _loadCts?.Cancel();
    }

    private async void OnExportGeoJson(object sender, RoutedEventArgs e)
    {
        if (_featureItems.Count == 0)
        {
            MessageBox.Show("אין ישויות לייצוא.", "מידע", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var folderDialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "בחר תיקייה לשמירת GeoJSON",
            UseDescriptionForTitle = true,
            SelectedPath = GetInitialDirectory()
        };

        if (folderDialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
        {
            return;
        }

        var path = Path.Combine(folderDialog.SelectedPath, "filtered_features.geojson");
        StatusText.Text = "מייצא GeoJSON...";

        await Task.Run(() =>
        {
            var writer = new NetTopologySuite.IO.GeoJsonWriter();
            var features = _featureItems.Select(item =>
            {
                var feature = new NetTopologySuite.Features.Feature(item.Record.Geometry, new NetTopologySuite.Features.AttributesTable());
                foreach (var attribute in item.Record.Attributes)
                {
                    feature.Attributes.AddAttribute(attribute.Key, attribute.Value);
                }
                return feature;
            }).ToList();

            var collection = new NetTopologySuite.Features.FeatureCollection();
            foreach (var feature in features)
            {
                collection.Add(feature);
            }

            File.WriteAllText(path, writer.Write(collection));
        });

        StatusText.Text = "הייצוא הושלם";
        MessageBox.Show($"הקובץ נשמר בנתיב: {path}", "ייצוא הושלם", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            return;
        }

        var dropped = (string[])e.Data.GetData(DataFormats.FileDrop)!;
        if (dropped.Length == 0)
        {
            return;
        }

        await LoadShapefileAsync(dropped[0]);
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
        e.Handled = true;
    }
}
