using AssemblyMode.Core.Math;
using Xunit;

namespace AssemblyMode.Core.Tests
{
  /// <summary>Assertions shared by the unit cases.</summary>
  internal static class TestHelp
  {
    public const double Degrees = System.Math.PI / 180.0;

    public static void Near(Vec3 expected, Vec3 actual, double tolerance)
    {
      Assert.True(expected.EpsilonEquals(actual, tolerance),
        "expected (" + expected + "), got (" + actual + "), tolerance " + tolerance.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
    }

    public static void Near(double expected, double actual, double tolerance)
    {
      Assert.True(System.Math.Abs(expected - actual) <= tolerance,
        "expected " + expected.ToString("R", System.Globalization.CultureInfo.InvariantCulture)
        + ", got " + actual.ToString("R", System.Globalization.CultureInfo.InvariantCulture)
        + ", tolerance " + tolerance.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
    }

    public static void SameRotation(Quat expected, Quat actual, double angleTolerance)
    {
      Assert.True(expected.SameRotation(actual, angleTolerance),
        "expected rotation (" + expected + "), got (" + actual + ")");
    }
  }
}
