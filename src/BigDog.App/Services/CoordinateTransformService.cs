using BigDog.Contracts;

namespace BigDog.App.Services;

public sealed class CoordinateTransformService
{
    public RobotPixelPose? TryToPixel(RobotTelemetry? telemetry, RobotMapSnapshot? mapSnapshot)
    {
        if (telemetry is null || mapSnapshot is null)
        {
            return null;
        }

        if (mapSnapshot.Resolution <= 0 || mapSnapshot.Width <= 0 || mapSnapshot.Height <= 0)
        {
            return null;
        }

        var pixelX = (telemetry.X - mapSnapshot.OriginX) / mapSnapshot.Resolution;
        var pixelYFromBottom = (telemetry.Y - mapSnapshot.OriginY) / mapSnapshot.Resolution;
        var pixelY = mapSnapshot.Height - pixelYFromBottom;

        var clampedX = Math.Clamp(pixelX, 0, mapSnapshot.Width - 1d);
        var clampedY = Math.Clamp(pixelY, 0, mapSnapshot.Height - 1d);

        return new RobotPixelPose(clampedX, clampedY);
    }
}

public readonly record struct RobotPixelPose(double X, double Y);
