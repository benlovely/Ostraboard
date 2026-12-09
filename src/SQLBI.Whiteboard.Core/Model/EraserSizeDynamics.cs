using SQLBI.Whiteboard.Core.Geometry;

namespace SQLBI.Whiteboard.Core.Model;

/// <summary>
/// Grows the eraser reach while the pen is down, using peak speed on each
/// straight leg that ends in a direction reversal.
/// </summary>
public sealed class EraserSizeDynamics
{
    public const double BaseScreenRadius = 12;
    public const double MaximumScale = 6;

    /// <summary>
    /// The smallest on-screen eraser reach is a circle with this diameter.
    /// </summary>
    public static double MinimumEraserDiameterPixels => BaseScreenRadius * 2;

    /// <summary>
    /// Growth stays off until a straight pen-down stroke exceeds eight minimum
    /// diameters away from the sliding dead-zone anchor.
    /// </summary>
    public static double GrowthDeadZoneStraightPixels => 8 * MinimumEraserDiameterPixels;

    /// <summary>
    /// Brisk ink uses a few device-independent pixels per millisecond; this is
    /// the same order of magnitude as a comfortable pen stroke in screen space.
    /// </summary>
    public const double ReferenceDrawingSpeedPixelsPerSecond = 420;

    /// <summary>
    /// A direction change after a leg at about twice that speed should be able
    /// to swell the eraser to its maximum within a few passes.
    /// </summary>
    public const double FullGrowthSpeedPixelsPerSecond =
        ReferenceDrawingSpeedPixelsPerSecond * 2;

    /// <summary>
    /// Grown reach is held through short pauses and drops only after the pointer
    /// has been still for this long while erasing, or when the gesture ends.
    /// </summary>
    public const double IdleResetMilliseconds = 1_000;

    private const double MinimumSpeedPixelsPerSecond = 50;
    private const double AgitationGain = 0.464;
    private const double MinimumMovePixels = 0.5;
    private const double ReversalAlignmentThreshold = 0.4;
    private const double StraightAlignmentThreshold = 0.35;
    private const double PauseBreakSeconds = 0.1;
    private const double MinimumSpeedSampleSeconds = 0.008;
    private const double LegPeakDecayRatio = 0.5;

    private PointD? _lastScreen;
    private long _lastTimestamp;
    private long _lastMoveTimestamp;
    private PointD _lastVelocity;
    private bool _hasVelocity;
    private PointD _deadZoneAnchor;
    private bool _inDeadZone;
    private double _legPeakSpeed;
    private double _agitation;

    public double CurrentScreenRadius =>
        BaseScreenRadius * (1 + (_agitation * (MaximumScale - 1)));

    public void Reset(PointD screen)
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        _lastScreen = screen;
        _lastTimestamp = now;
        _lastMoveTimestamp = now;
        _lastVelocity = default;
        _hasVelocity = false;
        _deadZoneAnchor = screen;
        _inDeadZone = true;
        _legPeakSpeed = 0;
        _agitation = 0;
    }

    public void Clear()
    {
        _lastScreen = null;
        _hasVelocity = false;
        _inDeadZone = true;
        _legPeakSpeed = 0;
        _agitation = 0;
    }

    /// <summary>
    /// Samples pen-down movement and returns the eraser reach that should apply.
    /// </summary>
    public double Advance(PointD screen)
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        if (_lastScreen is { } last)
        {
            var idleMilliseconds = System.Diagnostics.Stopwatch
                .GetElapsedTime(_lastMoveTimestamp, now)
                .TotalMilliseconds;
            if (idleMilliseconds >= IdleResetMilliseconds)
            {
                _agitation = 0;
                _hasVelocity = false;
                _legPeakSpeed = 0;
                _deadZoneAnchor = screen;
                _inDeadZone = true;
            }

            var deltaX = screen.X - last.X;
            var deltaY = screen.Y - last.Y;
            var stepPixels = Math.Sqrt((deltaX * deltaX) + (deltaY * deltaY));
            var moved = stepPixels >= MinimumMovePixels;
            if (moved)
            {
                var elapsedSeconds = System.Diagnostics.Stopwatch
                    .GetElapsedTime(_lastTimestamp, now)
                    .TotalSeconds;
                if (elapsedSeconds > 0.00001)
                {
                    var afterPause = elapsedSeconds > PauseBreakSeconds;
                    if (afterPause)
                    {
                        _hasVelocity = false;
                        _legPeakSpeed = 0;
                    }

                    var speedElapsed = Math.Max(elapsedSeconds, MinimumSpeedSampleSeconds);
                    var velocity = new PointD(deltaX / speedElapsed, deltaY / speedElapsed);
                    if (_inDeadZone)
                    {
                        UpdateDeadZone(screen, velocity, afterPause);
                    }
                    else
                    {
                        TrackStraightLeg(screen, velocity, afterPause);
                    }

                    _lastVelocity = velocity;
                    _hasVelocity = true;
                }

                _lastMoveTimestamp = now;
            }
        }
        else
        {
            _lastMoveTimestamp = now;
            _deadZoneAnchor = screen;
            _inDeadZone = true;
        }

        _lastScreen = screen;
        _lastTimestamp = now;
        return CurrentScreenRadius;
    }

    private void UpdateDeadZone(PointD screen, PointD velocity, bool afterPause)
    {
        var offsetX = screen.X - _deadZoneAnchor.X;
        var offsetY = screen.Y - _deadZoneAnchor.Y;
        var straightPixels = Math.Sqrt((offsetX * offsetX) + (offsetY * offsetY));
        if (straightPixels >= GrowthDeadZoneStraightPixels &&
            IsAlignedWithStraightLeg(offsetX, offsetY, straightPixels, velocity))
        {
            _inDeadZone = false;
            _hasVelocity = false;
            _legPeakSpeed = 0;
            TrackStraightLeg(screen, velocity, afterPause: false);
            return;
        }

        if (ShouldSlideDeadZone(offsetX, offsetY, straightPixels, velocity))
        {
            _deadZoneAnchor = screen;
        }
    }

    private bool ShouldSlideDeadZone(
        double offsetX,
        double offsetY,
        double straightPixels,
        PointD velocity)
    {
        if (!_hasVelocity)
        {
            return false;
        }

        var speed = Math.Sqrt((velocity.X * velocity.X) + (velocity.Y * velocity.Y));
        var previousSpeed = Math.Sqrt(
            (_lastVelocity.X * _lastVelocity.X) + (_lastVelocity.Y * _lastVelocity.Y));
        if (speed < MinimumSpeedPixelsPerSecond || previousSpeed < MinimumSpeedPixelsPerSecond)
        {
            return false;
        }

        var turn = ((velocity.X * _lastVelocity.X) + (velocity.Y * _lastVelocity.Y)) /
                   Math.Max(1, speed * previousSpeed);
        if (turn < ReversalAlignmentThreshold)
        {
            return true;
        }

        if (straightPixels <= MinimumMovePixels)
        {
            return false;
        }

        var towardAnchor = ((velocity.X * offsetX) + (velocity.Y * offsetY)) /
                           Math.Max(1, speed * straightPixels);
        return towardAnchor < -StraightAlignmentThreshold;
    }

    private static bool IsAlignedWithStraightLeg(
        double offsetX,
        double offsetY,
        double straightPixels,
        PointD velocity)
    {
        var speed = Math.Sqrt((velocity.X * velocity.X) + (velocity.Y * velocity.Y));
        if (speed < MinimumSpeedPixelsPerSecond)
        {
            return false;
        }

        var alignment = ((velocity.X * offsetX) + (velocity.Y * offsetY)) /
                        Math.Max(1, speed * straightPixels);
        return alignment >= StraightAlignmentThreshold;
    }

    private void TrackStraightLeg(PointD screen, PointD velocity, bool afterPause)
    {
        if (afterPause)
        {
            return;
        }

        var speed = Math.Sqrt((velocity.X * velocity.X) + (velocity.Y * velocity.Y));
        if (speed < MinimumSpeedPixelsPerSecond)
        {
            return;
        }

        if (_hasVelocity)
        {
            var previousSpeed = Math.Sqrt(
                (_lastVelocity.X * _lastVelocity.X) + (_lastVelocity.Y * _lastVelocity.Y));
            if (previousSpeed >= MinimumSpeedPixelsPerSecond)
            {
                var alignment = ((velocity.X * _lastVelocity.X) + (velocity.Y * _lastVelocity.Y)) /
                                Math.Max(1, speed * previousSpeed);
                if (alignment < ReversalAlignmentThreshold)
                {
                    var recentSpeed = Math.Max(speed, previousSpeed);
                    ApplyLegSpeed(Math.Min(_legPeakSpeed, recentSpeed));
                    EnterDeadZone(screen);
                    return;
                }
            }
        }

        if (_legPeakSpeed > 0 && speed < _legPeakSpeed * LegPeakDecayRatio)
        {
            _legPeakSpeed = speed;
        }
        else
        {
            _legPeakSpeed = Math.Max(_legPeakSpeed, speed);
        }
    }

    private void EnterDeadZone(PointD screen)
    {
        _inDeadZone = true;
        _hasVelocity = false;
        _legPeakSpeed = 0;
        _deadZoneAnchor = screen;
    }

    private void ApplyLegSpeed(double legSpeed)
    {
        if (legSpeed < MinimumSpeedPixelsPerSecond)
        {
            return;
        }

        var strength = Math.Min(1, legSpeed / FullGrowthSpeedPixelsPerSecond);
        _agitation = Math.Min(1, _agitation + (AgitationGain * strength));
    }
}