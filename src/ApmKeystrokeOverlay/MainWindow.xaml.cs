using System.Linq;
using System.Windows;
using System.Windows.Interop;
using ApmKeystrokeOverlay.Actors;
using ApmKeystrokeOverlay.Apm;
using ApmKeystrokeOverlay.Input;
using ApmKeystrokeOverlay.Native;
using ApmKeystrokeOverlay.Rendering;
using SkiaSharp.Views.Desktop;

namespace ApmKeystrokeOverlay;

/// <summary>
/// The transparent, topmost-toggleable overlay window. Hosts the SKElement canvas and owns the
/// composition root: listener -> aggregator -> renderer wiring (see 01_discussion.md architecture).
/// </summary>
public partial class MainWindow : Window
{
    private IInputListener? _listener;
    private ApmAggregator? _aggregator;
    private OverlayRenderer? _renderer;
    private LayoutDefinition? _layout;
    private DateTime _lastRenderTimeUtc;
    private LayoutEditor.LayoutEditorWindow? _layoutEditorWindow;
    private int _debugEventCount;
    private bool _initialized;
    private ApmSettings? _apmSettings;
    private ApmSettingsWindow? _apmSettingsWindow;

    public MainWindow()
    {
        InitializeComponent();

        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        // Full click-through so the overlay never intercepts clicks meant for the game/desktop
        // underneath it — see 02_plan.md task 7 / feasibility table.
        var hwnd = new WindowInteropHelper(this).Handle;
        WindowInterop.MakeClickThrough(hwnd);
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (_initialized)
        {
            // WPF's Loaded event can fire more than once for a Window (e.g. certain WindowState/
            // DPI transitions). Without this guard we'd create a second global hook + aggregator
            // on top of the first, silently double-counting every real key/click — reported as
            // "basma ve bırakma iki kez sayıyor gibi" during MVP testing.
            return;
        }
        _initialized = true;

        Native.DebugConsole.AttachIfEnabled();

        DefaultAssetGenerator.EnsureBuiltInAssetsExist();
        _layout = SceneManager.LoadActiveScene();
        _apmSettings = ApmSettingsStore.LoadOrDefault(AppPaths.ApmSettingsPath);

        _renderer = new OverlayRenderer(_layout, AppPaths.AppDataRoot);
        _listener = new SharpHookInputListener();
        _aggregator = new ApmAggregator(_listener, _apmSettings);

        _listener.EventCaptured += evt =>
        {
            _renderer.OnRawEvent(evt);
            if (Native.DebugConsole.IsEnabled)
            {
                _debugEventCount++;
                Console.WriteLine($"[debug] event #{_debugEventCount}: {evt.Kind} {evt.Code} @ {evt.TimestampUtc:HH:mm:ss.fff}");
            }
        };
        _aggregator.ApmUpdated += apm =>
        {
            _renderer.OnApmUpdated(apm);
            if (Native.DebugConsole.IsEnabled)
            {
                Console.WriteLine($"[debug] APM = {apm:F1}");
            }
        };

        _listener.Start();

        _lastRenderTimeUtc = DateTime.UtcNow;
        System.Windows.Media.CompositionTarget.Rendering += OnCompositionRendering;

        TrayIcon.Icon = System.Drawing.SystemIcons.Application;
    }

    private void OnCompositionRendering(object? sender, EventArgs e) => SkiaCanvas.InvalidateVisual();

    private void SkiaCanvas_PaintSurface(object? sender, SKPaintSurfaceEventArgs e)
    {
        var now = DateTime.UtcNow;
        var delta = now - _lastRenderTimeUtc;
        _lastRenderTimeUtc = now;

        _renderer?.Render(e.Surface.Canvas, delta);
    }

    private void AlwaysOnTopMenuItem_Click(object sender, RoutedEventArgs e) =>
        Topmost = ((System.Windows.Controls.MenuItem)sender).IsChecked;

    private void OpenLayoutEditor_Click(object sender, RoutedEventArgs e)
    {
        if (_layout is null || _listener is null)
        {
            return; // not loaded yet (OnLoaded hasn't run) — shouldn't happen once the tray menu is usable
        }

        if (_layoutEditorWindow is null || !_layoutEditorWindow.IsLoaded)
        {
            // Share the SAME LayoutDefinition instance the running overlay renders from — not a
            // fresh copy loaded from disk. Position/size/trigger edits (including live dragging)
            // then show up in the overlay immediately, no save needed. Reported as "editörde yer
            // değiştirdim gözükmüyor" during MVP testing — root cause was two separate in-memory
            // copies that never reconciled.
            // Also shares the running IInputListener so the editor's "Yakala" key-code-capture
            // button doesn't need a second global hook.
            _layoutEditorWindow = new LayoutEditor.LayoutEditorWindow(_layout, AppPaths.AppDataRoot, SceneManager.GetActiveSceneName(), _listener);
            _layoutEditorWindow.LayoutSaved += RebuildRendererFromCurrentLayout;
            _layoutEditorWindow.SceneDeleted += () =>
            {
                _layout = SceneManager.LoadActiveScene();
                RebuildRendererFromCurrentLayout();
            };
        }

        _layoutEditorWindow.Show();
        _layoutEditorWindow.Activate();
    }

    /// <summary>
    /// Structural changes (new/removed actors, changed spritesheet paths) need the renderer's
    /// spritesheet cache rebuilt — position/size/trigger changes already show up live since the
    /// editor mutates the same LayoutDefinition instance the renderer reads every frame.
    /// </summary>
    private void RebuildRendererFromCurrentLayout()
    {
        if (_layout is null)
        {
            return;
        }
        _renderer?.Dispose();
        _renderer = new OverlayRenderer(_layout, AppPaths.AppDataRoot);
    }

    private void TrayMenu_Opened(object sender, RoutedEventArgs e)
    {
        var menu = (System.Windows.Controls.ContextMenu)sender;
        if (menu.Items.OfType<System.Windows.Controls.MenuItem>().FirstOrDefault(m => m.Name == "ScenesMenuItem")
            is not System.Windows.Controls.MenuItem scenesMenu)
        {
            return;
        }

        scenesMenu.Items.Clear();
        var activeScene = SceneManager.GetActiveSceneName();
        foreach (var sceneName in SceneManager.ListSceneNames())
        {
            var item = new System.Windows.Controls.MenuItem
            {
                Header = sceneName,
                IsCheckable = true,
                IsChecked = sceneName == activeScene,
            };
            item.Click += (_, _) => SwitchToScene(sceneName);
            scenesMenu.Items.Add(item);
        }
    }

    /// <summary>Switches the running overlay to a different saved scene (closes the editor first — it holds a reference into the old scene's LayoutDefinition).</summary>
    private void SwitchToScene(string sceneName)
    {
        if (sceneName == SceneManager.GetActiveSceneName())
        {
            return;
        }

        _layoutEditorWindow?.Close();
        _layoutEditorWindow = null;

        _layout = SceneManager.LoadScene(sceneName);
        SceneManager.SetActiveSceneName(sceneName);
        RebuildRendererFromCurrentLayout();
    }

    private void OpenApmSettings_Click(object sender, RoutedEventArgs e)
    {
        if (_apmSettings is null)
        {
            return;
        }

        if (_apmSettingsWindow is null || !_apmSettingsWindow.IsLoaded)
        {
            // Same shared-instance pattern as the Layout Editor: mutate the live ApmSettings the
            // aggregator already holds a reference to, so changes take effect immediately.
            _apmSettingsWindow = new ApmSettingsWindow(_apmSettings, AppPaths.ApmSettingsPath);
        }

        _apmSettingsWindow.Show();
        _apmSettingsWindow.Activate();
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Application.Current.Shutdown();

    private void OnClosed(object? sender, EventArgs e)
    {
        System.Windows.Media.CompositionTarget.Rendering -= OnCompositionRendering;
        _listener?.Dispose();
        _aggregator?.Dispose();
        _renderer?.Dispose();
        TrayIcon.Dispose();
    }
}
