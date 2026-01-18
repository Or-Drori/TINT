# Shapefile Boundaries Viewer

A Windows desktop GIS viewer for unified Shapefile datasets with a simple Hebrew UI, fast filtering, and interactive map rendering.

## Features
- Drive and file/folder picker for `.shp` datasets (validates `.shx` and `.dbf`).
- Async background loading with progress and cancel.
- Map rendering with pan/zoom and selection highlight.
- Feature table with index/name/id columns and bidirectional selection.
- Attribute text search and geometry-type filtering.
- Export filtered features to GeoJSON.
- Remembers the last opened drive/folder.
- Drag-and-drop `.shp` support.

## Requirements
- Windows 10/11
- .NET 8 SDK

## Run
```bash
dotnet build
```
Then start the app from Visual Studio or:
```bash
dotnet run --project src/ShapefileBoundariesViewer/ShapefileBoundariesViewer.csproj
```

## Publish a single EXE
```bash
dotnet publish src/ShapefileBoundariesViewer/ShapefileBoundariesViewer.csproj \
  -c Release -r win-x64 --self-contained true \
  /p:PublishSingleFile=true \
  /p:IncludeNativeLibrariesForSelfExtract=true
```
The EXE will appear under `src/ShapefileBoundariesViewer/bin/Release/net8.0-windows/win-x64/publish/`.

## Project Structure
- `MainWindow.xaml` and `MainWindow.xaml.cs`: UI layout and orchestration.
- `Services/ShapefileLoader.cs`: Async loading, validation, reprojection.
- `Services/FeatureRepository.cs`: In-memory storage, spatial index, filtering.
- `Mapping/MapRenderer.cs`: Mapsui layer setup and highlight styling.

## Future Improvements
- Add a tiled basemap (e.g., OpenStreetMap).
- Cache simplified geometries per zoom level.
- Persist column selections and custom symbology.
- Add attribute column customization in the table.
- Add better progress estimates and file-size based loading metrics.
