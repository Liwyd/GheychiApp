using Avalonia;
using Avalonia.Input;
using Avalonia.Interactivity;
using Gheychi.App.Theming;

namespace Gheychi.App.Controls;

public partial class ChatView
{
    public static readonly DirectProperty<ChatView, double> ZoomBodySizeProperty =
        AvaloniaProperty.RegisterDirect<ChatView, double>(nameof(ZoomBodySize), view => view.ZoomBodySize);

    private double _zoomBodySize = MessageAppearance.ChatBodySize;
    public double ZoomBodySize
    {
        get => _zoomBodySize;
        private set
        {
            SetAndRaise(ZoomBodySizeProperty, ref _zoomBodySize, value);
            ZoomLineHeight = value * 23 / 16;
        }
    }

    public static readonly DirectProperty<ChatView, double> ZoomLineHeightProperty =
        AvaloniaProperty.RegisterDirect<ChatView, double>(nameof(ZoomLineHeight), view => view.ZoomLineHeight);

    private double _zoomLineHeight = MessageAppearance.ChatLineHeight;
    public double ZoomLineHeight
    {
        get => _zoomLineHeight;
        private set => SetAndRaise(ZoomLineHeightProperty, ref _zoomLineHeight, value);
    }

    private readonly Dictionary<IPointer, Point> _zoomTouches = new();
    private double _pinchDistance;
    private double _pinchSize;
    private bool _pinching;

    private void InitChatZoom()
    {
        MessagesList.AddHandler(PointerPressedEvent, ZoomPressed, RoutingStrategies.Tunnel, true);
        MessagesList.AddHandler(PointerMovedEvent, ZoomMoved, RoutingStrategies.Tunnel, true);
        MessagesList.AddHandler(PointerReleasedEvent, ZoomReleased, RoutingStrategies.Tunnel, true);
        MessagesList.AddHandler(PointerCaptureLostEvent, (_, e) => EndZoomTouch(e.Pointer), RoutingStrategies.Tunnel, true);
    }

    private void ZoomPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Touch) return;
        _zoomTouches[e.Pointer] = e.GetPosition(MessagesList);
        if (_zoomTouches.Count == 2)
        {
            _pinchDistance = TouchDistance();
            _pinchSize = ZoomBodySize;
            _pinching = _pinchDistance > 0;
            e.Handled = _pinching;
        }
    }

    private double TouchDistance()
    {
        var points = _zoomTouches.Values.Take(2).ToArray();
        return points.Length == 2 ? Point.Distance(points[0], points[1]) : 0;
    }

    private void ZoomMoved(object? sender, PointerEventArgs e)
    {
        if (!_zoomTouches.ContainsKey(e.Pointer)) return;
        _zoomTouches[e.Pointer] = e.GetPosition(MessagesList);
        if (!_pinching || _zoomTouches.Count != 2 || _pinchDistance <= 0) return;
        var baseline = MessageAppearance.ChatBodySize;
        ZoomBodySize = Math.Clamp(_pinchSize * TouchDistance() / _pinchDistance, baseline * 0.75, baseline * 2);
        _pressMoved = true;
        e.Handled = true;
    }

    private void ZoomReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_pinching) e.Handled = true;
        EndZoomTouch(e.Pointer);
    }

    private void EndZoomTouch(IPointer pointer)
    {
        _zoomTouches.Remove(pointer);
        if (_zoomTouches.Count < 2) _pinching = false;
    }
}
