using SQLBI.Whiteboard.Core.Geometry;

namespace SQLBI.Whiteboard.Core.Viewport;

public sealed class Camera2D
{
    /// <summary>
    /// 100% is the geometric midpoint. The far end is 300%.
    /// </summary>
    public const double MinimumZoom = 1d / 3;
    public const double MaximumZoom = 3;
    public const double ZoomStep = 1.4142135623730951;

    /// <summary>
    /// A zoom change that passes through 100%, or that comes within a small
    /// step of it while moving toward it, stops at 100%.
    /// </summary>
    public static double StopAtHundredPercent(double current, double requested)
    {
        if (!double.IsFinite(current) || !double.IsFinite(requested))
        {
            return 1;
        }

        requested = Math.Clamp(requested, MinimumZoom, MaximumZoom);
        if ((current < 1 && requested >= 1) || (current > 1 && requested <= 1))
        {
            return 1;
        }

        var movingTowardHundred = (requested - current) * (1 - current) > 0;
        if (movingTowardHundred && Math.Abs(requested - 1) <= 0.03)
        {
            return 1;
        }

        return requested;
    }

    public PointD Center { get; private set; }
    public double Zoom { get; private set; } = 1;
    public double ViewportWidth { get; private set; } = 1;
    public double ViewportHeight { get; private set; } = 1;

    public RectD VisibleWorldBounds
    {
        get
        {
            var topLeft = ScreenToWorld(new PointD(0, 0));
            var bottomRight = ScreenToWorld(new PointD(ViewportWidth, ViewportHeight));
            return new RectD(
                topLeft.X,
                topLeft.Y,
                bottomRight.X - topLeft.X,
                bottomRight.Y - topLeft.Y);
        }
    }

    public void Resize(double width, double height)
    {
        ViewportWidth = Math.Max(1, width);
        ViewportHeight = Math.Max(1, height);
    }

    public PointD WorldToScreen(PointD world) => new(
        ((world.X - Center.X) * Zoom) + (ViewportWidth / 2),
        ((world.Y - Center.Y) * Zoom) + (ViewportHeight / 2));

    public PointD ScreenToWorld(PointD screen) => new(
        ((screen.X - (ViewportWidth / 2)) / Zoom) + Center.X,
        ((screen.Y - (ViewportHeight / 2)) / Zoom) + Center.Y);

    public void PanByScreenDelta(PointD screenDelta)
    {
        Center = new PointD(
            Center.X - (screenDelta.X / Zoom),
            Center.Y - (screenDelta.Y / Zoom));
    }

    public void ZoomAt(PointD screenAnchor, double requestedZoom)
    {
        var worldAnchor = ScreenToWorld(screenAnchor);
        Zoom = Math.Clamp(requestedZoom, MinimumZoom, MaximumZoom);
        var worldAfterZoom = ScreenToWorld(screenAnchor);
        Center += worldAnchor - worldAfterZoom;
    }

    public void Frame(RectD worldBounds, double paddingFraction = 0.04)
    {
        if (paddingFraction is < 0 or >= 0.5)
        {
            throw new ArgumentOutOfRangeException(nameof(paddingFraction));
        }

        var usableWidth = ViewportWidth * (1 - (2 * paddingFraction));
        var usableHeight = ViewportHeight * (1 - (2 * paddingFraction));
        var requestedZoom = Math.Min(
            usableWidth / Math.Max(0.000001, worldBounds.Width),
            usableHeight / Math.Max(0.000001, worldBounds.Height));

        Center = worldBounds.Center;
        Zoom = Math.Clamp(requestedZoom, MinimumZoom, MaximumZoom);
    }

    public void Reset()
    {
        Center = new PointD(0, 0);
        Zoom = 1;
    }

    /// <summary>
    /// Puts the camera back where a restored session left it. The zoom is clamped rather
    /// than trusted, because it arrives from a file that anything could have written.
    /// </summary>
    public void Restore(PointD center, double zoom)
    {
        if (double.IsNaN(center.X) || double.IsNaN(center.Y) || double.IsNaN(zoom))
        {
            return;
        }

        Center = center;
        Zoom = Math.Clamp(zoom, MinimumZoom, MaximumZoom);
    }
}
