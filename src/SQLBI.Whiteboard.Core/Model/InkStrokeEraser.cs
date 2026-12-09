using SQLBI.Whiteboard.Core.Geometry;

namespace SQLBI.Whiteboard.Core.Model;

/// <summary>
/// Splits ink where a circular eraser touches the stroke, leaving separate
/// fragments outside the eraser.
/// </summary>
public static class InkStrokeEraser
{
    private const double MinimumSampleSpacing = 1.5;
    private const int MinimumPointsPerFragment = 2;

    public static IReadOnlyList<InkStrokeObject> Erase(
        InkStrokeObject stroke,
        PointD center,
        double radius)
    {
        ArgumentNullException.ThrowIfNull(stroke);
        if (radius <= 0 || stroke.Points.Count == 0)
        {
            return [stroke];
        }

        var radiusSquared = radius * radius;
        var spacing = Math.Max(MinimumSampleSpacing, radius / 3);
        var samples = SampleStroke(stroke.Points, spacing);
        if (samples.Count == 0)
        {
            return [];
        }

        var kept = new bool[samples.Count];
        for (var index = 0; index < samples.Count; index++)
        {
            kept[index] = DistanceSquared(samples[index].Position, center) > radiusSquared;
        }

        var fragments = new List<IReadOnlyList<InkPoint>>();
        var run = new List<InkPoint>();
        for (var index = 0; index < samples.Count; index++)
        {
            if (kept[index])
            {
                run.Add(samples[index]);
                continue;
            }

            if (run.Count >= MinimumPointsPerFragment)
            {
                fragments.Add(run.ToArray());
            }

            run = [];
        }

        if (run.Count >= MinimumPointsPerFragment)
        {
            fragments.Add(run.ToArray());
        }

        if (kept.All(value => value))
        {
            return [stroke];
        }

        if (fragments.Count == 0)
        {
            return [];
        }

        return fragments
            .Select(points => InkStrokeObject.Create(
                points,
                stroke.Style,
                stroke.ZIndex,
                containerId: stroke.ContainerId))
            .ToArray();
    }

    private static List<InkPoint> SampleStroke(IReadOnlyList<InkPoint> points, double spacing)
    {
        var samples = new List<InkPoint> { points[0] };
        for (var index = 1; index < points.Count; index++)
        {
            var start = points[index - 1];
            var end = points[index];
            var deltaX = end.Position.X - start.Position.X;
            var deltaY = end.Position.Y - start.Position.Y;
            var length = Math.Sqrt((deltaX * deltaX) + (deltaY * deltaY));
            var steps = Math.Max(1, (int)Math.Ceiling(length / spacing));
            for (var step = 1; step <= steps; step++)
            {
                var t = step / (double)steps;
                samples.Add(Interpolate(start, end, t));
            }
        }

        return samples;
    }

    private static InkPoint Interpolate(InkPoint start, InkPoint end, double t)
    {
        return new InkPoint(
            new PointD(
                start.Position.X + ((end.Position.X - start.Position.X) * t),
                start.Position.Y + ((end.Position.Y - start.Position.Y) * t)),
            start.Pressure + (float)((end.Pressure - start.Pressure) * t),
            (long)(start.Timestamp + ((end.Timestamp - start.Timestamp) * t)));
    }

    private static double DistanceSquared(PointD first, PointD second)
    {
        var deltaX = first.X - second.X;
        var deltaY = first.Y - second.Y;
        return (deltaX * deltaX) + (deltaY * deltaY);
    }
}