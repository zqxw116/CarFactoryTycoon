using System;
public static class ForkliftDriveMath
{
    public static double RearWheelDegreesForCurvature(double curvature, double wheelbase)
    { if (wheelbase <= 0) throw new ArgumentOutOfRangeException(nameof(wheelbase)); return -Math.Atan(wheelbase * curvature) * 180.0 / Math.PI; }
    public static double WheelSteeringDegrees(double input, double maxDegrees, bool rearSteer) { return input * maxDegrees * (rearSteer ? -1 : 1); }
    public static double YawRadians(double signedDistance, double wheelbase, double steeringDegrees, bool rearSteer)
    {
        if (wheelbase <= 0) throw new ArgumentOutOfRangeException(nameof(wheelbase));
        return (rearSteer ? -1 : 1) * signedDistance * Math.Tan(steeringDegrees * Math.PI / 180.0) / wheelbase;
    }
}
