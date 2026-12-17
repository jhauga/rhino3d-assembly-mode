using AssemblyMode.Core.Math;
using Xunit;

namespace AssemblyMode.Core.Tests
{
  public class PoseTests
  {
    static Pose Sample()
      => new Pose(Quat.FromAxisAngle(new Vec3(1.0, 2.0, 3.0), 0.7), new Vec3(5.0, -6.0, 7.0));

    [Fact]
    public void ApplyTurnsThenMoves()
    {
      var pose = new Pose(Quat.FromAxisAngle(Vec3.UnitZ, 90.0 * TestHelp.Degrees), new Vec3(1.0, 2.0, 3.0));

      TestHelp.Near(new Vec3(1.0, 3.0, 3.0), pose.Apply(Vec3.UnitX), 1e-15);
      TestHelp.Near(Vec3.UnitY, pose.Rotate(Vec3.UnitX), 1e-15);
    }

    [Fact]
    public void ComposeAppliesTheRightFactorFirst()
    {
      Pose a = Sample();
      var b = new Pose(Quat.FromAxisAngle(Vec3.UnitX, -1.3), new Vec3(-2.0, 0.5, 9.0));
      var p = new Vec3(0.3, -1.2, 2.5);

      TestHelp.Near(a.Apply(b.Apply(p)), (a * b).Apply(p), 1e-13);
    }

    [Fact]
    public void InverseUndoesThePose()
    {
      Pose pose = Sample();
      var p = new Vec3(0.3, -1.2, 2.5);

      TestHelp.Near(p, pose.Inverse().Apply(pose.Apply(p)), 1e-13);
      Assert.True((pose.Inverse() * pose).EpsilonEquals(Pose.Identity, 1e-13, 1e-13));
      Assert.True((pose * pose.Inverse()).EpsilonEquals(Pose.Identity, 1e-13, 1e-13));
    }

    [Fact]
    public void ToMatrixIsRowMajorWithTheTranslationInTheLastColumn()
    {
      var pose = new Pose(Quat.FromAxisAngle(Vec3.UnitZ, 90.0 * TestHelp.Degrees), new Vec3(5.0, 10.0, 10.0));
      double[] expected =
      {
        0.0, -1.0, 0.0, 5.0,
        1.0, 0.0, 0.0, 10.0,
        0.0, 0.0, 1.0, 10.0,
        0.0, 0.0, 0.0, 1.0,
      };

      double[] m = pose.ToMatrix();

      Assert.Equal(16, m.Length);
      for (int i = 0; i < 16; i++)
        TestHelp.Near(expected[i], m[i], 1e-15);
    }

    [Fact]
    public void MatrixRoundTripKeepsThePose()
    {
      Pose pose = Sample();

      Pose back = Pose.FromMatrix(pose.ToMatrix());

      Assert.True(back.EpsilonEquals(pose, 1e-13, 1e-12));
      Assert.Equal(pose.Translation, back.Translation);
    }

    [Fact]
    public void ARotationPlusATranslationIsRigid()
    {
      Assert.True(Pose.IsRigid(Pose.Identity.ToMatrix()));
      Assert.True(Pose.IsRigid(Sample().ToMatrix()));
    }

    [Fact]
    public void AScaleOfTwoIsNotRigid()
    {
      double[] scaled =
      {
        2.0, 0.0, 0.0, 0.0,
        0.0, 2.0, 0.0, 0.0,
        0.0, 0.0, 2.0, 0.0,
        0.0, 0.0, 0.0, 1.0,
      };
      Pose pose;

      Assert.False(Pose.IsRigid(scaled));
      Assert.False(Pose.TryFromMatrix(scaled, out pose));
    }

    [Fact]
    public void AMirrorIsNotRigid()
    {
      double[] mirrored =
      {
        -1.0, 0.0, 0.0, 0.0,
        0.0, 1.0, 0.0, 0.0,
        0.0, 0.0, 1.0, 0.0,
        0.0, 0.0, 0.0, 1.0,
      };

      Assert.False(Pose.IsRigid(mirrored));
    }

    [Fact]
    public void AShearIsNotRigid()
    {
      double[] sheared =
      {
        1.0, 0.5, 0.0, 0.0,
        0.0, 1.0, 0.0, 0.0,
        0.0, 0.0, 1.0, 0.0,
        0.0, 0.0, 0.0, 1.0,
      };

      Assert.False(Pose.IsRigid(sheared));
    }

    [Fact]
    public void RigidAllowsNoiseBelowTheToleranceOnly()
    {
      double[] m = Sample().ToMatrix();
      m[0] += 1e-12;
      Assert.True(Pose.IsRigid(m));

      m[0] += 1e-6;
      Assert.False(Pose.IsRigid(m));
    }

    [Fact]
    public void RigidRejectsBadInput()
    {
      double[] withNaN = Pose.Identity.ToMatrix();
      withNaN[5] = double.NaN;

      Assert.False(Pose.IsRigid(null));
      Assert.False(Pose.IsRigid(new double[9]));
      Assert.False(Pose.IsRigid(withNaN));
    }

    [Fact]
    public void TryFromMatrixReadsARigidMatrix()
    {
      Pose expected = Sample();
      Pose pose;

      Assert.True(Pose.TryFromMatrix(expected.ToMatrix(), out pose));
      Assert.True(pose.EpsilonEquals(expected, 1e-13, 1e-12));
    }

    [Fact]
    public void SteppedAddsTheTranslationAndTurnsInTheWorldFrame()
    {
      var pose = new Pose(Quat.FromAxisAngle(Vec3.UnitX, 0.4), new Vec3(1.0, 2.0, 3.0));

      Pose stepped = pose.Stepped(new Vec3(0.5, 0.0, -1.0), Vec3.UnitZ * 0.01);

      Assert.Equal(new Vec3(1.5, 2.0, 2.0), stepped.Translation);
      Quat expected = Quat.FromAxisAngle(Vec3.UnitZ, 0.01) * pose.Rotation;
      TestHelp.SameRotation(expected, stepped.Rotation, 1e-15);
    }

    [Fact]
    public void AZeroStepChangesNothing()
    {
      Pose pose = Sample();

      Pose stepped = pose.Stepped(Vec3.Zero, Vec3.Zero);

      Assert.True(stepped.EpsilonEquals(pose, 0.0, 1e-15));
    }
  }
}
