using AssemblyMode.Core.Math;
using Xunit;

namespace AssemblyMode.Core.Tests
{
  public class QuatTests
  {
    [Fact]
    public void QuarterTurnAboutZTakesXToY()
    {
      Quat q = Quat.FromAxisAngle(Vec3.UnitZ, 90.0 * TestHelp.Degrees);

      TestHelp.Near(Vec3.UnitY, q.Rotate(Vec3.UnitX), 1e-15);
      TestHelp.Near(-Vec3.UnitX, q.Rotate(Vec3.UnitY), 1e-15);
      TestHelp.Near(Vec3.UnitZ, q.Rotate(Vec3.UnitZ), 1e-15);
    }

    [Fact]
    public void ProductTurnsByTheRightFactorFirst()
    {
      Quat a = Quat.FromAxisAngle(Vec3.UnitZ, 90.0 * TestHelp.Degrees);
      Quat b = Quat.FromAxisAngle(Vec3.UnitX, 90.0 * TestHelp.Degrees);
      var v = new Vec3(0.3, -1.2, 2.5);

      TestHelp.Near(a.Rotate(b.Rotate(v)), (a * b).Rotate(v), 1e-14);
      // X then Z takes the Y axis up to Z and leaves it there.
      TestHelp.Near(Vec3.UnitZ, (a * b).Rotate(Vec3.UnitY), 1e-15);
    }

    [Fact]
    public void ConjugateUndoesTheRotation()
    {
      Quat q = Quat.FromAxisAngle(new Vec3(1.0, 2.0, 3.0), 0.7);
      var v = new Vec3(4.0, -5.0, 6.0);

      TestHelp.Near(v, q.Conjugate.Rotate(q.Rotate(v)), 1e-14);
      TestHelp.SameRotation(Quat.Identity, q * q.Conjugate, 1e-15);
    }

    [Fact]
    public void QuarterTurnAboutZGivesTheKnownMatrix()
    {
      double[] m = Quat.FromAxisAngle(Vec3.UnitZ, 90.0 * TestHelp.Degrees).ToMatrix();
      double[] expected = { 0.0, -1.0, 0.0, 1.0, 0.0, 0.0, 0.0, 0.0, 1.0 };

      for (int i = 0; i < 9; i++)
        TestHelp.Near(expected[i], m[i], 1e-15);
    }

    [Theory]
    [InlineData(1.0, 2.0, 3.0, 0.7)]       // positive trace
    [InlineData(1.0, 0.0, 0.0, 3.1)]       // near a half turn about X
    [InlineData(0.0, 1.0, 0.0, 3.1)]       // near a half turn about Y
    [InlineData(0.0, 0.0, 1.0, 3.1)]       // near a half turn about Z
    [InlineData(1.0, 0.0, 0.0, 3.141592653589793)]
    [InlineData(0.0, 1.0, 0.0, 3.141592653589793)]
    [InlineData(0.0, 0.0, 1.0, 3.141592653589793)]
    [InlineData(-2.0, 1.0, 0.5, 2.9)]
    [InlineData(0.36, 0.48, 0.8, 0.01)]
    public void MatrixRoundTripKeepsTheRotation(double x, double y, double z, double angle)
    {
      Quat q = Quat.FromAxisAngle(new Vec3(x, y, z), angle);

      Quat back = Quat.FromMatrix(q.ToMatrix());

      TestHelp.SameRotation(q, back, 1e-12);
      TestHelp.Near(1.0, back.Norm, 1e-15);
    }

    [Theory]
    [InlineData(0.0, 0.0, 0.0)]
    [InlineData(1e-14, -2e-14, 3e-14)]
    [InlineData(0.01, 0.0, 0.0)]
    [InlineData(0.3, -0.4, 1.2)]
    [InlineData(0.0, 3.0, 0.0)]
    [InlineData(1.0, 2.0, 2.0)]
    public void ExpAndLogAreInverses(double x, double y, double z)
    {
      var rotationVector = new Vec3(x, y, z);

      Vec3 back = Quat.Exp(rotationVector).Log();

      TestHelp.Near(rotationVector, back, 1e-13);
    }

    [Fact]
    public void ExpOfARotationVectorIsTheAxisAngleRotation()
    {
      Vec3 axis = new Vec3(1.0, 2.0, 3.0).Normalized();

      TestHelp.SameRotation(Quat.FromAxisAngle(axis, 0.7), Quat.Exp(axis * 0.7), 1e-15);
    }

    [Fact]
    public void LogOfAHalfTurnHasLengthPi()
    {
      Quat half = Quat.FromAxisAngle(Vec3.UnitY, System.Math.PI);

      TestHelp.Near(System.Math.PI, half.Log().Length, 1e-12);
    }

    [Fact]
    public void FromToTakesOneDirectionOntoTheOther()
    {
      var from = new Vec3(1.0, 2.0, 3.0);
      var to = new Vec3(-2.0, 0.5, 1.0);

      Quat q = Quat.FromTo(from, to);

      TestHelp.Near(to.Normalized(), q.Rotate(from.Normalized()), 1e-14);
    }

    [Fact]
    public void FromToOfTheSameDirectionIsTheIdentity()
    {
      TestHelp.SameRotation(Quat.Identity, Quat.FromTo(Vec3.UnitZ, Vec3.UnitZ * 5.0), 1e-15);
    }

    [Theory]
    [InlineData(1.0, 0.0, 0.0)]
    [InlineData(0.0, 1.0, 0.0)]
    [InlineData(0.0, 0.0, 1.0)]
    [InlineData(1.0, 2.0, 3.0)]
    public void FromToOfOppositeDirectionsIsAHalfTurn(double x, double y, double z)
    {
      var from = new Vec3(x, y, z);

      Quat q = Quat.FromTo(from, -from);

      TestHelp.Near(-from.Normalized(), q.Rotate(from.Normalized()), 1e-14);
      TestHelp.Near(System.Math.PI, q.AngleTo(Quat.Identity), 1e-12);
      // The same input always gives the same axis.
      Assert.Equal(q, Quat.FromTo(from, -from));
    }

    [Fact]
    public void AngleToMeasuresTinyAnglesExactly()
    {
      Quat tiny = Quat.FromAxisAngle(Vec3.UnitZ, 1e-9);

      TestHelp.Near(1e-9, tiny.AngleTo(Quat.Identity), 1e-15);
      TestHelp.Near(0.0, tiny.AngleTo(tiny), 1e-15);
    }

    [Fact]
    public void AQuaternionAndItsNegativeAreTheSameRotation()
    {
      Quat q = Quat.FromAxisAngle(new Vec3(1.0, 1.0, 0.0), 1.1);
      var negative = new Quat(-q.W, -q.X, -q.Y, -q.Z);

      Assert.True(q.SameRotation(negative, 1e-15));
      TestHelp.Near(q.Log(), negative.Log(), 1e-15);
    }

    [Fact]
    public void NormalizedOfZeroIsTheIdentity()
    {
      Assert.Equal(Quat.Identity, new Quat(0.0, 0.0, 0.0, 0.0).Normalized());
    }
  }
}
