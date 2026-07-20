using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ApmKeystrokeOverlay.Actors;
using ApmKeystrokeOverlay.Input;
using KeyBinding = ApmKeystrokeOverlay.Actors.KeyBinding;

namespace ApmKeystrokeOverlay.LayoutEditor;

/// <summary>
/// Sade bir pozisyon/atama editörü (see 02_plan.md task 9) — drag-and-drop actor positioning,
/// spritesheet/manifest assignment, trigger/state configuration. Not a full design tool.
/// </summary>
public partial class LayoutEditorWindow : Window
{
    private readonly LayoutDefinition _layout;
    private readonly string _layoutBaseDir;
    private readonly IInputListener _listener;
    private readonly Dictionary<ActorDefinition, Border> _actorVisuals = new();

    private bool _isCapturingCode;
    private readonly HashSet<string> _captureHeldCodes = new();

    /// <summary>
    /// Raised after a save. Position/size/trigger edits already reflect live in the running
    /// overlay (same LayoutDefinition instance is shared — see MainWindow.OpenLayoutEditor_Click),
    /// but structural changes (new/removed actors, changed spritesheet paths) need the overlay's
    /// renderer to reload its spritesheet cache, which only happens on an explicit save.
    /// </summary>
    public event Action? LayoutSaved;

    /// <summary>Raised after the currently-open scene was deleted — the editor is no longer editing anything valid, MainWindow should reload whatever scene is now active and this window should close.</summary>
    public event Action? SceneDeleted;

    private ActorDefinition? _selectedActor;
    private bool _suppressFieldEvents;

    private ActorDefinition? _draggingActor;
    private Point _dragMouseStartOnCanvas;
    private readonly Dictionary<ActorDefinition, Point> _dragStartPositions = new();

    public LayoutEditorWindow(LayoutDefinition layout, string layoutBaseDir, string initialSceneName, IInputListener listener)
    {
        InitializeComponent();
        _layout = layout;
        _layoutBaseDir = layoutBaseDir;
        _listener = listener;
        SceneNameBox.Text = initialSceneName;

        EditorCanvas.Width = SystemParameters.PrimaryScreenWidth;
        EditorCanvas.Height = SystemParameters.PrimaryScreenHeight;

        RefreshActorsList();
        RebuildCanvasVisuals();

        _listener.EventCaptured += OnListenerEventForCapture;
        Closed += (_, _) => _listener.EventCaptured -= OnListenerEventForCapture;
    }

    /// <summary>
    /// "Yakala" — lets a user with no --debug console still discover exact key codes (see
    /// 03_worklog.md: "herkesin debug ekranına erişimi olmayacak"). Records every code held down
    /// since the button was clicked; on the first release, adds a new KeyBinding row with those
    /// codes (a single tap yields one code, a chord held together yields a combo). Runs on the
    /// SAME listener the overlay already uses — no second hook.
    /// </summary>
    private void OnListenerEventForCapture(RawInputEvent evt)
    {
        if (!_isCapturingCode)
        {
            return;
        }

        bool isDownKind = evt.Kind is InputEventKind.KeyDown or InputEventKind.MouseButtonDown;
        bool isUpKind = evt.Kind is InputEventKind.KeyUp or InputEventKind.MouseButtonUp;
        if (!isDownKind && !isUpKind)
        {
            return;
        }

        Dispatcher.BeginInvoke(() =>
        {
            if (!_isCapturingCode)
            {
                return;
            }

            if (isDownKind)
            {
                _captureHeldCodes.Add(evt.Code);
                CaptureCodeButton.Content = $"Dinleniyor... ({string.Join("+", _captureHeldCodes)})";
            }
            else if (_captureHeldCodes.Count > 0)
            {
                // First release after at least one key was held down — the chord is complete.
                FinishCapture();
            }
        });
    }

    private void CaptureCode_Click(object sender, RoutedEventArgs e)
    {
        if (_isCapturingCode)
        {
            FinishCapture();
            return;
        }

        _isCapturingCode = true;
        _captureHeldCodes.Clear();
        CaptureCodeButton.Content = "Dinleniyor... (tuş(lar)ı bas, bırak)";
    }

    private void FinishCapture()
    {
        _isCapturingCode = false;

        if (_captureHeldCodes.Count > 0 && _selectedActor is not null)
        {
            _selectedActor.Trigger.KeyBindings.Add(new KeyBinding
            {
                Codes = _captureHeldCodes.ToList(),
                StateName = _selectedActor.States.FirstOrDefault()?.Name ?? "",
            });
            RefreshKeyBindingsUi(_selectedActor.Trigger);
        }

        _captureHeldCodes.Clear();
        CaptureCodeButton.Content = "Yeni Grup Ekle (Yakala)";
    }

    private void RefreshActorsList()
    {
        ActorsListBox.ItemsSource = null;
        ActorsListBox.ItemsSource = _layout.Actors;
    }

    private void RebuildCanvasVisuals()
    {
        EditorCanvas.Children.Clear();
        _actorVisuals.Clear();
        foreach (var actor in _layout.Actors)
        {
            CreateActorVisual(actor);
        }
    }

    private void CreateActorVisual(ActorDefinition actor)
    {
        var border = new Border
        {
            Width = actor.Width,
            Height = actor.Height,
            Background = new SolidColorBrush(Color.FromArgb(120, 80, 160, 240)),
            BorderBrush = Brushes.White,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.SizeAll,
            Child = new TextBlock
            {
                Text = actor.Id,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
            },
        };
        Canvas.SetLeft(border, actor.X);
        Canvas.SetTop(border, actor.Y);

        border.MouseLeftButtonDown += (_, e) =>
        {
            // Clicking an actor that's already part of a multi-selection keeps the whole
            // selection (so it can be group-dragged); clicking anything else collapses to just
            // that one actor — see 03_worklog.md "gruplayıp hareket ettirebilmek lazım".
            bool alreadyMultiSelected = ActorsListBox.SelectedItems.Contains(actor) && ActorsListBox.SelectedItems.Count > 1;
            if (!alreadyMultiSelected)
            {
                ActorsListBox.SelectedItem = actor;
            }

            _draggingActor = actor;
            _dragMouseStartOnCanvas = e.GetPosition(EditorCanvas);
            _dragStartPositions.Clear();
            foreach (var selected in ActorsListBox.SelectedItems.Cast<ActorDefinition>())
            {
                _dragStartPositions[selected] = new Point(selected.X, selected.Y);
            }
            border.CaptureMouse();
            e.Handled = true;
        };
        border.MouseMove += (_, e) =>
        {
            if (!ReferenceEquals(_draggingActor, actor) || e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }
            var pos = e.GetPosition(EditorCanvas);
            double dx = pos.X - _dragMouseStartOnCanvas.X;
            double dy = pos.Y - _dragMouseStartOnCanvas.Y;
            foreach (var (movedActor, startPos) in _dragStartPositions)
            {
                movedActor.X = startPos.X + dx;
                movedActor.Y = startPos.Y + dy;
                if (_actorVisuals.TryGetValue(movedActor, out var movedBorder))
                {
                    Canvas.SetLeft(movedBorder, movedActor.X);
                    Canvas.SetTop(movedBorder, movedActor.Y);
                }
            }
            if (_selectedActor is not null && _dragStartPositions.ContainsKey(_selectedActor))
            {
                UpdatePositionFieldsFromActor();
            }
        };
        border.MouseLeftButtonUp += (_, _) =>
        {
            if (ReferenceEquals(_draggingActor, actor))
            {
                _draggingActor = null;
                _dragStartPositions.Clear();
                border.ReleaseMouseCapture();
            }
        };

        EditorCanvas.Children.Add(border);
        _actorVisuals[actor] = border;
    }

    private void ActorsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedActor = ActorsListBox.SelectedItem as ActorDefinition;
        LoadActorIntoForm();
    }

    private void LoadActorIntoForm()
    {
        _suppressFieldEvents = true;
        try
        {
            if (_selectedActor is null)
            {
                DetailsPanel.IsEnabled = false;
                return;
            }

            DetailsPanel.IsEnabled = true;
            ActorIdBox.Text = _selectedActor.Id;
            SpriteSheetPathBox.Text = _selectedActor.SpriteSheetPath;
            ActorWidthBox.Text = _selectedActor.Width.ToString(CultureInfo.InvariantCulture);
            ActorHeightBox.Text = _selectedActor.Height.ToString(CultureInfo.InvariantCulture);
            ActorXBox.Text = _selectedActor.X.ToString(CultureInfo.InvariantCulture);
            ActorYBox.Text = _selectedActor.Y.ToString(CultureInfo.InvariantCulture);

            TriggerTypeCombo.SelectedIndex = _selectedActor.Trigger.Type == TriggerType.ApmThreshold ? 0 : 1;

            var stateNames = _selectedActor.States.Select(s => s.Name).ToList();
            IdleStateCombo.ItemsSource = stateNames;
            IdleStateCombo.SelectedItem = _selectedActor.Trigger.IdleState;

            RefreshThresholdsUi(_selectedActor.Trigger);
            RefreshKeyBindingsUi(_selectedActor.Trigger);
            UpdateTriggerPanelVisibility();
        }
        finally
        {
            _suppressFieldEvents = false;
        }
    }

    private void UpdatePositionFieldsFromActor()
    {
        if (_selectedActor is null)
        {
            return;
        }
        _suppressFieldEvents = true;
        ActorXBox.Text = _selectedActor.X.ToString(CultureInfo.InvariantCulture);
        ActorYBox.Text = _selectedActor.Y.ToString(CultureInfo.InvariantCulture);
        _suppressFieldEvents = false;
    }

    private void UpdateTriggerPanelVisibility()
    {
        bool isApm = TriggerTypeCombo.SelectedIndex == 0;
        ApmThresholdPanel.Visibility = isApm ? Visibility.Visible : Visibility.Collapsed;
        InputEventPanel.Visibility = isApm ? Visibility.Collapsed : Visibility.Visible;
    }

    private void TriggerTypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateTriggerPanelVisibility();
        if (_suppressFieldEvents || _selectedActor is null)
        {
            return;
        }
        _selectedActor.Trigger.Type = TriggerTypeCombo.SelectedIndex == 0 ? TriggerType.ApmThreshold : TriggerType.InputEvent;
    }

    private void ActorField_Changed(object sender, TextChangedEventArgs e)
    {
        if (_suppressFieldEvents || _selectedActor is null)
        {
            return;
        }

        if (ActorIdBox.Text.Trim().Length > 0) _selectedActor.Id = ActorIdBox.Text.Trim();
        if (double.TryParse(ActorWidthBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var w)) _selectedActor.Width = w;
        if (double.TryParse(ActorHeightBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var h)) _selectedActor.Height = h;
        if (double.TryParse(ActorXBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var x)) _selectedActor.X = x;
        if (double.TryParse(ActorYBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var y)) _selectedActor.Y = y;
        _selectedActor.SpriteSheetPath = SpriteSheetPathBox.Text;

        if (_actorVisuals.TryGetValue(_selectedActor, out var border))
        {
            border.Width = _selectedActor.Width;
            border.Height = _selectedActor.Height;
            Canvas.SetLeft(border, _selectedActor.X);
            Canvas.SetTop(border, _selectedActor.Y);
            if (border.Child is TextBlock label)
            {
                label.Text = _selectedActor.Id;
            }
        }
        ActorsListBox.Items.Refresh();
    }

    private void IdleStateCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressFieldEvents || _selectedActor is null)
        {
            return;
        }
        _selectedActor.Trigger.IdleState = IdleStateCombo.SelectedItem as string;
    }

    private void RefreshThresholdsUi(TriggerDefinition trigger)
    {
        var stateNames = _selectedActor?.States.Select(s => s.Name).ToList() ?? new List<string>();

        ThresholdsItemsControl.Items.Clear();
        foreach (var binding in trigger.Thresholds)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var minApmBox = new TextBox { Text = binding.MinApm.ToString(CultureInfo.InvariantCulture), Margin = new Thickness(0, 0, 2, 0) };
            minApmBox.TextChanged += (_, _) =>
            {
                if (double.TryParse(minApmBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var v))
                {
                    binding.MinApm = v;
                }
            };
            Grid.SetColumn(minApmBox, 0);

            // State names are picked from the actor's existing States, not free-typed — see
            // 03_worklog.md "State gösterme kısımlarını dropdown'a çekelim" (avoids typos
            // referencing a state that doesn't exist).
            var stateNameCombo = new ComboBox { ItemsSource = stateNames, SelectedItem = binding.StateName, Margin = new Thickness(0, 0, 2, 0) };
            stateNameCombo.SelectionChanged += (_, _) => binding.StateName = stateNameCombo.SelectedItem as string ?? binding.StateName;
            Grid.SetColumn(stateNameCombo, 1);

            var removeButton = new Button { Content = "x", Padding = new Thickness(4, 0, 4, 0) };
            removeButton.Click += (_, _) =>
            {
                trigger.Thresholds.Remove(binding);
                RefreshThresholdsUi(trigger);
            };
            Grid.SetColumn(removeButton, 2);

            row.Children.Add(minApmBox);
            row.Children.Add(stateNameCombo);
            row.Children.Add(removeButton);
            ThresholdsItemsControl.Items.Add(row);
        }
    }

    private void RefreshKeyBindingsUi(TriggerDefinition trigger)
    {
        var stateNames = _selectedActor?.States.Select(s => s.Name).ToList() ?? new List<string>();

        KeyBindingsItemsControl.Items.Clear();
        foreach (var binding in trigger.KeyBindings)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var codesBox = new TextBox { Text = string.Join("+", binding.Codes), Margin = new Thickness(0, 0, 2, 0), ToolTip = "VcA veya kombo: VcLeftControl+VcLeftAlt" };
            codesBox.TextChanged += (_, _) => binding.Codes = codesBox.Text
                .Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();
            Grid.SetColumn(codesBox, 0);

            var stateNameCombo = new ComboBox { ItemsSource = stateNames, SelectedItem = binding.StateName, Margin = new Thickness(0, 0, 2, 0) };
            stateNameCombo.SelectionChanged += (_, _) => binding.StateName = stateNameCombo.SelectedItem as string ?? binding.StateName;
            Grid.SetColumn(stateNameCombo, 1);

            var removeButton = new Button { Content = "x", Padding = new Thickness(4, 0, 4, 0) };
            removeButton.Click += (_, _) =>
            {
                trigger.KeyBindings.Remove(binding);
                RefreshKeyBindingsUi(trigger);
            };
            Grid.SetColumn(removeButton, 2);

            row.Children.Add(codesBox);
            row.Children.Add(stateNameCombo);
            row.Children.Add(removeButton);
            KeyBindingsItemsControl.Items.Add(row);
        }
    }

    private void AddThreshold_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedActor is null)
        {
            return;
        }
        _selectedActor.Trigger.Thresholds.Add(new ApmThresholdBinding
        {
            MinApm = 0,
            StateName = _selectedActor.States.FirstOrDefault()?.Name ?? "default",
        });
        RefreshThresholdsUi(_selectedActor.Trigger);
    }

    private void AddMascot_Click(object sender, RoutedEventArgs e)
    {
        double x = 40 + (_layout.Actors.Count * 20);
        double y = 40 + (_layout.Actors.Count * 20);
        var actor = DefaultAssetGenerator.BuildMascotActor(x, y);
        actor.Id = MakeUniqueActorId(actor.Id);
        _layout.Actors.Add(actor);
        RefreshActorsList();
        CreateActorVisual(actor);
        ActorsListBox.SelectedItem = actor;
    }

    /// <summary>Moves the selected actor earlier in the list = drawn earlier = further back. See OverlayRenderer.Render z-order doc.</summary>
    private void MoveActorBack_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedActor is null) return;
        int index = _layout.Actors.IndexOf(_selectedActor);
        if (index <= 0) return;
        _layout.Actors.RemoveAt(index);
        _layout.Actors.Insert(index - 1, _selectedActor);
        RefreshActorsList();
        RebuildCanvasVisuals();
        ActorsListBox.SelectedItem = _selectedActor;
    }

    /// <summary>Moves the selected actor later in the list = drawn later = further to the front.</summary>
    private void MoveActorFront_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedActor is null) return;
        int index = _layout.Actors.IndexOf(_selectedActor);
        if (index < 0 || index >= _layout.Actors.Count - 1) return;
        _layout.Actors.RemoveAt(index);
        _layout.Actors.Insert(index + 1, _selectedActor);
        RefreshActorsList();
        RebuildCanvasVisuals();
        ActorsListBox.SelectedItem = _selectedActor;
    }

    private void AddTestKey_Click(object sender, RoutedEventArgs e)
    {
        double x = 100 + (_layout.Actors.Count * 60);
        double y = 300;
        var actor = DefaultAssetGenerator.BuildTestKeyActor("VcSpace", x, y);
        actor.Id = MakeUniqueActorId(actor.Id);
        _layout.Actors.Add(actor);
        RefreshActorsList();
        CreateActorVisual(actor);
        ActorsListBox.SelectedItem = actor;
    }

    private void AddFullKeyboard_Click(object sender, RoutedEventArgs e)
    {
        // Bottom-left-ish, sized from the actual primary screen so the grid doesn't dwarf smaller
        // displays — see 03_worklog.md "tüm ekranı kaplıyor" feedback (fixed keycap size + origin
        // used to overflow smaller screens).
        const double rowHeight = DefaultAssetGenerator.KeycapFrameSize + 6;
        double originX = 40;
        double originY = Math.Max(40, SystemParameters.PrimaryScreenHeight - rowHeight * 5 - 60);

        var keys = DefaultAssetGenerator.BuildFullKeyboardActors(originX, originY);
        foreach (var actor in keys)
        {
            actor.Id = MakeUniqueActorId(actor.Id);
            _layout.Actors.Add(actor);
            CreateActorVisual(actor);
        }
        RefreshActorsList();
    }

    private void AddStaticImage_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Resimler (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg" };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        using var bitmap = SkiaSharp.SKBitmap.Decode(dialog.FileName);
        if (bitmap is null)
        {
            System.Windows.MessageBox.Show("Resim okunamadı.", "Statik Resim Ekle", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // Cap the initial size so a huge screenshot doesn't fill the whole overlay by default —
        // the user can resize via the Width/Height fields afterward.
        double scale = Math.Min(1.0, 400.0 / Math.Max(bitmap.Width, bitmap.Height));

        var actor = new ActorDefinition
        {
            Id = MakeUniqueActorId($"Image_{Path.GetFileNameWithoutExtension(dialog.FileName)}"),
            X = 100,
            Y = 100,
            Width = bitmap.Width * scale,
            Height = bitmap.Height * scale,
            SpriteSheetPath = Path.GetRelativePath(_layoutBaseDir, dialog.FileName),
            States = new List<ActorStateDefinition>
            {
                // A single always-on state is a "static image" in this engine — no separate
                // code path needed (see 01_discussion.md actor+trigger+state architecture).
                new() { Name = "Static", Frames = new() { new SpriteFrame { X = 0, Y = 0, Width = bitmap.Width, Height = bitmap.Height, DurationMs = 1000 } } },
            },
            Trigger = new TriggerDefinition
            {
                Type = TriggerType.ApmThreshold,
                Thresholds = new List<ApmThresholdBinding> { new() { MinApm = 0, StateName = "Static" } },
            },
        };

        _layout.Actors.Add(actor);
        RefreshActorsList();
        CreateActorVisual(actor);
        ActorsListBox.SelectedItem = actor;
    }

    /// <summary>Deletes every actor currently selected in the list (Ctrl/Shift multi-select) — see 03_worklog.md "toplu sil falan da yok".</summary>
    private void RemoveActor_Click(object sender, RoutedEventArgs e)
    {
        var toRemove = ActorsListBox.SelectedItems.Cast<ActorDefinition>().ToList();
        if (toRemove.Count == 0)
        {
            return;
        }

        foreach (var actor in toRemove)
        {
            _layout.Actors.Remove(actor);
            if (_actorVisuals.TryGetValue(actor, out var border))
            {
                EditorCanvas.Children.Remove(border);
                _actorVisuals.Remove(actor);
            }
        }
        _selectedActor = null;
        RefreshActorsList();
        LoadActorIntoForm();
    }

    private void SelectAllActors_Click(object sender, RoutedEventArgs e) => ActorsListBox.SelectAll();

    /// <summary>Appends "_2", "_3", ... if <paramref name="baseId"/> is already used — readable Ids stay unique when adding several of the same kind (e.g. multiple mascots).</summary>
    private string MakeUniqueActorId(string baseId)
    {
        if (_layout.Actors.All(a => a.Id != baseId))
        {
            return baseId;
        }
        int suffix = 2;
        while (_layout.Actors.Any(a => a.Id == $"{baseId}_{suffix}"))
        {
            suffix++;
        }
        return $"{baseId}_{suffix}";
    }

    private void BrowseSpriteSheet_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "PNG resimleri (*.png)|*.png" };
        if (dialog.ShowDialog() == true)
        {
            var relative = Path.GetRelativePath(_layoutBaseDir, dialog.FileName);
            SpriteSheetPathBox.Text = relative;
        }
    }

    /// <summary>
    /// Loads a designer's Asset Pack Editor export (.json + sibling .png) directly onto the
    /// selected actor — the only supported way to change an actor's states/frames in this editor.
    /// See 03_worklog.md: "statelere müdahele edilmesi bizim işimize gelmeyecektir" — states/frames
    /// are the Asset Pack Editor's job, not this one's.
    /// </summary>
    private void ImportAssetPack_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedActor is null)
        {
            return;
        }

        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Asset Pack (*.apkg)|*.apkg" };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        LoadedAssetPack pack;
        try
        {
            // Validates + decrypts in memory — see AssetPackCrypto. Never writes a plain PNG to
            // disk; the .apkg file itself is what gets referenced/copied below.
            pack = AssetPackStore.Load(dialog.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Paket okunamadı: {ex.Message}", "Asset Paketi İçe Aktar", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        var importedDir = Path.Combine(_layoutBaseDir, "assets", "imported");
        Directory.CreateDirectory(importedDir);
        var destPath = Path.Combine(importedDir, Path.GetFileName(dialog.FileName));
        File.Copy(dialog.FileName, destPath, overwrite: true);

        _selectedActor.SpriteSheetPath = Path.GetRelativePath(_layoutBaseDir, destPath);
        _selectedActor.States = pack.Manifest.States;

        // Existing trigger bindings may reference state names that no longer exist in the new
        // pack — leave them as-is (harmless: renderer falls back to the first state) but refresh
        // the dropdowns so the user can re-point them.
        SpriteSheetPathBox.Text = _selectedActor.SpriteSheetPath;
        RefreshThresholdsUi(_selectedActor.Trigger);
        RefreshKeyBindingsUi(_selectedActor.Trigger);
        var stateNames = _selectedActor.States.Select(s => s.Name).ToList();
        IdleStateCombo.ItemsSource = stateNames;
        IdleStateCombo.SelectedItem = _selectedActor.Trigger.IdleState;

        StatusText.Text = $"'{pack.Manifest.Name}' paketi içe aktarıldı ({stateNames.Count} state).";
    }

    private void NewScene_Click(object sender, RoutedEventArgs e)
    {
        if (_layout.Actors.Count > 0 &&
            MessageBox.Show("Ekrandaki tüm actor'lar temizlenecek (henüz kaydetmediysen kaybolur). Devam edilsin mi?",
                "Yeni Sahne", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        _layout.Actors.Clear();
        _selectedActor = null;
        RefreshActorsList();
        RebuildCanvasVisuals();
        LoadActorIntoForm();
        SceneNameBox.Text = "";
        StatusText.Text = "Yeni (boş) sahne — Kaydet'e basmadan önce bir isim yaz.";
    }

    private void DeleteScene_Click(object sender, RoutedEventArgs e)
    {
        var sceneName = SceneNameBox.Text.Trim();
        var allScenes = SceneManager.ListSceneNames();

        if (sceneName.Length == 0 || !allScenes.Contains(sceneName))
        {
            MessageBox.Show("Silinecek kayıtlı bir sahne adı gir (önce Kaydet ile kaydetmiş olmalısın).", "Sahneyi Sil", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (allScenes.Count <= 1)
        {
            MessageBox.Show("Son kalan sahne silinemez.", "Sahneyi Sil", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (MessageBox.Show($"'{sceneName}' sahnesini silmek istediğine emin misin?", "Sahneyi Sil", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        SceneManager.DeleteScene(sceneName);
        SceneDeleted?.Invoke();
        Close();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var sceneName = SceneNameBox.Text.Trim();
        if (sceneName.Length == 0)
        {
            System.Windows.MessageBox.Show("Sahne adı boş olamaz.", "Kaydet", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        SceneManager.SaveAsScene(_layout, sceneName);
        StatusText.Text = $"'{sceneName}' sahnesi olarak kaydedildi: {DateTime.Now:HH:mm:ss}";
        LayoutSaved?.Invoke();
    }
}
