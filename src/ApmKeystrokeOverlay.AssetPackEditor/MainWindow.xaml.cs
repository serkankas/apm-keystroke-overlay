using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using ApmKeystrokeOverlay.Actors;
using SkiaSharp;

namespace ApmKeystrokeOverlay.AssetPackEditor;

/// <summary>
/// Standalone tool for designers — NOT part of the overlay app (see 03_worklog.md: "bu, programın
/// bir parçası olmayacak"). Produces a spritesheet + manifest that the overlay app's Layout Editor
/// can import ("Asset Paketi İçe Aktar") without anyone touching raw pixel coordinates by hand.
/// </summary>
public partial class MainWindow : Window
{
    private readonly List<EditableState> _states = new();
    private EditableState? _selectedState;
    private EditableFrame? _selectedFrame;
    private bool _suppressEvents;

    public MainWindow()
    {
        InitializeComponent();
    }

    private void AddState_Click(object sender, RoutedEventArgs e)
    {
        var state = new EditableState { Name = $"State{_states.Count + 1}" };
        _states.Add(state);
        RefreshStatesList();
        StatesListBox.SelectedItem = state;
    }

    private void RemoveState_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedState is null) return;
        _states.Remove(_selectedState);
        _selectedState = null;
        RefreshStatesList();
    }

    private void RefreshStatesList()
    {
        StatesListBox.ItemsSource = null;
        StatesListBox.ItemsSource = _states;
    }

    private void StatesListBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        _selectedState = StatesListBox.SelectedItem as EditableState;
        _suppressEvents = true;
        StateNameBox.Text = _selectedState?.Name ?? "";
        _suppressEvents = false;
        RefreshFramesList();
    }

    private void StateNameBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (_suppressEvents || _selectedState is null) return;
        if (StateNameBox.Text.Trim().Length > 0)
        {
            _selectedState.Name = StateNameBox.Text.Trim();
            StatesListBox.Items.Refresh();
        }
    }

    private void RefreshFramesList()
    {
        FramesListBox.ItemsSource = null;
        FramesListBox.ItemsSource = _selectedState?.Frames;
    }

    private void AddFrames_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedState is null)
        {
            MessageBox.Show("Önce bir state seç ya da ekle.", "Resim Ekle", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Resimler (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg",
            Multiselect = true,
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        foreach (var path in dialog.FileNames)
        {
            using var bitmap = SKBitmap.Decode(path);
            if (bitmap is null)
            {
                continue;
            }

            var preview = new BitmapImage();
            preview.BeginInit();
            preview.CacheOption = BitmapCacheOption.OnLoad;
            preview.UriSource = new Uri(path);
            preview.EndInit();
            preview.Freeze();

            _selectedState.Frames.Add(new EditableFrame
            {
                SourcePath = path,
                Preview = preview,
                SourceWidth = bitmap.Width,
                SourceHeight = bitmap.Height,
                DurationMs = 100,
            });
        }

        RefreshFramesList();
    }

    private void FramesListBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        _selectedFrame = FramesListBox.SelectedItem as EditableFrame;
        _suppressEvents = true;
        FrameDurationBox.Text = _selectedFrame?.DurationMs.ToString(CultureInfo.InvariantCulture) ?? "";
        LargePreview.Source = _selectedFrame?.Preview;
        _suppressEvents = false;
    }

    private void FrameDurationBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (_suppressEvents || _selectedFrame is null) return;
        if (int.TryParse(FrameDurationBox.Text, out var ms))
        {
            _selectedFrame.DurationMs = ms;
        }
    }

    private void MoveFrameUp_Click(object sender, RoutedEventArgs e) => MoveSelectedFrame(-1);
    private void MoveFrameDown_Click(object sender, RoutedEventArgs e) => MoveSelectedFrame(1);

    private void MoveSelectedFrame(int delta)
    {
        if (_selectedState is null || _selectedFrame is null) return;
        int index = _selectedState.Frames.IndexOf(_selectedFrame);
        int newIndex = index + delta;
        if (index < 0 || newIndex < 0 || newIndex >= _selectedState.Frames.Count) return;

        _selectedState.Frames.RemoveAt(index);
        _selectedState.Frames.Insert(newIndex, _selectedFrame);
        RefreshFramesList();
        FramesListBox.SelectedItem = _selectedFrame;
    }

    private void RemoveFrame_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedState is null || _selectedFrame is null) return;
        _selectedState.Frames.Remove(_selectedFrame);
        _selectedFrame = null;
        RefreshFramesList();
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var packName = PackNameBox.Text.Trim();
        if (packName.Length == 0)
        {
            MessageBox.Show("Paket adı boş olamaz.", "Dışa Aktar", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (_states.Count == 0 || _states.All(s => s.Frames.Count == 0))
        {
            MessageBox.Show("En az bir state'e en az bir resim eklemelisin.", "Dışa Aktar", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Asset Pack (*.apkg)|*.apkg",
            FileName = $"{packName}.apkg",
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var (sheet, manifest) = PackBuilder.Build(packName, _states);
        byte[] pngBytes;
        using (sheet)
        using (var image = SKImage.FromBitmap(sheet))
        using (var data = image.Encode(SKEncodedImageFormat.Png, 100))
        {
            pngBytes = data.ToArray();
        }

        // Single encrypted file — no plain PNG/JSON pair left lying around for someone to just
        // open. See AssetPackCrypto for what this protects against (and what it doesn't).
        AssetPackStore.Save(manifest, pngBytes, dialog.FileName);

        StatusText.Text = $"Dışa aktarıldı: {Path.GetFileName(dialog.FileName)} ({DateTime.Now:HH:mm:ss})";
    }
}
