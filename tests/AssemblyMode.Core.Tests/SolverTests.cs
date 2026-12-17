using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using AssemblyMode.Core.Math;
using AssemblyMode.Core.Model;
using AssemblyMode.Core.Solver;
using Xunit;

namespace AssemblyMode.Core.Tests
{
  /// <summary>
  /// The solver cases. Body A is fixed at the identity unless a case says otherwise.
  /// Expected values are written out, not computed: residuals to 1e-9, placements to
  /// 1e-6.
  /// </summary>
  public class SolverTests
  {
    static readonly Guid A = new Guid("11111111-1111-4111-8111-111111111111");
    static readonly Guid B = new Guid("22222222-2222-4222-8222-222222222222");
    static readonly Guid C = new Guid("33333333-3333-4333-8333-333333333333");
    static readonly Guid D = new Guid("44444444-4444-4444-8444-444444444444");

    const double ResidualTolerance = 1e-9;
    const double PoseTolerance = 1e-6;

    static readonly Vec3 X = Vec3.UnitX;
    static readonly Vec3 Y = Vec3.UnitY;
    static readonly Vec3 Z = Vec3.UnitZ;

    static Body Fixed(Guid id) => new Body(id, Pose.Identity, true);

    static Body Free(Guid id, Pose pose) => new Body(id, pose, false);

    static Pose Turned(Vec3 axis, double degrees, double x, double y, double z)
      => new Pose(Quat.FromAxisAngle(axis, degrees * TestHelp.Degrees), new Vec3(x, y, z));

    static Pose At(double x, double y, double z) => Pose.FromTranslation(new Vec3(x, y, z));

    // The entities of the demo's Base (body A) and of a part mated to it (body B).
    static readonly Entity BaseTop = Entity.Plane(new Vec3(0, 0, 10), Z);
    static readonly Entity PartBottom = Entity.Plane(Vec3.Zero, -Z);
    static readonly Entity BaseHole = Entity.Line(new Vec3(20, 25, 0), Z);
    static readonly Entity PartHole = Entity.Line(new Vec3(15, 15, 0), Z);

    /// <summary>Case 1's mate: B's bottom on A's top, anti-aligned.</summary>
    static Constraint FaceOnFace(string name = "Coincident1", Guid? second = null)
      => new Constraint(name, MateForm.PlanePlane, A, BaseTop, second ?? B, PartBottom, 0.0, -1.0);

    /// <summary>Case 3's mate: B's hole on A's hole.</summary>
    static Constraint HoleOnHole(string name = "Concentric1")
      => new Constraint(name, MateForm.LineLine, A, BaseHole, B, PartHole, 0.0, 1.0);

    static void AssertSolved(SolveResult result)
    {
      Assert.True(result.Status == SolveStatus.Solved,
        "status " + result.Status + ", unsatisfied: " + string.Join(", ", result.Unsatisfied));
      Assert.Empty(result.Unsatisfied);
      Assert.True(result.MaxResidual <= ResidualTolerance, "largest residual " + result.MaxResidual);
    }

    static void AssertNoRotation(Pose pose)
    {
      double angle = pose.Rotation.AngleTo(Quat.Identity);
      Assert.True(angle <= PoseTolerance, "the body is turned by " + angle + " radians");
    }

    // ---- Case 1 -----------------------------------------------------------------

    [Fact]
    public void Case01_PlaneToPlaneAntiAligned()
    {
      var bodies = new[] { Fixed(A), Free(B, Turned(X, 30, 40, 20, 50)) };

      SolveResult result = MateSolver.Solve(bodies, new[] { FaceOnFace() });

      AssertSolved(result);
      Pose pose = result.PoseOf(B);
      AssertNoRotation(pose);
      // The x and y of the start are kept; only z had to change.
      TestHelp.Near(new Vec3(40, 20, 10), pose.Translation, PoseTolerance);
      Assert.True(result.Body(B).Moved);
      Assert.False(result.Body(A).Moved);
    }

    // ---- Case 2 -----------------------------------------------------------------

    [Fact]
    public void Case02_PlaneToPlaneThatMustTurnHalfATurn()
    {
      // B's normal points the same way as A's, and anti-aligned asks for the opposite:
      // the start is a flat point of the equations, which only the nudge gets off.
      var facingUp = Entity.Plane(Vec3.Zero, Z);
      var mate = new Constraint("Coincident1", MateForm.PlanePlane, A, BaseTop, B, facingUp, 0.0, -1.0);
      var bodies = new[] { Fixed(A), Free(B, At(40, 20, 50)) };

      SolveResult result = MateSolver.Solve(bodies, new[] { mate });

      AssertSolved(result);
      Pose pose = result.PoseOf(B);
      TestHelp.Near(new Vec3(0, 0, -1), pose.Rotate(Z), PoseTolerance);
      TestHelp.Near(10.0, pose.Apply(Vec3.Zero).Z, PoseTolerance);
      Assert.True(result.Groups[0].Kicks >= 1, "the solve needed no nudge");
    }

    // ---- Case 3 -----------------------------------------------------------------

    [Fact]
    public void Case03_Concentric()
    {
      var bodies = new[] { Fixed(A), Free(B, Turned(Y, 20, 100, 0, 0)) };

      SolveResult result = MateSolver.Solve(bodies, new[] { HoleOnHole() });

      AssertSolved(result);
      Pose pose = result.PoseOf(B);
      TestHelp.Near(new Vec3(0, 0, 1), pose.Rotate(Z), PoseTolerance);
      Vec3 onAxis = pose.Apply(new Vec3(15, 15, 0));
      TestHelp.Near(20.0, onAxis.X, PoseTolerance);
      TestHelp.Near(25.0, onAxis.Y, PoseTolerance);
      Assert.Equal(2, result.Body(B).Freedom);
    }

    // ---- Case 4 -----------------------------------------------------------------

    [Fact]
    public void Case04_TheBlockTrio()
    {
      // The demo's Block:1: bottom on the Base top, hole on the Base hole, and its
      // x = 0 face parallel to the Base's.
      var mates = new[]
      {
        FaceOnFace(),
        HoleOnHole(),
        new Constraint("Parallel1", MateForm.ParallelDirections, A, Entity.Plane(Vec3.Zero, -X), B, Entity.Plane(Vec3.Zero, -X), 0.0, 1.0),
      };
      var bodies = new[] { Fixed(A), Free(B, Turned(new Vec3(1, 1, 1), 25, 70, -30, 40)) };

      SolveResult result = MateSolver.Solve(bodies, mates);

      AssertSolved(result);
      Pose pose = result.PoseOf(B);
      AssertNoRotation(pose);
      TestHelp.Near(new Vec3(5, 10, 10), pose.Translation, PoseTolerance);
      Assert.Equal(0, result.Body(B).Freedom);
      Assert.Equal(0, result.Freedom);
    }

    [Fact]
    public void Case04_TheBlockTrioBuiltFromMates()
    {
      // The same three mates, this time from their types and the picked entities.
      Entity baseHole = Entity.Cylinder(new Vec3(20, 25, 0), Z, 5.1);
      Entity blockHole = Entity.Cylinder(new Vec3(15, 15, 0), Z, 5.1);
      Entity baseSide = Entity.Plane(Vec3.Zero, -X);
      Entity blockSide = Entity.Plane(Vec3.Zero, -X);

      var coincident = new Mate(Guid.NewGuid(), "Coincident1", MateType.Coincident, GeomRef.Body(A), GeomRef.Body(B)) { Align = Align.AntiAligned };
      var concentric = new Mate(Guid.NewGuid(), "Concentric1", MateType.Concentric, GeomRef.Body(A), GeomRef.Body(B)) { Align = Align.Aligned };
      var parallel = new Mate(Guid.NewGuid(), "Parallel1", MateType.Parallel, GeomRef.Body(A), GeomRef.Body(B)) { Align = Align.Aligned };

      var mates = new List<Constraint>();
      Constraint constraint;
      string reason;
      Assert.True(Constraint.TryFromMate(coincident, BaseTop, PartBottom, out constraint, out reason), reason);
      mates.Add(constraint);
      Assert.True(Constraint.TryFromMate(concentric, baseHole, blockHole, out constraint, out reason), reason);
      mates.Add(constraint);
      Assert.True(Constraint.TryFromMate(parallel, baseSide, blockSide, out constraint, out reason), reason);
      mates.Add(constraint);
      var bodies = new[] { Fixed(A), Free(B, Turned(new Vec3(1, 1, 1), 25, 70, -30, 40)) };

      SolveResult result = MateSolver.Solve(bodies, mates);

      AssertSolved(result);
      AssertNoRotation(result.PoseOf(B));
      TestHelp.Near(new Vec3(5, 10, 10), result.PoseOf(B).Translation, PoseTolerance);
      Assert.Equal(0, result.Body(B).Freedom);
    }

    // ---- Case 5 -----------------------------------------------------------------

    [Fact]
    public void Case05_InsertAsThePin()
    {
      // The circle under the pin's head, facing down, into the circle at the top of a
      // hole, facing up.
      Entity holeTop = Entity.Circle(new Vec3(20, 25, 30), Z, 5.1);
      Entity underHead = Entity.Circle(new Vec3(0, 0, 30), -Z, 5.0);
      var insert = new Constraint("Insert1", MateForm.Insert, A, holeTop, B, underHead, 0.0, -1.0);
      var bodies = new[] { Fixed(A), Free(B, Turned(X, 30, 60, 10, 5)) };

      SolveResult result = MateSolver.Solve(bodies, new[] { insert });

      AssertSolved(result);
      Pose pose = result.PoseOf(B);
      TestHelp.Near(new Vec3(0, 0, 1), pose.Rotate(Z), PoseTolerance);
      TestHelp.Near(new Vec3(20, 25, 30), pose.Apply(new Vec3(0, 0, 30)), PoseTolerance);
      TestHelp.Near(new Vec3(20, 25, 0), pose.Translation, PoseTolerance);
      Assert.Equal(1, result.Body(B).Freedom);
    }

    // ---- Case 6 -----------------------------------------------------------------

    [Fact]
    public void Case06_ConflictNamesBothMates()
    {
      var distance = new Constraint("Distance1", MateForm.PlanePlane, A, BaseTop, B, PartBottom, 5.0, -1.0);
      Pose start = Turned(X, 30, 40, 20, 50);
      var bodies = new[] { Fixed(A), Free(B, start) };

      SolveResult result = MateSolver.Solve(bodies, new[] { FaceOnFace(), distance });

      Assert.Equal(SolveStatus.Conflict, result.Status);
      Assert.Equal(new[] { "Coincident1", "Distance1" }, result.Unsatisfied.OrderBy(n => n).ToArray());
      // Nothing of a group that does not solve is kept.
      Assert.Equal(start, result.PoseOf(B));
      Assert.False(result.Body(B).Moved);
      Assert.Null(result.Body(B).Freedom);
    }

    // ---- Case 7 -----------------------------------------------------------------

    [Fact]
    public void Case07_TheSameMateTwiceIsNotAConflict()
    {
      var bodies = new[] { Fixed(A), Free(B, Turned(X, 30, 40, 20, 50)) };

      SolveResult once = MateSolver.Solve(bodies, new[] { FaceOnFace() });
      SolveResult twice = MateSolver.Solve(bodies, new[] { FaceOnFace("Coincident1"), FaceOnFace("Coincident2") });

      AssertSolved(twice);
      TestHelp.Near(new Vec3(40, 20, 10), twice.PoseOf(B).Translation, PoseTolerance);
      Assert.Equal(3, once.Body(B).Freedom);
      Assert.Equal(3, twice.Body(B).Freedom);
    }

    // ---- Case 8 -----------------------------------------------------------------

    [Fact]
    public void Case08_AChainAndABodyWithNoMates()
    {
      // A to B to C, and D on its own with numbers that no rounding would keep.
      Pose loose = new Pose(Quat.FromAxisAngle(new Vec3(0.3, -1.7, 2.2), 1.2345678901234567), new Vec3(0.1, 1e-7, 123456.789012345));
      var bodies = new[]
      {
        Fixed(A),
        Free(B, Turned(X, 15, 3, 4, 30)),
        Free(C, Turned(Y, -20, -8, 2, 70)),
        Free(D, loose),
      };
      var mates = new[]
      {
        FaceOnFace("Coincident1"),
        // C's bottom on B's top face, 20 above B's bottom.
        new Constraint("Coincident2", MateForm.PlanePlane, B, Entity.Plane(new Vec3(0, 0, 20), Z), C, PartBottom, 0.0, -1.0),
      };

      SolveResult result = MateSolver.Solve(bodies, mates);

      AssertSolved(result);
      // B stands upright on A at z = 10, and C upright on B's top face at z = 30.
      // Both may have spun about z on the way, which the mates leave free.
      TestHelp.Near(new Vec3(0, 0, 1), result.PoseOf(B).Rotate(Z), PoseTolerance);
      TestHelp.Near(new Vec3(0, 0, 1), result.PoseOf(C).Rotate(Z), PoseTolerance);
      TestHelp.Near(10.0, result.PoseOf(B).Translation.Z, PoseTolerance);
      TestHelp.Near(30.0, result.PoseOf(C).Translation.Z, PoseTolerance);

      // D comes back bit for bit.
      Assert.Equal(loose, result.PoseOf(D));
      Assert.Equal(loose.Rotation.W, result.PoseOf(D).Rotation.W);
      Assert.Equal(loose.Translation.Z, result.PoseOf(D).Translation.Z);
      Assert.False(result.Body(D).Moved);
      Assert.Equal(-1, result.Body(D).Group);
      Assert.Equal(6, result.Body(D).Freedom);
      // B and C are one group because a mate joins them.
      Assert.Equal(result.Body(B).Group, result.Body(C).Group);
    }

    // ---- Case 9 -----------------------------------------------------------------

    [Fact]
    public void Case09_AGoalOnTheAxisIsReached()
    {
      var mates = new[] { HoleOnHole() };
      Pose seated = MateSolver.Solve(new[] { Fixed(A), Free(B, Turned(Y, 20, 100, 0, 0)) }, mates).PoseOf(B);
      var bodies = new[] { Fixed(A), Free(B, seated) };
      var goal = new PointGoal(B, new Vec3(15, 15, 0), new Vec3(20, 25, 37));

      SolveResult result = MateSolver.Solve(bodies, mates, new Goal[] { goal });

      AssertSolved(result);
      TestHelp.Near(new Vec3(20, 25, 37), result.PoseOf(B).Apply(new Vec3(15, 15, 0)), PoseTolerance);
    }

    [Fact]
    public void Case09_AGoalOffTheAxisIsFollowedAsFarAsTheMateAllows()
    {
      var mates = new[] { HoleOnHole() };
      Pose seated = MateSolver.Solve(new[] { Fixed(A), Free(B, Turned(Y, 20, 100, 0, 0)) }, mates).PoseOf(B);
      var bodies = new[] { Fixed(A), Free(B, seated) };
      var goal = new PointGoal(B, new Vec3(15, 15, 0), new Vec3(30, 25, 37));

      SolveResult result = MateSolver.Solve(bodies, mates, new Goal[] { goal });

      // The mate holds exactly; the point gets as near as the axis lets it.
      AssertSolved(result);
      Assert.True(result.Constraints[0].Residual < ResidualTolerance);
      Vec3 point = result.PoseOf(B).Apply(new Vec3(15, 15, 0));
      TestHelp.Near(37.0, point.Z, 1e-3);
      TestHelp.Near(20.0, point.X, PoseTolerance);
      TestHelp.Near(25.0, point.Y, PoseTolerance);
    }

    [Theory]
    [InlineData(12)]
    [InlineData(100)]
    public void Case09_AGoalTurnsAPinAQuarterTurnInItsHole(int rounds)
    {
      // A pin inserted in a held block can only spin. Its rim is grabbed on the +x
      // side and pulled round to the +y side: a quarter turn, in one solve.
      var block = new Body(A, At(5, 10, 10), true);
      var insert = new Constraint("Insert1", MateForm.Insert, A, Entity.Circle(new Vec3(15, 15, 20), Z, 5.1),
                                  B, Entity.Circle(new Vec3(0, 0, 30), -Z, 5.0), 0.0, -1.0);
      var bodies = new[] { block, Free(B, At(20, 25, 0)) };
      var goal = new PointGoal(B, new Vec3(8, 0, 32), new Vec3(20, 33, 32));
      var options = new SolveOptions { MaxGoalIterations = rounds, ComputeFreedom = false };

      SolveResult result = MateSolver.Solve(bodies, new[] { insert }, new Goal[] { goal }, options);

      AssertSolved(result);
      Pose pose = result.PoseOf(B);
      TestHelp.Near(new Vec3(20, 33, 32), pose.Apply(new Vec3(8, 0, 32)), PoseTolerance);
      TestHelp.Near(new Vec3(20, 25, 0), pose.Translation, PoseTolerance);
      TestHelp.Near(new Vec3(0, 1, 0), pose.Rotate(X), PoseTolerance);
    }

    [Fact]
    public void Case09_APartHeldByItsMatesIsNotCarriedAlong()
    {
      // Block B is held by three mates; pin C spins in it. Pulling the pin leaves the block where it is.
      var mates = new[]
      {
        FaceOnFace(),
        HoleOnHole(),
        new Constraint("Parallel1", MateForm.ParallelDirections, A, Entity.Plane(Vec3.Zero, -X), B, Entity.Plane(Vec3.Zero, -X), 0.0, 1.0),
        new Constraint("Insert1", MateForm.Insert, B, Entity.Circle(new Vec3(15, 15, 20), Z, 5.1),
                       C, Entity.Circle(new Vec3(0, 0, 30), -Z, 5.0), 0.0, -1.0),
      };
      Pose seat = At(5, 10, 10);
      var bodies = new[] { Fixed(A), Free(B, seat), Free(C, At(20, 25, 0)) };
      var goal = new PointGoal(C, new Vec3(8, 0, 32), new Vec3(20, 33, 32));

      SolveResult result = MateSolver.Solve(bodies, mates, new Goal[] { goal });

      AssertSolved(result);
      TestHelp.Near(new Vec3(20, 33, 32), result.PoseOf(C).Apply(new Vec3(8, 0, 32)), PoseTolerance);
      Assert.True(result.PoseOf(B).EpsilonEquals(seat, 1e-7, 1e-9), "the block moved: " + result.PoseOf(B));
    }

    // ---- Case 10 ----------------------------------------------------------------

    [Fact]
    public void Case10_ALockedPairFollowsAPoseGoal()
    {
      Pose poseB = Turned(new Vec3(1, 2, 3), 35, 10, 20, 30);
      Pose poseC = Turned(new Vec3(-2, 1, 0.5), 80, 14, 17, 41);
      // C's frame is B's frame seen from C, so the two frames coincide while locked.
      Entity frameInC = Entity.Frame(poseC.Inverse() * poseB);
      var locked = new Constraint("Lock1", MateForm.Lock, B, Entity.Frame(Pose.Identity), C, frameInC);
      var bodies = new[] { Free(B, poseB), Free(C, poseC) };
      Pose relativeBefore = poseB.Inverse() * poseC;
      Pose target = new Pose(poseC.Rotation, poseC.Translation + new Vec3(50, 0, 0));

      SolveResult result = MateSolver.Solve(bodies, new[] { locked }, new Goal[] { new PoseGoal(C, target) });

      AssertSolved(result);
      Pose relativeAfter = result.PoseOf(B).Inverse() * result.PoseOf(C);
      Assert.True(relativeAfter.EpsilonEquals(relativeBefore, 1e-9, 1e-9),
        "the relative pose changed: " + relativeBefore + " to " + relativeAfter);
      // C went to its goal and B came along.
      TestHelp.Near(target.Translation, result.PoseOf(C).Translation, 1e-3);
      TestHelp.Near(poseB.Translation + new Vec3(50, 0, 0), result.PoseOf(B).Translation, 1e-3);
    }

    // ---- Case 11 ----------------------------------------------------------------

    [Theory]
    [InlineData(5.0, 15.0)]
    [InlineData(-5.0, 5.0)]
    public void Case11_DistanceBetweenThePlanes(double distance, double expectedZ)
    {
      var mate = new Constraint("Distance1", MateForm.PlanePlane, A, BaseTop, B, PartBottom, distance, -1.0);
      var bodies = new[] { Fixed(A), Free(B, Turned(X, 30, 40, 20, 50)) };

      SolveResult result = MateSolver.Solve(bodies, new[] { mate });

      AssertSolved(result);
      AssertNoRotation(result.PoseOf(B));
      TestHelp.Near(new Vec3(40, 20, expectedZ), result.PoseOf(B).Translation, PoseTolerance);
    }

    // ---- Case 12 ----------------------------------------------------------------

    [Fact]
    public void Case12_AngleOfThirtyDegrees()
    {
      var angle = new Constraint("Angle1", MateForm.AngleDirections, A, Entity.Plane(Vec3.Zero, Z), B, Entity.Plane(Vec3.Zero, Z), 30.0);
      var bodies = new[] { Fixed(A), Free(B, Turned(new Vec3(1, 2, 0.5), 50, 4, 5, 6)) };

      SolveResult result = MateSolver.Solve(bodies, new[] { angle });

      AssertSolved(result);
      double dot = Vec3.Dot(Z, result.PoseOf(B).Rotate(Z));
      // cos(30 degrees)
      TestHelp.Near(0.8660254037844386, dot, ResidualTolerance);
      // An angle moves nothing sideways.
      TestHelp.Near(new Vec3(4, 5, 6), result.PoseOf(B).Translation, PoseTolerance);
    }

    [Fact]
    public void Case12_AngleFromAStartWhereTheNormalsAreParallel()
    {
      // Parallel normals are a flat point of the angle equation.
      var angle = new Constraint("Angle1", MateForm.AngleDirections, A, Entity.Plane(Vec3.Zero, Z), B, Entity.Plane(Vec3.Zero, Z), 30.0);
      var bodies = new[] { Fixed(A), Free(B, At(4, 5, 6)) };

      SolveResult result = MateSolver.Solve(bodies, new[] { angle });

      AssertSolved(result);
      TestHelp.Near(0.8660254037844386, Vec3.Dot(Z, result.PoseOf(B).Rotate(Z)), ResidualTolerance);
    }

    // ---- Case 13 ----------------------------------------------------------------

    [Fact]
    public void Case13_TangentPlaneAndCylinder()
    {
      Entity plane = Entity.Plane(Vec3.Zero, Z);
      Entity cylinder = Entity.Cylinder(Vec3.Zero, X, 5.0);
      var tangent = new Constraint("Tangent1", MateForm.TangentPlaneCylinder, A, plane, B, cylinder, 0.0, 1.0, 1.0);
      var bodies = new[] { Fixed(A), Free(B, Turned(Y, 35, 10, 20, 30)) };

      SolveResult result = MateSolver.Solve(bodies, new[] { tangent });

      AssertSolved(result);
      Pose pose = result.PoseOf(B);
      // The axis is parallel to the plane and 5 from it.
      TestHelp.Near(0.0, Vec3.Dot(pose.Rotate(X), Z), ResidualTolerance);
      TestHelp.Near(5.0, pose.Apply(Vec3.Zero).Z, PoseTolerance);
    }

    [Fact]
    public void Case13_TangentOnTheOtherSide()
    {
      Entity plane = Entity.Plane(Vec3.Zero, Z);
      Entity cylinder = Entity.Cylinder(Vec3.Zero, X, 5.0);
      var tangent = new Constraint("Tangent1", MateForm.TangentPlaneCylinder, A, plane, B, cylinder, 0.0, 1.0, -1.0);
      var bodies = new[] { Fixed(A), Free(B, Turned(Y, 35, 10, 20, -30)) };

      SolveResult result = MateSolver.Solve(bodies, new[] { tangent });

      AssertSolved(result);
      TestHelp.Near(-5.0, result.PoseOf(B).Apply(Vec3.Zero).Z, PoseTolerance);
    }

    // ---- Behaviour around the cases ---------------------------------------------

    [Fact]
    public void AnAssemblyThatAlreadyHoldsIsNotMoved()
    {
      Pose seated = At(40, 20, 10);
      var bodies = new[] { Fixed(A), Free(B, seated) };

      SolveResult result = MateSolver.Solve(bodies, new[] { FaceOnFace() });

      AssertSolved(result);
      Assert.Equal(seated, result.PoseOf(B));
      Assert.False(result.Body(B).Moved);
      Assert.Empty(result.Moved);
      Assert.Equal(0, result.Iterations);
    }

    [Fact]
    public void TheSameInputGivesTheSameOutput()
    {
      var bodies = new[] { Fixed(A), Free(B, Turned(new Vec3(1, 1, 1), 25, 70, -30, 40)) };
      var mates = new[] { FaceOnFace(), HoleOnHole() };

      Pose first = MateSolver.Solve(bodies, mates).PoseOf(B);
      Pose second = MateSolver.Solve(bodies, mates).PoseOf(B);

      Assert.Equal(first, second);
    }

    [Fact]
    public void AConflictInOneGroupDoesNotDisturbAnother()
    {
      // B and C are each mated to the ground only, so they are two groups.
      Pose startB = Turned(X, 30, 40, 20, 50);
      Pose startC = Turned(Y, 10, -5, 6, 80);
      var bodies = new[] { Fixed(A), Free(B, startB), Free(C, startC) };
      var mates = new[]
      {
        FaceOnFace("Coincident1"),
        new Constraint("Distance1", MateForm.PlanePlane, A, BaseTop, B, PartBottom, 5.0, -1.0),
        FaceOnFace("Coincident2", C),
      };

      SolveResult result = MateSolver.Solve(bodies, mates);

      Assert.Equal(SolveStatus.Conflict, result.Status);
      Assert.Equal(2, result.Groups.Count);
      Assert.NotEqual(result.Body(B).Group, result.Body(C).Group);
      // B's group conflicts and stays; C's group solves and moves.
      Assert.Equal(startB, result.PoseOf(B));
      TestHelp.Near(10.0, result.PoseOf(C).Translation.Z, PoseTolerance);
      Assert.True(result.Body(C).Moved);
      Assert.Equal(new[] { "Coincident1", "Distance1" }, result.Unsatisfied.OrderBy(n => n).ToArray());
      Assert.True(result.Constraints[2].Satisfied);
      Assert.Equal(SolveStatus.Solved, result.Groups[result.Body(C).Group].Status);
    }

    [Fact]
    public void AMateToTheWorldHoldsAPartToTheWorldFrame()
    {
      var onGround = new Constraint("Coincident1", MateForm.PlanePlane, Body.WorldId, Entity.Plane(Vec3.Zero, Z), B, PartBottom, 0.0, -1.0);
      var bodies = new[] { Free(B, Turned(X, 20, 7, 8, 9)) };

      SolveResult result = MateSolver.Solve(bodies, new[] { onGround });

      AssertSolved(result);
      TestHelp.Near(new Vec3(7, 8, 0), result.PoseOf(B).Translation, PoseTolerance);
      Assert.Equal(Pose.Identity, result.PoseOf(Body.WorldId));
    }

    [Fact]
    public void AMateBetweenThingsThatCannotMoveIsOnlyChecked()
    {
      var held = new Body(B, At(40, 20, 10), true);
      var off = new Body(C, At(40, 20, 12), true);
      var bodies = new[] { Fixed(A), held, off };
      var mates = new[] { FaceOnFace("Coincident1"), FaceOnFace("Coincident2", C) };

      SolveResult result = MateSolver.Solve(bodies, mates);

      Assert.Equal(SolveStatus.Conflict, result.Status);
      Assert.Equal(new[] { "Coincident2" }, result.Unsatisfied.ToArray());
      TestHelp.Near(2.0, result.Constraints[1].LengthError, 1e-12);
      Assert.Equal(0, result.Body(B).Freedom);
      Assert.Equal(At(40, 20, 12), result.PoseOf(C));
    }

    [Fact]
    public void AFixedBodyIsNeverMoved()
    {
      // The roles the other way round: the plane's owner is free and the part is fixed.
      Pose held = Turned(X, 30, 40, 20, 50);
      var bodies = new[] { new Body(A, Pose.Identity, false), new Body(B, held, true) };

      SolveResult result = MateSolver.Solve(bodies, new[] { FaceOnFace() });

      AssertSolved(result);
      Assert.Equal(held, result.PoseOf(B));
      Assert.True(result.Body(A).Moved);
    }

    [Fact]
    public void AGoalMovesABodyThatHasNoMates()
    {
      var bodies = new[] { Free(B, At(1, 2, 3)) };
      Pose target = Turned(Z, 40, 60, -20, 5);

      SolveResult result = MateSolver.Solve(bodies, new Constraint[0], new Goal[] { new PoseGoal(B, target) });

      Assert.Equal(SolveStatus.Solved, result.Status);
      Assert.True(result.PoseOf(B).EpsilonEquals(target, 1e-6, 1e-6), "got " + result.PoseOf(B));
    }

    [Fact]
    public void RunningOutOfStepsIsReportedAndNothingMoves()
    {
      Pose start = Turned(new Vec3(1, 1, 1), 25, 70, -30, 40);
      var bodies = new[] { Fixed(A), Free(B, start) };
      var options = new SolveOptions { MaxIterations = 1 };

      SolveResult result = MateSolver.Solve(bodies, new[] { FaceOnFace(), HoleOnHole() }, null, options);

      Assert.Equal(SolveStatus.NotConverged, result.Status);
      Assert.Equal(start, result.PoseOf(B));
      Assert.NotEmpty(result.Unsatisfied);
    }

    [Fact]
    public void TheToleranceDecidesWhatHolds()
    {
      // B sits 0.00005 above the face: inside a tenth of 0.001, outside a tenth of 0.0001.
      var bodies = new[] { Fixed(A), new Body(B, At(40, 20, 10.00005), true) };

      SolveResult loose = MateSolver.Solve(bodies, new[] { FaceOnFace() }, null, new SolveOptions { AbsoluteTolerance = 0.001 });
      SolveResult tight = MateSolver.Solve(bodies, new[] { FaceOnFace() }, null, new SolveOptions { AbsoluteTolerance = 0.0001 });

      Assert.Equal(SolveStatus.Solved, loose.Status);
      Assert.Equal(SolveStatus.Conflict, tight.Status);
      TestHelp.Near(0.00005, tight.Constraints[0].LengthError, 1e-9);
    }

    [Fact]
    public void BadInputIsRefused()
    {
      var stray = new Constraint("Coincident1", MateForm.PlanePlane, A, BaseTop, D, PartBottom, 0.0, -1.0);

      Assert.Throws<ArgumentException>(() => MateSolver.Solve(new[] { Fixed(A) }, new[] { stray }));
      Assert.Throws<ArgumentException>(() => MateSolver.Solve(new[] { Fixed(A), Fixed(A) }, new Constraint[0]));
      Assert.Throws<ArgumentException>(() => new Body(Guid.Empty, Pose.Identity, false));
      Assert.Throws<ArgumentNullException>(() => MateSolver.Solve(null, new Constraint[0]));
    }

    [Fact]
    public void NothingToSolveIsSolved()
    {
      SolveResult result = MateSolver.Solve(new[] { Fixed(A), Free(B, At(1, 2, 3)) }, new Constraint[0]);

      Assert.Equal(SolveStatus.Solved, result.Status);
      Assert.Empty(result.Groups);
      Assert.Equal(6, result.Freedom);
      Assert.Equal(0, result.Body(A).Freedom);
    }

    // ---- Pre-positioning --------------------------------------------------------

    [Fact]
    public void PrePositionTurnsThePartByTheSmallestRotation()
    {
      // Case 2's part, facing up where the mate wants it facing down.
      var facingUp = Entity.Plane(new Vec3(3, 4, 0), Z);
      var mate = new Constraint("Coincident1", MateForm.PlanePlane, A, BaseTop, B, facingUp, 0.0, -1.0);
      Pose start = Turned(X, 20, 40, 20, 50);
      Pose moved;

      Assert.True(PrePosition.TryApply(mate, Pose.Identity, start, true, out moved));

      // The normal now opposes the Base's, and the picked point has not moved.
      TestHelp.Near(new Vec3(0, 0, -1), moved.Rotate(Z), 1e-12);
      TestHelp.Near(start.Apply(new Vec3(3, 4, 0)), moved.Apply(new Vec3(3, 4, 0)), 1e-12);
      // The turn is the 160 degrees between the normal and its target, no more.
      TestHelp.Near(160.0 * TestHelp.Degrees, start.Rotation.AngleTo(moved.Rotation), 1e-12);

      // And the solve from there needs no nudge.
      SolveResult result = MateSolver.Solve(new[] { Fixed(A), Free(B, moved) }, new[] { mate });
      AssertSolved(result);
      Assert.Equal(0, result.Groups[0].Kicks);
    }

    [Fact]
    public void PrePositionCanMoveTheFirstBodyInstead()
    {
      var mate = new Constraint("Concentric1", MateForm.LineLine, A, Entity.Line(Vec3.Zero, Z), B, Entity.Line(Vec3.Zero, X), 0.0, 1.0);
      Pose moved;

      Assert.True(PrePosition.TryApply(mate, Pose.Identity, Pose.Identity, false, out moved));

      TestHelp.Near(X, moved.Rotate(Z), 1e-12);
    }

    [Fact]
    public void PrePositionPlacesALockedPartOutright()
    {
      Pose poseA = Turned(new Vec3(1, 2, 3), 35, 10, 20, 30);
      Pose frameInB = Turned(Y, 15, 1, 2, 3);
      var locked = new Constraint("Lock1", MateForm.Lock, A, Entity.Frame(Pose.Identity), B, Entity.Frame(frameInB));
      Pose moved;

      Assert.True(PrePosition.TryApply(locked, poseA, Turned(X, 70, -5, 0, 9), true, out moved));

      Assert.True((moved * frameInB).EpsilonEquals(poseA, 1e-12, 1e-12));
      double[] residuals = Residuals.Evaluate(locked, poseA, moved, 1.0);
      Assert.True(residuals.All(value => System.Math.Abs(value) < 1e-12));
    }

    [Fact]
    public void PrePositionLeavesAFormWithNoDirectionAlone()
    {
      var pointOnPlane = new Constraint("Coincident1", MateForm.PointPlane, A, Entity.Point(Vec3.Zero), B, Entity.Plane(Vec3.Zero, Z));
      Pose start = Turned(X, 20, 40, 20, 50);
      Pose moved;

      Assert.False(PrePosition.TryApply(pointOnPlane, Pose.Identity, start, true, out moved));
      Assert.Equal(start, moved);
    }

    // ---- Partition --------------------------------------------------------------

    [Fact]
    public void PartitionJoinsOnlyFreeBodiesThatShareAMate()
    {
      var bodies = new[] { Fixed(A), Free(B, Pose.Identity), Free(C, Pose.Identity), Free(D, Pose.Identity) };
      var mates = new[]
      {
        FaceOnFace("Coincident1"),                                                                       // A to B
        new Constraint("Coincident2", MateForm.PlanePlane, B, BaseTop, C, PartBottom, 0.0, -1.0),        // B to C
        FaceOnFace("Coincident3", D),                                                                    // A to D
        new Constraint("Coincident4", MateForm.PlanePlane, A, BaseTop, Body.WorldId, PartBottom, 0.0, -1.0), // A to the world
      };
      List<int> fixedOnly;

      List<PartitionGroup> groups = Partition.Split(bodies, mates, null, out fixedOnly);

      Assert.Equal(2, groups.Count);
      Assert.Equal(new[] { 1, 2 }, groups[0].Bodies.ToArray());
      Assert.Equal(new[] { 0, 1 }, groups[0].Constraints.ToArray());
      Assert.Equal(new[] { 3 }, groups[1].Bodies.ToArray());
      Assert.Equal(new[] { 2 }, groups[1].Constraints.ToArray());
      Assert.Equal(new[] { 3 }, fixedOnly.ToArray());
    }

    // ---- Timing -----------------------------------------------------------------

    [Fact]
    public void Timing_AChainOfThirtyBodiesWithFiftyEightMates()
    {
      // Thirty blocks stacked on a shared axis. The first is fixed; each of the others
      // sits on the one below (a face mate) with its hole on that one's hole (an axis
      // mate): 29 links, 58 mates, 174 unknowns in one group.
      const int count = 30;
      var ids = new Guid[count];
      var bodies = new List<Body>();
      var mates = new List<Constraint>();
      Entity top = Entity.Plane(new Vec3(0, 0, 20), Z);
      Entity bottom = Entity.Plane(Vec3.Zero, -Z);
      Entity axis = Entity.Line(new Vec3(15, 15, 0), Z);

      for (int i = 0; i < count; i++)
      {
        ids[i] = new Guid("cccccccc-cccc-4ccc-8ccc-" + i.ToString("x12", System.Globalization.CultureInfo.InvariantCulture));
        if (i == 0)
        {
          bodies.Add(new Body(ids[i], Pose.Identity, true));
          continue;
        }
        // Each block starts near its seat, knocked off it by a fixed pattern.
        var tilt = new Vec3(System.Math.Sin(1.0 + i), System.Math.Cos(2.0 * i), System.Math.Sin(0.5 * i));
        var offset = new Vec3(4.0 * System.Math.Sin(3.0 * i), 4.0 * System.Math.Cos(1.3 * i), 3.0 * System.Math.Sin(0.7 * i));
        var pose = new Pose(Quat.FromAxisAngle(tilt, 8.0 * TestHelp.Degrees), new Vec3(0, 0, 20.0 * i) + offset);
        bodies.Add(new Body(ids[i], pose, false));
        mates.Add(new Constraint("Coincident" + i, MateForm.PlanePlane, ids[i - 1], top, ids[i], bottom, 0.0, -1.0));
        mates.Add(new Constraint("Concentric" + i, MateForm.LineLine, ids[i - 1], axis, ids[i], axis, 0.0, 1.0));
      }
      Assert.Equal(58, mates.Count);

      Stopwatch watch = Stopwatch.StartNew();
      SolveResult result = MateSolver.Solve(bodies, mates);
      watch.Stop();

      AssertSolved(result);
      Assert.True(watch.Elapsed.TotalSeconds < 5.0, "the solve took " + watch.Elapsed.TotalSeconds + " s");
      Assert.Single(result.Groups);
      // Every block is seated: upright, on the axis, 20 above the one below.
      for (int i = 1; i < count; i++)
      {
        Pose pose = result.PoseOf(ids[i]);
        TestHelp.Near(new Vec3(0, 0, 1), pose.Rotate(Z), PoseTolerance);
        TestHelp.Near(new Vec3(15, 15, 20.0 * i), pose.Apply(new Vec3(15, 15, 0)), PoseTolerance);
      }
      // Each block can still spin on the axis: 29 movements in all.
      Assert.Equal(29, result.Freedom);
    }
  }
}
