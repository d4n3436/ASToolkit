using System.Diagnostics;
using System.Windows.Input;
using ASToolkit.Engine;
using ASToolkit.Gui.Core;
using ASToolkit.Gui.Models;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;

namespace ASToolkit.Gui.Controls;

/// <summary>
/// Represents a control showing an engine map that can be zoomed, dragged and animated, with the overlays of the level drawn over it.
/// </summary>
public sealed class MapCanvas : Control
{
    public static readonly StyledProperty<Map?> MapProperty = AvaloniaProperty.Register<MapCanvas, Map?>(nameof(Map));

    public static readonly StyledProperty<Lock?> MapLockProperty = AvaloniaProperty.Register<MapCanvas, Lock?>(nameof(MapLock));

    public static readonly StyledProperty<bool> AnimateProperty = AvaloniaProperty.Register<MapCanvas, bool>(nameof(Animate), true);

    public static readonly StyledProperty<MapOverlay?> OverlayProperty = AvaloniaProperty.Register<MapCanvas, MapOverlay?>(nameof(Overlay));

    public static readonly StyledProperty<IReadOnlyList<HelperMarker>> HelpersProperty = AvaloniaProperty.Register<MapCanvas, IReadOnlyList<HelperMarker>>(nameof(Helpers), []);

    public static readonly StyledProperty<bool> ShowHelpersProperty = AvaloniaProperty.Register<MapCanvas, bool>(nameof(ShowHelpers));

    public static readonly StyledProperty<bool> ShowScriptMarkersProperty = AvaloniaProperty.Register<MapCanvas, bool>(nameof(ShowScriptMarkers));

    public static readonly StyledProperty<bool> ShowRouteProperty = AvaloniaProperty.Register<MapCanvas, bool>(nameof(ShowRoute));

    public static readonly StyledProperty<ICommand?> HoverCommandProperty = AvaloniaProperty.Register<MapCanvas, ICommand?>(nameof(HoverCommand));

    public static readonly StyledProperty<ICommand?> SelectCommandProperty = AvaloniaProperty.Register<MapCanvas, ICommand?>(nameof(SelectCommand));
    private const double ZoomStep = 1.25;
    private const double MaxZoom = 16;
    private const double ClickDistance = 4;
    private static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(40);

    private readonly DispatcherTimer _timer;
    private readonly Lock _ownLock = new();
    private readonly Stopwatch _clock = new();
    private readonly SemaphoreSlim _redraw = new(0, 1);
    private double _zoom = 1;
    private Point _offset;
    private Point? _pressed;
    private Point _lastPointer;
    private bool _attached;
    private AnimatedMapImage? _rendering;
    private readonly AsyncRelayCommand _renderLoop;
    private AnimatedMapImage? _image;

    public MapCanvas()
    {
        ClipToBounds = true;
        Focusable = true;
        _timer = new DispatcherTimer { Interval = TickInterval };
        _timer.Tick += (_, _) => RequestRedraw();
        _renderLoop = new AsyncRelayCommand(RunRenderLoopAsync);
    }

    /// <summary>
    /// Gets or sets the map shown.
    /// </summary>
    public Map? Map
    {
        get => GetValue(MapProperty);
        set => SetValue(MapProperty, value);
    }

    /// <summary>
    /// Gets or sets the lock held while the map is stepped or drawn.
    /// </summary>
    public Lock? MapLock
    {
        get => GetValue(MapLockProperty);
        set => SetValue(MapLockProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the map is animated while it's shown.
    /// </summary>
    public bool Animate
    {
        get => GetValue(AnimateProperty);
        set => SetValue(AnimateProperty, value);
    }

    /// <summary>
    /// Gets or sets what is drawn over the map.
    /// </summary>
    public MapOverlay? Overlay
    {
        get => GetValue(OverlayProperty);
        set => SetValue(OverlayProperty, value);
    }

    /// <summary>
    /// Gets or sets the markers of the helper sprites.
    /// </summary>
    public IReadOnlyList<HelperMarker> Helpers
    {
        get => GetValue(HelpersProperty);
        set => SetValue(HelpersProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether helper sprites are displayed.
    /// </summary>
    public bool ShowHelpers
    {
        get => GetValue(ShowHelpersProperty);
        set => SetValue(ShowHelpersProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the script events and their trigger areas are drawn.
    /// </summary>
    public bool ShowScriptMarkers
    {
        get => GetValue(ShowScriptMarkersProperty);
        set => SetValue(ShowScriptMarkersProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the tour or the quest order of the level is drawn.
    /// </summary>
    public bool ShowRoute
    {
        get => GetValue(ShowRouteProperty);
        set => SetValue(ShowRouteProperty, value);
    }

    /// <summary>
    /// Gets or sets the command run with the <see cref="MapPoint"/> under the pointer when it moves.
    /// </summary>
    public ICommand? HoverCommand
    {
        get => GetValue(HoverCommandProperty);
        set => SetValue(HoverCommandProperty, value);
    }

    /// <summary>
    /// Gets or sets the command run with the <see cref="MapPoint"/> that is clicked.
    /// </summary>
    public ICommand? SelectCommand
    {
        get => GetValue(SelectCommandProperty);
        set => SetValue(SelectCommandProperty, value);
    }

    /// <summary>
    /// Zooms and moves the view so the whole map fits.
    /// </summary>
    public void Fit()
    {
        if (Map is null || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        var size = Map.Size;

        _zoom = Math.Min(Bounds.Width / size.Width, Bounds.Height / size.Height);
        _offset = new Point((size.Width - Bounds.Width / _zoom) / 2, (size.Height - Bounds.Height / _zoom) / 2);
        OnViewChanged();
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Black, new Rect(Bounds.Size));
        if (Map is null)
        {
            return;
        }

        if (_image is not null)
        {
            using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = _zoom > 1 ? BitmapInterpolationMode.None : BitmapInterpolationMode.HighQuality, EdgeMode = EdgeMode.Aliased }))
            using (context.PushTransform(Matrix.CreateTranslation(-_offset.X, -_offset.Y) * Matrix.CreateScale(_zoom, _zoom)))
            {
                _image.Draw(context);
            }
        }

        DrawOverlay(context);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == MapProperty)
        {
            if (_image != _rendering)
            {
                _image?.Dispose();
            }

            _image = Map is null ? null : new AnimatedMapImage(Map);
            _clock.Restart();
            Fit();
            UpdateTimer();
        }
        else if (change.Property == OverlayProperty || change.Property == HelpersProperty || change.Property == ShowHelpersProperty || change.Property == ShowScriptMarkersProperty
                 || change.Property == ShowRouteProperty)
        {
            InvalidateVisual();
        }
        else if (change.Property == AnimateProperty)
        {
            UpdateTimer();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        if (_renderLoop.ExecutionTask is null)
        {
            _renderLoop.Execute(null);
        }

        RequestRedraw();
        UpdateTimer();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _attached = false;
        _timer.Stop();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (e.PreviousSize.Width <= 0 || e.PreviousSize.Height <= 0)
        {
            Fit();
        }

        OnViewChanged();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (Map is null || e.Delta.Y == 0)
        {
            return;
        }

        var anchor = e.GetPosition(this);
        var mapAnchor = ToMap(anchor);
        var size = Map.Size;
        double fit = Math.Min(Bounds.Width / Math.Max(1, size.Width), Bounds.Height / Math.Max(1, size.Height));
        _zoom = Math.Clamp(e.Delta.Y > 0 ? _zoom * ZoomStep : _zoom / ZoomStep, Math.Min(fit / 2, 1), MaxZoom);
        _offset = new Point(mapAnchor.X - anchor.X / _zoom, mapAnchor.Y - anchor.Y / _zoom);
        OnViewChanged();
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _pressed = e.GetPosition(this);
            _lastPointer = _pressed.Value;
            e.Pointer.Capture(this);
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var position = e.GetPosition(this);
        if (_pressed is not null)
        {
            _offset -= (position - _lastPointer) / _zoom;
            _lastPointer = position;
            OnViewChanged();
        }

        RunCommand(HoverCommand, position);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_pressed is null)
        {
            return;
        }

        var pressed = _pressed.Value;
        var position = e.GetPosition(this);
        _pressed = null;
        e.Pointer.Capture(null);
        if (Math.Abs(position.X - pressed.X) + Math.Abs(position.Y - pressed.Y) < ClickDistance)
        {
            RunCommand(SelectCommand, position);
        }
    }

    private void RunCommand(ICommand? command, Point position)
    {
        var mapPosition = ToMap(position);
        var point = new MapPoint(new System.Drawing.Point((int)Math.Floor(mapPosition.X), (int)Math.Floor(mapPosition.Y)), _zoom);
        if (command?.CanExecute(point) == true)
        {
            command.Execute(point);
        }
    }

    private void DrawOverlay(DrawingContext context)
    {
        var painter = new OverlayPainter(context, point => ToView(new Point(point.X, point.Y)), new Rect(Bounds.Size), _zoom);
        if (ShowRoute && Overlay is not null)
        {
            painter.DrawRoute(Overlay);
        }

        if (ShowScriptMarkers && Overlay is not null)
        {
            painter.DrawMarkers(Overlay.Logic.Markers);
        }

        if (ShowHelpers)
        {
            painter.DrawHelpers(Helpers);
        }
    }

    private void UpdateTimer()
    {
        if (Animate && Map is not null && _attached)
        {
            _timer.Start();
        }
        else
        {
            _timer.Stop();
        }
    }

    private void OnViewChanged()
    {
        InvalidateVisual();
        RequestRedraw();
    }

    private void RequestRedraw()
    {
        if (_redraw.CurrentCount == 0)
        {
            _redraw.Release();
        }
    }

    private async Task RunRenderLoopAsync()
    {
        while (true)
        {
            await _redraw.WaitAsync();
            if (_image is not null && Bounds is { Width: > 0, Height: > 0 })
            {
                await RenderAsync(_image);
            }
        }
    }

    private async Task RenderAsync(AnimatedMapImage image)
    {
        int elapsed = Animate ? (int)_clock.ElapsedMilliseconds : 0;
        _clock.Restart();
        var topLeft = ToMap(default);
        var bottomRight = ToMap(new Point(Bounds.Width, Bounds.Height));
        var view = System.Drawing.Rectangle.FromLTRB((int)Math.Floor(topLeft.X), (int)Math.Floor(topLeft.Y), (int)Math.Ceiling(bottomRight.X), (int)Math.Ceiling(bottomRight.Y));
        var mapLock = MapLock ?? _ownLock;
        _rendering = image;
        try
        {
            bool isRendered = await Task.Run(() =>
            {
                lock (mapLock)
                {
                    image.Advance(elapsed);
                    return image.Render(view);
                }
            });

            if (isRendered && image == _image)
            {
                InvalidateVisual();
            }
        }
        finally
        {
            _rendering = null;
            if (image != _image)
            {
                image.Dispose();
            }
        }
    }

    private Point ToView(Point point) => new((point.X - _offset.X) * _zoom, (point.Y - _offset.Y) * _zoom);

    private Point ToMap(Point point) => new(point.X / _zoom + _offset.X, point.Y / _zoom + _offset.Y);
}
