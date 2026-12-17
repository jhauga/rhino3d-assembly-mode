using System;
using System.Collections.Generic;
using System.Linq;
using AssemblyMode.Core.Math;
using AssemblyMode.Core.Model;
using AssemblyMode.Core.Solver;
using Xunit;

namespace AssemblyMode.Core.Tests
{
  /// <summary>
  /// The solver's Jacobian is worked out by hand, one mate form at a time. These
  /// cases check every entry of it against central differences of the residuals, at
  /// placements where no mate holds and nothing is lined up.
  /// </summary>
  public class JacobianTests
  {
    const double Step = 1e-6;

    static readonly Pose KnockA = new Pose(Quat.FromAxisAngle(new Vec3(0.3, -0.5, 0.8), 0.4), new Vec3(0.7, -1.1, 0.4));
    static readonly Pose KnockB = new Pose(Quat.FromAxisAngle(new Vec3(-0.6, 0.2, 0.7), 0.55), new Vec3(1.3, -0.7, 2.1));

    public static IEnumerable<object[]> RowNames() => ResidualTests.RowNames();

    /// <summary>The largest difference between the Jacobian and central differences, entry by entry.</summary>
    static double LargestMismatch(GroupSystem system, bool withGoals)
    {
      Matrix exact = system.Dense(withGoals);
      int rows = system.Rows;
      int unknowns = system.Unknowns;
      var plus = new double[rows];
      var minus = new double[rows];
      var dx = new double[unknowns];
      double worst = 0.0;

      for (int column = 0; column < unknowns; column++)
      {
        Pose[] home = system.Save();

        dx[column] = Step;
        system.Step(dx);
        system.Residual(plus, withGoals);
        system.Restore(home);

        dx[column] = -Step;
        system.Step(dx);
        system.Residual(minus, withGoals);
        system.Restore(home);
        dx[column] = 0.0;

        for (int row = 0; row < rows; row++)
        {
          double numeric = (plus[row] - minus[row]) / (2.0 * Step);
          worst = System.Math.Max(worst, System.Math.Abs(numeric - exact[row, column]));
        }
      }
      return worst;
    }

    static GroupSystem TwoFreeBodies(Constraint constraint, Pose poseA, Pose poseB, out Pose[] poses)
    {
      poses = new[] { poseA, poseB };
      var system = new GroupSystem(poses, new[] { 0, 1 }, new SolveOptions());
      int first = constraint.First == ResidualTests.BodyA ? 0 : 1;
      int second = constraint.Second == ResidualTests.BodyA ? 0 : 1;
      system.AddConstraint(constraint, 0, first, second);
      system.Measure();
      return system;
    }

    [Theory]
    [MemberData(nameof(RowNames))]
    public void EveryEntryMatchesCentralDifferences(string name)
    {
      Tuple<string, Constraint, Pose> row = ResidualTests.BuiltRows().Single(item => item.Item1 == name);
      Pose[] poses;
      GroupSystem system = TwoFreeBodies(row.Item2, KnockA, KnockB * row.Item3, out poses);

      // The residuals are not zero here, so the case is not a special one.
      var r = new double[system.Rows];
      system.Residual(r, false);
      Assert.True(r.Any(value => System.Math.Abs(value) > 1e-3), name + ": the placement happens to satisfy the mate");

      double worst = LargestMismatch(system, false);

      Assert.True(worst < 1e-7, name + ": the Jacobian is off by " + worst);
    }

    [Theory]
    [MemberData(nameof(RowNames))]
    public void ItAlsoMatchesWhereTheMateHolds(string name)
    {
      Tuple<string, Constraint, Pose> row = ResidualTests.BuiltRows().Single(item => item.Item1 == name);
      Pose[] poses;
      // Both bodies moved together: the mate still holds.
      GroupSystem system = TwoFreeBodies(row.Item2, KnockA, KnockA * row.Item3, out poses);

      double worst = LargestMismatch(system, false);

      Assert.True(worst < 1e-7, name + ": the Jacobian is off by " + worst);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.001)]
    [InlineData(1.0)]
    [InlineData(2.5)]
    [InlineData(3.1)]
    public void TheLockMatchesAtAnyRelativeTurn(double radians)
    {
      var locked = new Constraint("Lock1", MateForm.Lock, ResidualTests.BodyA, Entity.Frame(Pose.Identity),
                                  ResidualTests.BodyB, Entity.Frame(new Vec3(1, 2, 3), Quat.FromAxisAngle(new Vec3(1, 0, 1), 0.3)));
      var poseB = new Pose(Quat.FromAxisAngle(new Vec3(0.2, 0.9, -0.4), radians), new Vec3(4, -2, 6));
      Pose[] poses;
      GroupSystem system = TwoFreeBodies(locked, KnockA, KnockA * poseB, out poses);

      double worst = LargestMismatch(system, false);

      Assert.True(worst < 1e-6, "the Jacobian is off by " + worst + " at " + radians + " radians");
    }

    [Fact]
    public void GoalsMatchToo()
    {
      var poses = new[] { KnockB };
      var system = new GroupSystem(poses, new[] { 0 }, new SolveOptions());
      Guid body = ResidualTests.BodyB;
      system.AddGoal(new PointGoal(body, new Vec3(3, -1, 2), new Vec3(10, 12, -4)), 0);
      system.AddGoal(new PoseGoal(body, new Pose(Quat.FromAxisAngle(new Vec3(1, 2, -1), 1.3), new Vec3(-5, 6, 7))), 0);
      system.Measure();

      double worst = LargestMismatch(system, true);

      Assert.True(worst < 1e-9, "the goal Jacobian is off by " + worst);
      Assert.Equal(9, system.Rows);
    }

    [Fact]
    public void AMovementAMateDoesNotFeelHasASlopeOfExactlyZero()
    {
      // An angle between two normals feels no translation at all, and a face on a
      // face feels no slide along the face.
      var angle = new Constraint("Angle1", MateForm.AngleDirections, ResidualTests.BodyA, Entity.Plane(Vec3.Zero, Vec3.UnitZ),
                                 ResidualTests.BodyB, Entity.Plane(Vec3.Zero, Vec3.UnitZ), 30.0);
      Pose[] poses;
      Matrix jacobian = TwoFreeBodies(angle, Pose.Identity, KnockB, out poses).Dense(false);
      for (int body = 0; body < 2; body++)
        for (int k = 0; k < 3; k++)
          Assert.Equal(0.0, jacobian[0, 6 * body + k]);

      var face = new Constraint("Coincident1", MateForm.PlanePlane, ResidualTests.BodyA, Entity.Plane(new Vec3(0, 0, 10), Vec3.UnitZ),
                                ResidualTests.BodyB, Entity.Plane(Vec3.Zero, -Vec3.UnitZ), 0.0, -1.0);
      Matrix onFace = TwoFreeBodies(face, Pose.Identity, Pose.FromTranslation(new Vec3(40, 20, 10)), out poses).Dense(false);
      // Body B's x and y shifts, in all four rows.
      for (int row = 0; row < 4; row++)
      {
        Assert.Equal(0.0, onFace[row, 6]);
        Assert.Equal(0.0, onFace[row, 7]);
      }
      // Its z shift moves the faces apart: the distance row feels it.
      Assert.NotEqual(0.0, onFace[3, 8]);
    }

    [Fact]
    public void ABodyTurnsAboutTheMiddleOfItsAnchors()
    {
      // The mate's anchor on body B is far from B's origin. A turn of B must leave
      // that anchor where it is, so the turn does not swing the part away.
      var anchor = new Vec3(5000, 3000, 0);
      var onPoint = new Constraint("Coincident1", MateForm.PointPoint, ResidualTests.BodyA, Entity.Point(new Vec3(1, 2, 3)),
                                   ResidualTests.BodyB, Entity.Point(anchor));
      var poses = new[] { Pose.Identity, KnockB };
      var system = new GroupSystem(poses, new[] { 1 }, new SolveOptions());
      system.AddConstraint(onPoint, 0, 0, 1);
      system.Measure();
      Vec3 before = poses[1].Apply(anchor);

      system.Turn(new Vec3(0.2, -0.3, 0.1));

      TestHelp.Near(before, poses[1].Apply(anchor), 1e-9);
      Assert.True(poses[1].Rotation.AngleTo(KnockB.Rotation) > 0.3);
    }
  }
}
