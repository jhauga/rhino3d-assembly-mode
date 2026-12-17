using System;
using System.Collections.Generic;
using AssemblyMode.Core.Math;
using AssemblyMode.Core.Model;
using AssemblyMode.Core.Solver;
using Xunit;

namespace AssemblyMode.Core.Tests
{
  /// <summary>
  /// Freedom counts, each at a placement that satisfies the mates. Body A is fixed at
  /// the identity.
  /// </summary>
  public class DofTests
  {
    static readonly Guid A = new Guid("11111111-1111-4111-8111-111111111111");
    static readonly Guid B = new Guid("22222222-2222-4222-8222-222222222222");
    static readonly Guid C = new Guid("33333333-3333-4333-8333-333333333333");

    static readonly Vec3 X = Vec3.UnitX;
    static readonly Vec3 Z = Vec3.UnitZ;

    static Body Fixed(Guid id) => new Body(id, Pose.Identity, true);

    static Body Free(Guid id, Pose pose) => new Body(id, pose, false);

    static Pose At(double x, double y, double z) => Pose.FromTranslation(new Vec3(x, y, z));

    static readonly Entity BaseTop = Entity.Plane(new Vec3(0, 0, 10), Z);
    static readonly Entity PartBottom = Entity.Plane(Vec3.Zero, -Z);
    static readonly Entity BaseHole = Entity.Line(new Vec3(20, 25, 0), Z);
    static readonly Entity PartHole = Entity.Line(new Vec3(15, 15, 0), Z);

    static Constraint FaceOnFace()
      => new Constraint("Coincident1", MateForm.PlanePlane, A, BaseTop, B, PartBottom, 0.0, -1.0);

    static Constraint HoleOnHole()
      => new Constraint("Concentric1", MateForm.LineLine, A, BaseHole, B, PartHole, 0.0, 1.0);

    static Constraint SideToSide()
      => new Constraint("Parallel1", MateForm.ParallelDirections, A, Entity.Plane(Vec3.Zero, -X), B, Entity.Plane(Vec3.Zero, -X), 0.0, 1.0);

    static int? FreedomOfB(Pose poseB, params Constraint[] mates)
    {
      FreedomReport report = DofAnalysis.Analyze(new[] { Fixed(A), Free(B, poseB) }, mates);
      Assert.Equal(report.Of(B), report.Total);
      Assert.Equal(0, report.Of(A));
      return report.Of(B);
    }

    // ---- Case 14 ----------------------------------------------------------------

    [Fact]
    public void Case14_AFreeBodyHasSix()
    {
      Assert.Equal(6, FreedomOfB(At(1, 2, 3)));
    }

    [Fact]
    public void Case14_CoincidentPlaneToPlaneLeavesThree()
    {
      Assert.Equal(3, FreedomOfB(At(40, 20, 10), FaceOnFace()));
    }

    [Fact]
    public void Case14_ConcentricLeavesTwo()
    {
      Assert.Equal(2, FreedomOfB(At(5, 10, 7), HoleOnHole()));
    }

    [Fact]
    public void Case14_PointToPointLeavesThree()
    {
      var pointOnPoint = new Constraint("Coincident1", MateForm.PointPoint, A, Entity.Point(new Vec3(1, 2, 3)), B, Entity.Point(new Vec3(4, 0, 0)));

      Assert.Equal(3, FreedomOfB(At(-3, 2, 3), pointOnPoint));
    }

    [Fact]
    public void Case14_InsertLeavesOne()
    {
      var insert = new Constraint("Insert1", MateForm.Insert, A, Entity.Circle(new Vec3(20, 25, 30), Z, 5.1),
                                  B, Entity.Circle(new Vec3(0, 0, 30), -Z, 5.0), 0.0, -1.0);

      Assert.Equal(1, FreedomOfB(At(20, 25, 0), insert));
    }

    [Fact]
    public void Case14_LockLeavesNone()
    {
      Pose poseB = new Pose(Quat.FromAxisAngle(new Vec3(1, 2, 3), 0.9), new Vec3(7, -8, 9));
      var locked = new Constraint("Lock1", MateForm.Lock, A, Entity.Frame(Pose.Identity), B, Entity.Frame(poseB.Inverse()));

      Assert.Equal(0, FreedomOfB(poseB, locked));
    }

    // ---- The other rows ---------------------------------------------------------

    [Fact]
    public void EachFormRemovesWhatTheTableSays()
    {
      // One satisfied placement per form; the freedom left is six less the table's number.
      var cases = new List<Tuple<Constraint, Pose>>
      {
        Tuple.Create(new Constraint("m", MateForm.PointLine, A, Entity.Point(new Vec3(5, 0, 0)), B, Entity.Line(Vec3.Zero, X)), Pose.Identity),
        Tuple.Create(new Constraint("m", MateForm.PointPlane, A, Entity.Point(new Vec3(3, 4, 10)), B, Entity.Plane(Vec3.Zero, Z)), At(0, 0, 10)),
        Tuple.Create(new Constraint("m", MateForm.PointPointDistance, A, Entity.Point(Vec3.Zero), B, Entity.Point(Vec3.Zero), 5.0), At(3, 4, 0)),
        Tuple.Create(new Constraint("m", MateForm.PointLineDistance, A, Entity.Point(new Vec3(0, 5, 0)), B, Entity.Line(Vec3.Zero, X), 5.0), Pose.Identity),
        Tuple.Create(new Constraint("m", MateForm.LineLineDistance, A, Entity.Line(Vec3.Zero, Z), B, Entity.Line(Vec3.Zero, Z), 5.0, 1.0), At(3, 4, 9)),
        Tuple.Create(new Constraint("m", MateForm.LinePlane, A, Entity.Line(new Vec3(0, 0, 10), X), B, Entity.Plane(Vec3.Zero, Z)), At(7, 8, 10)),
        Tuple.Create(new Constraint("m", MateForm.AngleDirections, A, Entity.Plane(Vec3.Zero, Z), B, Entity.Plane(Vec3.Zero, Z), 30.0),
                     new Pose(Quat.FromAxisAngle(X, 30.0 * TestHelp.Degrees), new Vec3(1, 2, 3))),
        Tuple.Create(new Constraint("m", MateForm.AngleLinePlane, A, Entity.Line(Vec3.Zero, Z), B, Entity.Plane(Vec3.Zero, Z), 30.0),
                     new Pose(Quat.FromAxisAngle(X, 60.0 * TestHelp.Degrees), new Vec3(1, 2, 3))),
        Tuple.Create(new Constraint("m", MateForm.ParallelDirections, A, Entity.Plane(Vec3.Zero, Z), B, Entity.Plane(Vec3.Zero, Z), 0.0, 1.0), At(1, 2, 3)),
        Tuple.Create(new Constraint("m", MateForm.ParallelLinePlane, A, Entity.Line(Vec3.Zero, X), B, Entity.Plane(Vec3.Zero, Z)), At(1, 2, 3)),
        Tuple.Create(new Constraint("m", MateForm.PerpendicularDirections, A, Entity.Plane(Vec3.Zero, Z), B, Entity.Plane(Vec3.Zero, X)), At(1, 2, 3)),
        Tuple.Create(new Constraint("m", MateForm.PerpendicularLinePlane, A, Entity.Line(Vec3.Zero, Z), B, Entity.Plane(Vec3.Zero, Z), 0.0, 1.0), At(1, 2, 3)),
        Tuple.Create(new Constraint("m", MateForm.TangentPlaneCylinder, A, Entity.Plane(Vec3.Zero, Z), B, Entity.Cylinder(Vec3.Zero, X, 5.0)), At(3, 4, 5)),
        Tuple.Create(new Constraint("m", MateForm.TangentPlaneSphere, A, Entity.Plane(Vec3.Zero, Z), B, Entity.Sphere(Vec3.Zero, 5.0)), At(3, 4, 5)),
        Tuple.Create(new Constraint("m", MateForm.TangentCylinderCylinder, A, Entity.Cylinder(Vec3.Zero, Z, 10.0), B, Entity.Cylinder(Vec3.Zero, Z, 2.0), 0.0, 1.0, 1.0), At(12, 0, 3)),
      };

      foreach (Tuple<Constraint, Pose> item in cases)
      {
        double[] residuals = Residuals.Evaluate(item.Item1, Pose.Identity, item.Item2, 1.0);
        foreach (double value in residuals)
          TestHelp.Near(0.0, value, 1e-12);

        int? freedom = FreedomOfB(item.Item2, item.Item1);
        Assert.True(freedom == 6 - MateRules.Removes(item.Item1.Form),
          item.Item1.Form + " left " + freedom + ", the table says " + (6 - MateRules.Removes(item.Item1.Form)));
      }
    }

    // ---- The demo assembly ------------------------------------------------------

    [Fact]
    public void TheBlockTrioLeavesNothing()
    {
      Assert.Equal(0, FreedomOfB(At(5, 10, 10), FaceOnFace(), HoleOnHole(), SideToSide()));
    }

    [Fact]
    public void TheBlockWithFewerMatesHasMoreFreedom()
    {
      // Face on face alone: two slides and a spin.
      Assert.Equal(3, FreedomOfB(At(5, 10, 10), FaceOnFace()));
      // Side to side takes the spin away. Of its two equations the other one only
      // repeats what the face mate already holds, so two slides are left.
      Assert.Equal(2, FreedomOfB(At(5, 10, 10), FaceOnFace(), SideToSide()));
      // Face and axis: the spin about the hole is left.
      Assert.Equal(1, FreedomOfB(At(5, 10, 10), FaceOnFace(), HoleOnHole()));
    }

    [Fact]
    public void AMateThatRepeatsAnotherRemovesNothingMore()
    {
      Assert.Equal(3, FreedomOfB(At(40, 20, 10), FaceOnFace(), FaceOnFace()));
    }

    [Fact]
    public void APinInAHeldBlockSpinsAndTheBlockDoesNot()
    {
      // Block B is held by its three mates. Pin C sits in the block with an insert:
      // the pin's one freedom is its spin, and the block has none.
      var insert = new Constraint("Insert1", MateForm.Insert, B, Entity.Circle(new Vec3(15, 15, 20), Z, 5.1),
                                  C, Entity.Circle(new Vec3(0, 0, 30), -Z, 5.0), 0.0, -1.0);
      var bodies = new[] { Fixed(A), Free(B, At(5, 10, 10)), Free(C, At(20, 25, 0)) };

      FreedomReport report = DofAnalysis.Analyze(bodies, new[] { FaceOnFace(), HoleOnHole(), SideToSide(), insert });

      Assert.Equal(0, report.Of(B));
      Assert.Equal(1, report.Of(C));
      Assert.Equal(1, report.Total);
    }

    [Fact]
    public void TwoLockedBodiesWithNoGroundMoveAsOne()
    {
      Pose poseB = At(10, 20, 30);
      Pose poseC = new Pose(Quat.FromAxisAngle(Z, 0.5), new Vec3(14, 17, 41));
      var locked = new Constraint("Lock1", MateForm.Lock, B, Entity.Frame(Pose.Identity), C, Entity.Frame(poseC.Inverse() * poseB));

      FreedomReport report = DofAnalysis.Analyze(new[] { Free(B, poseB), Free(C, poseC) }, new[] { locked });

      // Twelve unknowns less the lock's six. Each body can make all six movements,
      // the other coming along.
      Assert.Equal(6, report.Total);
      Assert.Equal(6, report.Of(B));
      Assert.Equal(6, report.Of(C));
    }

    [Fact]
    public void AGroupThatIsTooLargeIsNotCounted()
    {
      var options = new SolveOptions { MaxFreedomUnknowns = 5 };

      FreedomReport report = DofAnalysis.Analyze(new[] { Fixed(A), Free(B, At(40, 20, 10)), Free(C, At(1, 2, 3)) },
                                                 new[] { FaceOnFace() }, options);

      Assert.Null(report.Of(B));
      Assert.Null(report.Total);
      Assert.Equal(0, report.Of(A));
      Assert.Equal(6, report.Of(C));
      Assert.Null(report.Of(Guid.NewGuid()));
    }

    [Fact]
    public void TheSolverReportsTheSameCounts()
    {
      var bodies = new[] { Fixed(A), Free(B, At(5, 10, 10)), Free(C, At(9, 9, 9)) };
      var mates = new[] { FaceOnFace(), HoleOnHole() };

      SolveResult solved = MateSolver.Solve(bodies, mates);
      FreedomReport report = DofAnalysis.Analyze(bodies, mates);

      Assert.Equal(report.Of(B), solved.Body(B).Freedom);
      Assert.Equal(report.Of(C), solved.Body(C).Freedom);
      Assert.Equal(report.Total, solved.Freedom);
      Assert.Equal(1, solved.Body(B).Freedom);
      Assert.Equal(7, solved.Freedom);
    }

    [Fact]
    public void TheSolverCanSkipTheCount()
    {
      var options = new SolveOptions { ComputeFreedom = false };

      SolveResult solved = MateSolver.Solve(new[] { Fixed(A), Free(B, At(5, 10, 10)) }, new[] { FaceOnFace() }, null, options);

      Assert.Equal(SolveStatus.Solved, solved.Status);
      Assert.Null(solved.Freedom);
      Assert.Null(solved.Body(B).Freedom);
    }
  }
}
