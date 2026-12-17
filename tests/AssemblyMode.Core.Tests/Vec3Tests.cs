using System.Globalization;
using AssemblyMode.Core.Math;
using Xunit;

namespace AssemblyMode.Core.Tests
{
  public class Vec3Tests
  {
    [Fact]
    public void AddSubtractAndScale()
    {
      var a = new Vec3(1.0, 2.0, 3.0);
      var b = new Vec3(4.0, -5.0, 6.0);

      Assert.Equal(new Vec3(5.0, -3.0, 9.0), a + b);
      Assert.Equal(new Vec3(-3.0, 7.0, -3.0), a - b);
      Assert.Equal(new Vec3(2.0, 4.0, 6.0), a * 2.0);
      Assert.Equal(new Vec3(2.0, 4.0, 6.0), 2.0 * a);
      Assert.Equal(new Vec3(0.5, 1.0, 1.5), a / 2.0);
      Assert.Equal(new Vec3(-1.0, -2.0, -3.0), -a);
    }

    [Fact]
    public void DotAndCross()
    {
      var a = new Vec3(1.0, 2.0, 3.0);
      var b = new Vec3(4.0, -5.0, 6.0);

      Assert.Equal(12.0, Vec3.Dot(a, b));
      Assert.Equal(new Vec3(27.0, 6.0, -13.0), Vec3.Cross(a, b));
      Assert.Equal(Vec3.UnitZ, Vec3.Cross(Vec3.UnitX, Vec3.UnitY));
    }

    [Fact]
    public void LengthAndNormalized()
    {
      var v = new Vec3(3.0, 4.0, 12.0);

      Assert.Equal(13.0, v.Length, 12);
      Assert.Equal(169.0, v.LengthSquared, 12);
      Assert.Equal(1.0, v.Normalized().Length, 12);
      Assert.Equal(12.0, v.MaxAbs);
      Assert.Equal(Vec3.Zero, Vec3.Zero.Normalized());
    }

    [Fact]
    public void GuardedLengthOfZeroIsTinyAndFinite()
    {
      double length = Vec3.Zero.GuardedLength;

      Assert.True(length > 0.0);
      Assert.True(length < 1e-14);
      Assert.Equal(13.0, new Vec3(3.0, 4.0, 12.0).GuardedLength, 12);
    }

    [Fact]
    public void PerpRemovesThePartAlongTheUnitVector()
    {
      var w = new Vec3(3.0, 4.0, 5.0);

      Vec3 perp = Vec3.Perp(w, Vec3.UnitZ);

      Assert.Equal(new Vec3(3.0, 4.0, 0.0), perp);
      Assert.Equal(0.0, Vec3.Dot(perp, Vec3.UnitZ), 12);
    }

    [Fact]
    public void EpsilonEqualsUsesTheTolerance()
    {
      var a = new Vec3(1.0, 2.0, 3.0);
      var b = new Vec3(1.0 + 1e-10, 2.0 - 1e-10, 3.0);

      Assert.True(a.EpsilonEquals(b, 1e-9));
      Assert.False(a.EpsilonEquals(b, 1e-11));
      Assert.NotEqual(a, b);
    }

    [Fact]
    public void IndexerReadsEachComponent()
    {
      var v = new Vec3(7.0, 8.0, 9.0);

      Assert.Equal(7.0, v[0]);
      Assert.Equal(8.0, v[1]);
      Assert.Equal(9.0, v[2]);
      Assert.Throws<System.ArgumentOutOfRangeException>(() => v[3]);
    }

    [Fact]
    public void ToStringIsTheSameInEveryCulture()
    {
      CultureInfo before = CultureInfo.CurrentCulture;
      try
      {
        // A culture that writes the decimal separator as a comma.
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        Assert.Equal("1.5,-2.25,0", new Vec3(1.5, -2.25, 0.0).ToString());
      }
      finally
      {
        CultureInfo.CurrentCulture = before;
      }
    }

    [Fact]
    public void IsFiniteRejectsNaNAndInfinity()
    {
      Assert.True(new Vec3(1.0, 2.0, 3.0).IsFinite);
      Assert.False(new Vec3(double.NaN, 0.0, 0.0).IsFinite);
      Assert.False(new Vec3(0.0, double.PositiveInfinity, 0.0).IsFinite);
    }
  }
}
