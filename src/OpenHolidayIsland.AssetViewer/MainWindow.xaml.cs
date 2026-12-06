using System.IO;
using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using Polygon = System.Windows.Shapes.Polygon;
using Microsoft.Win32;

namespace OpenHolidayIsland.AssetViewer;

public partial class MainWindow : Window
{
    private static readonly IReadOnlyDictionary<int, string> GraphicsAtlasByPage =
        new Dictionary<int, string>
        {
            [0] = "GFXPALM2.BMP",
            [1] = "GFXHAUS1.BMP",
            [2] = "GFXHAUS6.BMP",
            [4] = "GFXHAUS5.BMP",
            [7] = "GFXGROUN.BMP",
            [9] = "GFXHAUS9.BMP",
            [15] = "GFXFLUG.BMP"
        };

    private readonly HolidayAssetLibrary _library = new();
    private readonly Dictionary<string, BitmapSource> _atlasBitmaps =
        new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<HolidayAsset> _allAssets = Array.Empty<HolidayAsset>();

    public MainWindow()
    {
        InitializeComponent();
        InstallPathBox.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Games",
            "Holiday Island");
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Holiday-Island-Installationsordner auswählen",
            Multiselect = false
        };
        if (Directory.Exists(InstallPathBox.Text))
        {
            dialog.InitialDirectory = InstallPathBox.Text;
        }

        if (dialog.ShowDialog(this) == true)
        {
            InstallPathBox.Text = dialog.FolderName;
        }
    }

    private void Load_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var summary = _library.Load(InstallPathBox.Text.Trim());
            _allAssets = _library.GetAssets();
            SearchBox.Clear();
            AssetsList.ItemsSource = _allAssets;
            AssetsList.SelectedIndex = _allAssets.Count == 0 ? -1 : 0;
            AssetCountText.Text = summary.AssetCount.ToString();
            LibraryStatusText.Text =
                $"{summary.AssetCount} Gebäude · {summary.HouseNumberCount} HAUSNR · {summary.HousePositionCount} HAUSPOS";
            JsonExportButton.IsEnabled = true;
            CsvExportButton.IsEnabled = true;

            var atlases = new ObservableCollection<AtlasPreview>();
            _atlasBitmaps.Clear();
            foreach (var atlas in summary.Atlases)
            {
                using var stream = _library.OpenAtlas(atlas.Name);
                if (stream is null)
                {
                    continue;
                }

                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();
                _atlasBitmaps.Add(atlas.Name, image);
                atlases.Add(new AtlasPreview(atlas.Name, atlas.Width, atlas.Height, image));
            }

            AtlasesList.ItemsSource = atlases;
            AtlasCountText.Text = $"{atlases.Count} Atlanten";
            SpriteBitmapExportButton.IsEnabled = true;
            if (AssetsList.SelectedItem is HolidayAsset asset)
            {
                ShowAsset(asset);
            }
        }
        catch (Exception exception) when (
            exception is ArgumentException or
            FormatException or
            IOException or
            UnauthorizedAccessException or
            InvalidDataException or
            KeyNotFoundException)
        {
            MessageBox.Show(
                this,
                exception.Message,
                "Installation konnte nicht geladen werden",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_allAssets.Count == 0)
        {
            return;
        }

        var selectedIndex = (AssetsList.SelectedItem as HolidayAsset)?.Index;
        var query = SearchBox.Text.Trim();
        var filtered = _allAssets
            .Where(asset =>
                asset.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                asset.Index.ToString().Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        AssetsList.ItemsSource = filtered;
        AssetsList.SelectedItem = filtered.FirstOrDefault(asset => asset.Index == selectedIndex)
                                  ?? filtered.FirstOrDefault();
    }

    private void AssetsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (AssetsList.SelectedItem is HolidayAsset asset)
        {
            ShowAsset(asset);
        }
    }

    private void ShowAsset(HolidayAsset asset)
    {
        AssetTitleText.Text = asset.Name;
        AssetSubtitleText.Text =
            $"GEBÄUDE-ASSET · INDEX {asset.Index:000}    HAUSDATA.DAT · QUELLZEILE {asset.SourceLineNumber}";

        BuildingValues.ItemsSource = asset.Values
            .Select((value, index) => new FieldDisplay(
                $"FELD {index:00}",
                value.ToString(),
                index switch
                {
                    1 => "Bauzeit · Wochen",
                    3 => "Monatskapazität",
                    _ => $"Rohfeld {index}"
                }))
            .ToArray();

        HouseNumberValues.ItemsSource = asset.HouseNumberValues?
            .Select((value, index) => $"{index}: {value}")
            .ToArray() ?? Array.Empty<string>();
        HausnrSummaryText.Text = asset.HouseNumberValues is null
            ? "Kein passender HAUSNR-Datensatz vorhanden."
            : $"HAUSNR[{asset.Index}] · Startindex in HAUSPOS: {asset.PositionStartIndex?.ToString() ?? "—"} · Baufläche aus Feld 3/4";

        HousePositionValues.ItemsSource = asset.PositionValues?
            .Select((value, index) => $"{index}: {value}")
            .ToArray() ?? Array.Empty<string>();
        HausposSummaryText.Text = asset.PositionStartIndex is null
            ? "Kein HAUSPOS-Referenzindex vorhanden."
            : $"HAUSNR[{asset.Index}] → HAUSPOS[{asset.PositionStartIndex}] · Felder 0–5: Größe, Sprite- und Maskenposition.";
        UpdateFootprintPreview(asset);
        UpdateSpritePreview(asset);
    }

    private void UpdateSpritePreview(HolidayAsset asset)
    {
        SpritePreviewImage.Source = TryCreateMaskedSprite(asset, out var image, out var status)
            ? image
            : null;
        SpriteStatusText.Text = status;
    }

    private bool TryCreateMaskedSprite(
        HolidayAsset asset,
        out BitmapSource? sprite,
        out string status)
    {
        sprite = null;
        var houseNumberValues = asset.HouseNumberValues;
        if (houseNumberValues is not { Count: >= 8 })
        {
            status = "Kein vollständiger HAUSNR-Datensatz zur Ermittlung der Grafikseite.";
            return false;
        }

        var page = houseNumberValues[7];
        if (!GraphicsAtlasByPage.TryGetValue(page, out var atlasName))
        {
            status = $"Keine Grafikdatei für HAUSNR-Grafikseite {page} bekannt.";
            return false;
        }

        if (!_atlasBitmaps.TryGetValue(atlasName, out var atlas))
        {
            status = $"{atlasName} wurde in der Installation nicht gefunden.";
            return false;
        }

        var values = asset.PositionValues;
        if (values is not { Count: >= 6 } || values[0] <= 0 || values[1] <= 0)
        {
            status = "Kein gültiger HAUSPOS-Spriteeintrag vorhanden.";
            return false;
        }

        var width = values[0];
        var height = values[1];
        var spriteX = values[2];
        var spriteY = values[3];
        var maskX = values[4];
        var maskY = values[5];
        if (!IsCropInside(atlas, spriteX, spriteY, width, height) ||
            !IsCropInside(atlas, maskX, maskY, width, height))
        {
            status =
                $"{atlasName}: HAUSPOS[{asset.PositionStartIndex}] ({width} × {height}) " +
                $"Sprite ({spriteX}, {spriteY}) / Maske ({maskX}, {maskY}) liegt außerhalb des Atlasses.";
            return false;
        }

        var spriteCrop = new CroppedBitmap(atlas, new Int32Rect(spriteX, spriteY, width, height));
        var maskCrop = new CroppedBitmap(atlas, new Int32Rect(maskX, maskY, width, height));
        var colorPixels = new byte[checked(width * height * 4)];
        var maskPixels = new byte[checked(width * height)];
        new FormatConvertedBitmap(spriteCrop, PixelFormats.Bgra32, null, 0)
            .CopyPixels(colorPixels, checked(width * 4), 0);
        new FormatConvertedBitmap(maskCrop, PixelFormats.Gray8, null, 0)
            .CopyPixels(maskPixels, width, 0);

        for (var index = 0; index < maskPixels.Length; index++)
        {
            colorPixels[index * 4 + 3] = (byte)(byte.MaxValue - maskPixels[index]);
        }

        sprite = BitmapSource.Create(
            width,
            height,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            colorPixels,
            checked(width * 4));
        sprite.Freeze();
        status =
            $"{atlasName} · Sprite ({spriteX}, {spriteY}) · Maske ({maskX}, {maskY}) · {width} × {height} px";
        return true;
    }

    private static bool IsCropInside(
        BitmapSource bitmap,
        int x,
        int y,
        int width,
        int height) =>
        x >= 0 &&
        y >= 0 &&
        width <= bitmap.PixelWidth &&
        height <= bitmap.PixelHeight &&
        x <= bitmap.PixelWidth - width &&
        y <= bitmap.PixelHeight - height;

    private void ExportSprites_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Ordner für den Sprite-Export auswählen",
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var exportFolderName = $"HolidayIslandSprites_{DateTime.Now:yyyyMMdd_HHmmss}";
        var outputDirectory = Path.Combine(dialog.FolderName, exportFolderName);
        for (var suffix = 1; Directory.Exists(outputDirectory); suffix++)
        {
            outputDirectory = Path.Combine(dialog.FolderName, $"{exportFolderName}_{suffix}");
        }

        try
        {
            Directory.CreateDirectory(outputDirectory);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(
                this,
                exception.Message,
                "Exportordner konnte nicht erstellt werden",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        var failures = new List<string>();
        var exported = 0;
        foreach (var asset in _library.GetAssets())
        {
            if (!TryCreateMaskedSprite(asset, out var image, out var status))
            {
                failures.Add($"{asset.Index:000} {asset.Name}: {status}");
                continue;
            }

            var fileName = $"{asset.Index:000}_{SanitizeFileName(asset.Name)}";
            try
            {
                SaveBitmap(image!, Path.Combine(outputDirectory, $"{fileName}.bmp"), new BmpBitmapEncoder());
                SaveBitmap(image!, Path.Combine(outputDirectory, $"{fileName}.png"), new PngBitmapEncoder());
                exported++;
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException)
            {
                failures.Add($"{asset.Index:000} {asset.Name}: {exception.Message}");
            }
        }

        var result =
            $"{exported} Gebäude-Sprites exportiert nach:\n{outputDirectory}\n\n" +
            "Pro Sprite wurden eine 32-Bit-BMP und eine transparente PNG-Datei erstellt.";
        if (failures.Count > 0)
        {
            result +=
                $"\n\n{failures.Count} Assets konnten nicht exportiert werden:\n" +
                string.Join("\n", failures.Take(8));
            if (failures.Count > 8)
            {
                result += $"\n… und {failures.Count - 8} weitere.";
            }
        }

        MessageBox.Show(
            this,
            result,
            "Sprite-Export abgeschlossen",
            MessageBoxButton.OK,
            failures.Count == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private static string SanitizeFileName(string name)
    {
        var invalidCharacters = Path.GetInvalidFileNameChars();
        var sanitized = new string(name
            .Select(character => invalidCharacters.Contains(character) ? '_' : character)
            .ToArray())
            .Trim();
        return sanitized.Length <= 80 ? sanitized : sanitized[..80];
    }

    private static void SaveBitmap(BitmapSource image, string path, BitmapEncoder encoder)
    {
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private void UpdateFootprintPreview(HolidayAsset asset)
    {
        FootprintCanvas.Children.Clear();
        var values = asset.HouseNumberValues;
        if (values is not { Count: >= 5 } || values[3] <= 0 || values[4] <= 0)
        {
            FootprintCanvas.Width = 0;
            FootprintCanvas.Height = 0;
            FootprintStatusText.Text = "Keine gültigen Bauflächenmaße in HAUSNR-Feld 3/4.";
            return;
        }

        const int maximumGridDimension = 64;
        var columns = values[3];
        var rows = values[4];
        if (columns > maximumGridDimension || rows > maximumGridDimension)
        {
            FootprintCanvas.Width = 0;
            FootprintCanvas.Height = 0;
            FootprintStatusText.Text =
                $"Baufläche {columns} × {rows} Felder überschreitet die darstellbare Grenze.";
            return;
        }

        const double tileWidth = 64;
        const double tileHeight = 32;
        var canvasWidth = (columns + rows) * tileWidth / 2;
        var canvasHeight = (columns + rows) * tileHeight / 2;
        FootprintCanvas.Width = canvasWidth;
        FootprintCanvas.Height = canvasHeight;

        var fill = new SolidColorBrush(Color.FromArgb(100, 49, 90, 67));
        var stroke = new SolidColorBrush(Color.FromRgb(214, 183, 122));
        for (var column = 0; column < columns; column++)
        {
            for (var row = 0; row < rows; row++)
            {
                var centerX = canvasWidth / 2 + (column - row) * tileWidth / 2;
                var centerY = tileHeight / 2 + (column + row) * tileHeight / 2;
                var diamond = new Polygon
                {
                    Points =
                    [
                        new Point(centerX, centerY - tileHeight / 2),
                        new Point(centerX + tileWidth / 2, centerY),
                        new Point(centerX, centerY + tileHeight / 2),
                        new Point(centerX - tileWidth / 2, centerY)
                    ],
                    Fill = fill,
                    Stroke = stroke,
                    StrokeThickness = 1
                };
                FootprintCanvas.Children.Add(diamond);
            }
        }

        FootprintStatusText.Text =
            $"HAUSNR[{asset.Index}] · Grundfläche {columns} × {rows} Felder · jedes Feld isometrisch als Raute";
    }

    private void ExportJson_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            FileName = "holiday-island-assets.json",
            Filter = "JSON-Datei (*.json)|*.json",
            AddExtension = true
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        File.WriteAllText(
            dialog.FileName,
            JsonSerializer.Serialize(
                _library.GetAssets(),
                new JsonSerializerOptions { WriteIndented = true }));
    }

    private void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            FileName = "holiday-island-assets.csv",
            Filter = "CSV-Datei (*.csv)|*.csv",
            AddExtension = true
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        File.WriteAllText(dialog.FileName, _library.ExportCsv());
    }

    private sealed record FieldDisplay(string Label, string Value, string Description);

    private sealed record AtlasPreview(
        string Name,
        int Width,
        int Height,
        ImageSource Image)
    {
        public string Dimensions => $"{Width} × {Height}";
    }
}
