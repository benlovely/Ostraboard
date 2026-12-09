using SQLBI.Whiteboard.Core.Commands;
using SQLBI.Whiteboard.Core.Geometry;
using SQLBI.Whiteboard.Core.Model;

namespace SQLBI.Whiteboard.Core.SmokeTests;

internal static class EraserSmokeTests
{
    public static void Run()
    {
        var style = PenStyle.Default;
        var horizontal = InkStrokeObject.Create(
        [
            new InkPoint(new PointD(0, 0), 0.5f, 0),
            new InkPoint(new PointD(100, 0), 0.5f, 1),
        ],
            style,
            zIndex: 0);

        var middleGone = InkStrokeEraser.Erase(horizontal, new PointD(50, 0), radius: 8);
        Assert(middleGone.Count == 2,
            "Erasing the middle of a stroke should leave two fragments.");
        Assert(middleGone.All(fragment => fragment.Points.Count >= 2),
            "Each ink fragment needs at least two points.");

        var untouched = InkStrokeEraser.Erase(horizontal, new PointD(50, 40), radius: 5);
        Assert(untouched is [var single] && single.Id == horizontal.Id,
            "A miss inside the stroke bounds should leave the stroke unchanged.");

        var removed = InkStrokeEraser.Erase(horizontal, new PointD(50, 0), radius: 60);
        Assert(removed.Count == 0, "A wide eraser pass should remove the stroke entirely.");

        var document = new BoardDocument();
        document.AddObject(horizontal);
        var history = new CommandHistory();
        var after = InkStrokeEraser.Erase(horizontal, new PointD(50, 0), radius: 10);
        var command = new SplitInkStrokeCommand(horizontal, after);
        history.Execute(command, document);
        Assert(document.Objects.OfType<InkStrokeObject>().Count() == after.Count,
            "Splitting a stroke should replace it with its fragments on the board.");
        history.Undo(document);
        Assert(document.Objects.OfType<InkStrokeObject>().Single().Id == horizontal.Id,
            "Undo should restore the original stroke.");

        var dynamics = new EraserSizeDynamics();
        dynamics.Reset(new PointD(0, 0));
        AssertNear(EraserSizeDynamics.BaseScreenRadius, dynamics.Advance(new PointD(0, 0)),
            "A stationary eraser should stay at the default radius.");
        AssertNear(EraserSizeDynamics.BaseScreenRadius, dynamics.CurrentScreenRadius,
            "Hover feedback must not enlarge the eraser without pen-down samples.");

        var deadZone = EraserSizeDynamics.GrowthDeadZoneStraightPixels;
        var jiggle = new EraserSizeDynamics();
        jiggle.Reset(new PointD(0, 0));
        var wiggleSpan = deadZone / 4;
        for (var index = 0; index < 30; index++)
        {
            Thread.Sleep(5);
            jiggle.Advance(new PointD(index % 2 == 0 ? wiggleSpan : 0, 0));
        }

        AssertNear(
            EraserSizeDynamics.BaseScreenRadius,
            jiggle.CurrentScreenRadius,
            "Jiggling inside the sliding dead zone must not grow the eraser.");

        var stepPixels = Math.Max(
            EraserSizeDynamics.FullGrowthSpeedPixelsPerSecond * 0.008,
            deadZone / 24);
        var legPixels = deadZone + stepPixels * 12;
        var zigzag = new[] { 0d, legPixels, 0, legPixels, 0, legPixels };
        foreach (var x in zigzag)
        {
            Thread.Sleep(8);
            dynamics.Advance(new PointD(x, 0));
        }

        Thread.Sleep(8);
        var grown = dynamics.Advance(new PointD(legPixels / 2, 0));
        Assert(grown >= EraserSizeDynamics.BaseScreenRadius * EraserSizeDynamics.MaximumScale * 0.85,
            "Rapid back-and-forth motion should grow the eraser toward its six-fold maximum.");
        Assert(grown <= EraserSizeDynamics.BaseScreenRadius * EraserSizeDynamics.MaximumScale + 0.01,
            "The eraser cursor should not exceed six times its default size.");

        var slowDynamics = new EraserSizeDynamics();
        slowDynamics.Reset(new PointD(0, 0));
        var slowStep = EraserSizeDynamics.FullGrowthSpeedPixelsPerSecond * 0.003;
        for (var position = 0d; position <= deadZone + slowStep * 4; position += slowStep)
        {
            Thread.Sleep(8);
            slowDynamics.Advance(new PointD(position, 0));
        }

        Thread.Sleep(8);
        slowDynamics.Advance(new PointD(0, 0));

        var fastDynamics = new EraserSizeDynamics();
        fastDynamics.Reset(new PointD(0, 0));
        for (var position = 0d; position <= legPixels; position += stepPixels)
        {
            Thread.Sleep(8);
            fastDynamics.Advance(new PointD(position, 0));
        }

        Thread.Sleep(8);
        fastDynamics.Advance(new PointD(0, 0));

        Assert(fastDynamics.CurrentScreenRadius > slowDynamics.CurrentScreenRadius,
            "A faster straight leg before reversal should swell the eraser more.");

        var mediumDynamics = new EraserSizeDynamics();
        mediumDynamics.Reset(new PointD(0, 0));
        for (var position = 0d; position <= legPixels; position += stepPixels)
        {
            Thread.Sleep(8);
            mediumDynamics.Advance(new PointD(position, 0));
        }

        Thread.Sleep(8);
        mediumDynamics.Advance(new PointD(0, 0));
        var mediumRadius = mediumDynamics.CurrentScreenRadius;

        Thread.Sleep(150);
        for (var position = 0d; position <= deadZone + slowStep * 4; position += slowStep)
        {
            Thread.Sleep(8);
            mediumDynamics.Advance(new PointD(position, 0));
        }

        Thread.Sleep(8);
        mediumDynamics.Advance(new PointD(0, 0));
        Assert(
            mediumDynamics.CurrentScreenRadius < EraserSizeDynamics.BaseScreenRadius *
            EraserSizeDynamics.MaximumScale * 0.95,
            "A slow reversal after pausing should not apply a stale fast peak and jump to maximum size.");

        var grownRadius = dynamics.CurrentScreenRadius;
        Thread.Sleep(400);
        AssertNear(
            grownRadius,
            dynamics.CurrentScreenRadius,
            "A brief pause before changing direction should keep the enlarged eraser reach.");

        Thread.Sleep((int)EraserSizeDynamics.IdleResetMilliseconds + 50);
        var idleReset = dynamics.Advance(new PointD(legPixels + 2, 0));
        AssertNear(EraserSizeDynamics.BaseScreenRadius, idleReset,
            "One second without movement should return the eraser to its default reach.");

        dynamics.Clear();
        AssertNear(
            EraserSizeDynamics.BaseScreenRadius,
            dynamics.CurrentScreenRadius,
            "Clearing the gesture should reset the eraser reach.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void AssertNear(double expected, double actual, string message)
    {
        if (Math.Abs(expected - actual) > 0.01)
        {
            throw new InvalidOperationException($"{message} Expected {expected}, got {actual}.");
        }
    }
}