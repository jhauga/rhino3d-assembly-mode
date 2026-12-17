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
  /// One case per row of the mate table. Each builds a placement that satisfies the
  /// row's mate and checks three things: the residuals are zero there, they are not
  /// zero after a small movement the mate forbids, and they stay zero after a
  /// movement the mate leaves free.
  /// </summary>
  public class ResidualTests
  {
    static readonly Guid A = new Guid("11111111-1111-4111-8111-111111111111");
    static readonly Guid B = new Guid("22222222-2222-4222-8222-222222222222");

    const double Zero = 1e-12;
    const double Free = 1e-9;
    const double Moved = 1e-6;

    sealed class Row
    {
      public string Name;
      public MateType Type;
      public MateForm Form;
      public Entity EntityA;
      public Entity EntityB;
      public double Value;
      public Align Align = Align.Aligned;
      public Pose PoseB = Pose.Identity;
      public List<Func<Pose, Pose>> Forbidden = new List<Func<Pose, Pose>>();
      public List<Func<Pose, Pose>> Allowed = new List<Func<Pose, Pose>>();
      public bool AllowedMovesBoth;
    }

    static Func<Pose, Pose> Shift(double x, double y, double z)
      => pose => pose.Stepped(new Vec3(x, y, z), Vec3.Zero);

    /// <summary>A turn about an axis through a point of the world.</summary>
    static Func<Pose, Pose> Turn(Vec3 point, Vec3 axis, double angle)
      => pose =>
      {
        Quat q = Quat.FromAxisAngle(axis, angle);
        return new Pose((q * pose.Rotation).Normalized(), point + q.Rotate(pose.Translation - point));
      };

    static Pose At(double x, double y, double z) => Pose.FromTranslation(new Vec3(x, y, z));

    static Pose Turned(Vec3 axis, double degrees, double x, double y, double z)
      => new Pose(Quat.FromAxisAngle(axis, degrees * TestHelp.Degrees), new Vec3(x, y, z));

    static readonly Vec3 O = Vec3.Zero;
    static readonly Vec3 X = Vec3.UnitX;
    static readonly Vec3 Y = Vec3.UnitY;
    static readonly Vec3 Z = Vec3.UnitZ;

    static List<Row> Rows()
    {
      var rows = new List<Row>();

      rows.Add(new Row
      {
        Name = "Coincident Plane Plane", Type = MateType.Coincident, Form = MateForm.PlanePlane,
        EntityA = Entity.Plane(new Vec3(0, 0, 10), Z), EntityB = Entity.Plane(O, -Z), Align = Align.AntiAligned,
        PoseB = At(40, 20, 10),
        Forbidden = { Shift(0, 0, 0.01), Turn(new Vec3(40, 20, 10), X, 0.01), Turn(new Vec3(40, 20, 10), Y, 0.01) },
        Allowed = { Shift(3, 0, 0), Shift(0, -7, 0), Turn(new Vec3(40, 20, 10), Z, 0.5) },
      });
      rows.Add(new Row
      {
        Name = "Coincident Point Point", Type = MateType.Coincident, Form = MateForm.PointPoint,
        EntityA = Entity.Point(new Vec3(1, 2, 3)), EntityB = Entity.Point(O),
        PoseB = Turned(new Vec3(1, 1, 0), 40, 1, 2, 3),
        Forbidden = { Shift(0.01, 0, 0), Shift(0, 0.01, 0), Shift(0, 0, 0.01) },
        Allowed = { Turn(new Vec3(1, 2, 3), X, 0.5), Turn(new Vec3(1, 2, 3), new Vec3(1, 2, 3), 0.7) },
      });
      rows.Add(new Row
      {
        Name = "Coincident Point Line", Type = MateType.Coincident, Form = MateForm.PointLine,
        EntityA = Entity.Point(new Vec3(5, 0, 0)), EntityB = Entity.Line(O, X),
        Forbidden = { Shift(0, 0.01, 0), Shift(0, 0, 0.01), Turn(O, Z, 0.01) },
        Allowed = { Shift(3, 0, 0), Turn(O, X, 0.5), Turn(new Vec3(5, 0, 0), Y, 0.3) },
      });
      rows.Add(new Row
      {
        Name = "Coincident Point Plane", Type = MateType.Coincident, Form = MateForm.PointPlane,
        EntityA = Entity.Point(new Vec3(3, 4, 10)), EntityB = Entity.Plane(O, Z), PoseB = At(0, 0, 10),
        Forbidden = { Shift(0, 0, 0.01) },
        Allowed = { Shift(3, 0, 0), Shift(0, 5, 0), Turn(new Vec3(0, 0, 10), Z, 0.5), Turn(new Vec3(3, 4, 10), X, 0.4) },
      });
      rows.Add(new Row
      {
        Name = "Coincident Line Line", Type = MateType.Coincident, Form = MateForm.LineLine,
        EntityA = Entity.Line(new Vec3(20, 25, 0), Z), EntityB = Entity.Line(new Vec3(15, 15, 0), Z), PoseB = At(5, 10, 7),
        Forbidden = { Shift(0.01, 0, 0), Shift(0, 0.01, 0), Turn(new Vec3(20, 25, 7), X, 0.01), Turn(new Vec3(20, 25, 7), Y, 0.01) },
        Allowed = { Shift(0, 0, 4), Turn(new Vec3(20, 25, 0), Z, 0.5) },
      });
      rows.Add(new Row
      {
        Name = "Coincident Line Plane", Type = MateType.Coincident, Form = MateForm.LinePlane,
        EntityA = Entity.Line(new Vec3(0, 0, 10), X), EntityB = Entity.Plane(O, Z), PoseB = At(7, 8, 10),
        Forbidden = { Shift(0, 0, 0.01), Turn(new Vec3(7, 8, 10), Y, 0.01) },
        Allowed = { Shift(3, 0, 0), Shift(0, 5, 0), Turn(new Vec3(7, 8, 10), Z, 0.5), Turn(new Vec3(0, 0, 10), X, 0.3) },
      });
      rows.Add(new Row
      {
        Name = "Concentric Axis Axis", Type = MateType.Concentric, Form = MateForm.LineLine,
        EntityA = Entity.Cylinder(new Vec3(20, 25, 0), Z, 5.1), EntityB = Entity.Circle(new Vec3(15, 15, 20), Z, 5.0), PoseB = At(5, 10, 7),
        Forbidden = { Shift(0.01, 0, 0), Shift(0, 0.01, 0), Turn(new Vec3(20, 25, 7), X, 0.01) },
        Allowed = { Shift(0, 0, 4), Turn(new Vec3(20, 25, 0), Z, 0.5) },
      });
      rows.Add(new Row
      {
        Name = "Concentric Sphere Sphere", Type = MateType.Concentric, Form = MateForm.PointPoint,
        EntityA = Entity.Sphere(new Vec3(1, 2, 3), 4), EntityB = Entity.Sphere(O, 6), PoseB = At(1, 2, 3),
        Forbidden = { Shift(0.01, 0, 0), Shift(0, 0, 0.01) },
        Allowed = { Turn(new Vec3(1, 2, 3), Y, 0.5) },
      });
      rows.Add(new Row
      {
        Name = "Distance Plane Plane", Type = MateType.Distance, Form = MateForm.PlanePlane, Value = 5,
        EntityA = Entity.Plane(new Vec3(0, 0, 10), Z), EntityB = Entity.Plane(O, -Z), Align = Align.AntiAligned,
        PoseB = At(40, 20, 15),
        Forbidden = { Shift(0, 0, 0.01), Turn(new Vec3(40, 20, 15), X, 0.01) },
        Allowed = { Shift(3, 0, 0), Turn(new Vec3(40, 20, 15), Z, 0.5) },
      });
      rows.Add(new Row
      {
        Name = "Distance Point Point", Type = MateType.Distance, Form = MateForm.PointPointDistance, Value = 5,
        EntityA = Entity.Point(O), EntityB = Entity.Point(O), PoseB = At(3, 4, 0),
        Forbidden = { Shift(0.006, 0.008, 0) },
        Allowed = { Turn(O, Z, 0.4), Turn(O, X, 0.3), Turn(new Vec3(3, 4, 0), Y, 0.6) },
      });
      rows.Add(new Row
      {
        Name = "Distance Point Plane", Type = MateType.Distance, Form = MateForm.PointPlane, Value = 5,
        EntityA = Entity.Point(new Vec3(3, 4, 15)), EntityB = Entity.Plane(O, Z), PoseB = At(0, 0, 10),
        Forbidden = { Shift(0, 0, 0.01) },
        Allowed = { Shift(3, 0, 0), Turn(new Vec3(0, 0, 10), Z, 0.5) },
      });
      rows.Add(new Row
      {
        Name = "Distance Point Line", Type = MateType.Distance, Form = MateForm.PointLineDistance, Value = 5,
        EntityA = Entity.Point(new Vec3(0, 5, 0)), EntityB = Entity.Line(O, X),
        Forbidden = { Shift(0, 0.01, 0) },
        Allowed = { Shift(3, 0, 0), Turn(O, X, 0.5), Turn(new Vec3(0, 5, 0), X, 0.4) },
      });
      rows.Add(new Row
      {
        Name = "Distance Line Line", Type = MateType.Distance, Form = MateForm.LineLineDistance, Value = 5,
        EntityA = Entity.Line(O, Z), EntityB = Entity.Line(O, Z), PoseB = At(3, 4, 9),
        Forbidden = { Shift(0.006, 0.008, 0), Turn(new Vec3(3, 4, 9), X, 0.01) },
        Allowed = { Shift(0, 0, 4), Turn(O, Z, 0.5), Turn(new Vec3(3, 4, 0), Z, 0.3) },
      });
      rows.Add(new Row
      {
        Name = "Distance Line Plane", Type = MateType.Distance, Form = MateForm.LinePlane, Value = 5,
        EntityA = Entity.Line(new Vec3(0, 0, 15), X), EntityB = Entity.Plane(O, Z), PoseB = At(0, 0, 10),
        Forbidden = { Shift(0, 0, 0.01), Turn(new Vec3(0, 0, 10), Y, 0.01) },
        Allowed = { Shift(3, 0, 0), Shift(0, 5, 0), Turn(new Vec3(0, 0, 10), Z, 0.5) },
      });
      rows.Add(new Row
      {
        Name = "Angle Plane Plane", Type = MateType.Angle, Form = MateForm.AngleDirections, Value = 30,
        EntityA = Entity.Plane(O, Z), EntityB = Entity.Plane(O, Z), PoseB = Turned(X, 30, 1, 2, 3),
        Forbidden = { Turn(new Vec3(1, 2, 3), X, 0.01) },
        Allowed = { Shift(3, -4, 5), Turn(O, Z, 0.5) },
      });
      rows.Add(new Row
      {
        Name = "Angle Line Line", Type = MateType.Angle, Form = MateForm.AngleDirections, Value = 30,
        EntityA = Entity.Line(O, Z), EntityB = Entity.Line(new Vec3(1, 1, 1), Z), PoseB = Turned(Y, 30, 1, 2, 3),
        Forbidden = { Turn(new Vec3(1, 2, 3), Y, 0.01) },
        Allowed = { Shift(3, -4, 5), Turn(O, Z, 0.5) },
      });
      rows.Add(new Row
      {
        // A line 30 degrees off a plane is 60 degrees off its normal.
        Name = "Angle Line Plane", Type = MateType.Angle, Form = MateForm.AngleLinePlane, Value = 30,
        EntityA = Entity.Line(O, Z), EntityB = Entity.Plane(O, Z), PoseB = Turned(X, 60, 1, 2, 3),
        Forbidden = { Turn(new Vec3(1, 2, 3), X, 0.01) },
        Allowed = { Shift(3, -4, 5), Turn(O, Z, 0.5) },
      });
      rows.Add(new Row
      {
        Name = "Parallel Plane Plane", Type = MateType.Parallel, Form = MateForm.ParallelDirections,
        EntityA = Entity.Plane(O, Z), EntityB = Entity.Plane(new Vec3(4, 4, 4), Z), PoseB = Turned(Z, 40, 1, 2, 3),
        Forbidden = { Turn(new Vec3(1, 2, 3), X, 0.01), Turn(new Vec3(1, 2, 3), Y, 0.01) },
        Allowed = { Shift(3, -4, 5), Turn(O, Z, 0.5) },
      });
      rows.Add(new Row
      {
        Name = "Parallel Line Line", Type = MateType.Parallel, Form = MateForm.ParallelDirections,
        EntityA = Entity.Line(O, X), EntityB = Entity.Line(new Vec3(4, 4, 4), X), PoseB = Turned(X, 40, 1, 2, 3),
        Forbidden = { Turn(new Vec3(1, 2, 3), Y, 0.01), Turn(new Vec3(1, 2, 3), Z, 0.01) },
        Allowed = { Shift(3, -4, 5), Turn(O, X, 0.5) },
      });
      rows.Add(new Row
      {
        Name = "Parallel Line Plane", Type = MateType.Parallel, Form = MateForm.ParallelLinePlane,
        EntityA = Entity.Line(O, X), EntityB = Entity.Plane(O, Z), PoseB = At(1, 2, 3),
        Forbidden = { Turn(new Vec3(1, 2, 3), Y, 0.01) },
        Allowed = { Shift(3, -4, 5), Turn(O, X, 0.5), Turn(O, Z, 0.4) },
      });
      rows.Add(new Row
      {
        Name = "Perpendicular Plane Plane", Type = MateType.Perpendicular, Form = MateForm.PerpendicularDirections,
        EntityA = Entity.Plane(O, Z), EntityB = Entity.Plane(O, X), PoseB = At(1, 2, 3),
        Forbidden = { Turn(new Vec3(1, 2, 3), Y, 0.01) },
        Allowed = { Shift(3, -4, 5), Turn(O, Z, 0.5), Turn(O, X, 0.4) },
      });
      rows.Add(new Row
      {
        Name = "Perpendicular Line Line", Type = MateType.Perpendicular, Form = MateForm.PerpendicularDirections,
        EntityA = Entity.Line(O, Z), EntityB = Entity.Line(O, Y), PoseB = At(1, 2, 3),
        Forbidden = { Turn(new Vec3(1, 2, 3), X, 0.01) },
        Allowed = { Shift(3, -4, 5), Turn(O, Z, 0.5), Turn(O, Y, 0.4) },
      });
      rows.Add(new Row
      {
        Name = "Perpendicular Line Plane", Type = MateType.Perpendicular, Form = MateForm.PerpendicularLinePlane,
        EntityA = Entity.Line(O, Z), EntityB = Entity.Plane(O, Z), PoseB = At(1, 2, 3),
        Forbidden = { Turn(new Vec3(1, 2, 3), X, 0.01), Turn(new Vec3(1, 2, 3), Y, 0.01) },
        Allowed = { Shift(3, -4, 5), Turn(O, Z, 0.5) },
      });
      rows.Add(new Row
      {
        Name = "Tangent Plane Cylinder", Type = MateType.Tangent, Form = MateForm.TangentPlaneCylinder,
        EntityA = Entity.Plane(O, Z), EntityB = Entity.Cylinder(O, X, 5), PoseB = At(3, 4, 5),
        Forbidden = { Shift(0, 0, 0.01), Turn(new Vec3(3, 4, 5), Y, 0.01) },
        Allowed = { Shift(3, 0, 0), Shift(0, 5, 0), Turn(new Vec3(3, 4, 5), Z, 0.5), Turn(new Vec3(3, 4, 5), X, 0.4) },
      });
      rows.Add(new Row
      {
        Name = "Tangent Plane Sphere", Type = MateType.Tangent, Form = MateForm.TangentPlaneSphere,
        EntityA = Entity.Plane(O, Z), EntityB = Entity.Sphere(O, 5), PoseB = At(3, 4, 5),
        Forbidden = { Shift(0, 0, 0.01) },
        Allowed = { Shift(3, 0, 0), Turn(new Vec3(3, 4, 5), new Vec3(1, 2, 3), 0.5) },
      });
      rows.Add(new Row
      {
        Name = "Tangent Cylinder Cylinder", Type = MateType.Tangent, Form = MateForm.TangentCylinderCylinder,
        EntityA = Entity.Cylinder(O, Z, 10), EntityB = Entity.Cylinder(O, Z, 2), PoseB = At(12, 0, 3),
        Forbidden = { Shift(0.01, 0, 0), Turn(new Vec3(12, 0, 3), Y, 0.01) },
        Allowed = { Shift(0, 0, 4), Turn(O, Z, 0.5), Turn(new Vec3(12, 0, 0), Z, 0.3) },
      });
      rows.Add(new Row
      {
        Name = "Insert Circle Circle", Type = MateType.Insert, Form = MateForm.Insert, Align = Align.AntiAligned,
        EntityA = Entity.Circle(new Vec3(20, 25, 30), Z, 5.1), EntityB = Entity.Circle(new Vec3(0, 0, 30), -Z, 5.0),
        PoseB = At(20, 25, 0),
        Forbidden = { Shift(0.01, 0, 0), Shift(0, 0.01, 0), Shift(0, 0, 0.01), Turn(new Vec3(20, 25, 30), X, 0.01), Turn(new Vec3(20, 25, 30), Y, 0.01) },
        Allowed = { Turn(new Vec3(20, 25, 0), Z, 0.5) },
      });

      // A lock leaves one body nothing; what stays free is moving the two together.
      Pose locked = Turned(new Vec3(1, 2, 3), 50, 7, -8, 9);
      rows.Add(new Row
      {
        Name = "Lock", Type = MateType.Lock, Form = MateForm.Lock,
        EntityA = Entity.Frame(Pose.Identity), EntityB = Entity.Frame(locked.Inverse()), PoseB = locked,
        Forbidden = { Shift(0.01, 0, 0), Shift(0, 0, 0.01), Turn(new Vec3(7, -8, 9), X, 0.01), Turn(O, Z, 0.01) },
        Allowed = { Shift(3, -4, 5), Turn(new Vec3(1, 1, 1), new Vec3(2, -1, 0.5), 0.6) },
        AllowedMovesBoth = true,
      });

      return rows;
    }

    public static IEnumerable<object[]> RowNames() => Rows().Select(row => new object[] { row.Name });

    /// <summary>
    /// Every row as a built constraint with the placement of body B that satisfies it,
    /// body A standing at the identity. For the cases that check the Jacobian.
    /// </summary>
    internal static List<Tuple<string, Constraint, Pose>> BuiltRows()
      => Rows().Select(row => Tuple.Create(row.Name, Build(row), row.PoseB)).ToList();

    internal static Guid BodyA => A;

    internal static Guid BodyB => B;

    static Row Find(string name) => Rows().Single(row => row.Name == name);

    static Constraint Build(Row row)
    {
      var mate = new Mate(Guid.NewGuid(), row.Type + "1", row.Type, GeomRef.Body(A), GeomRef.Body(B))
      {
        Value = row.Value,
        Align = row.Align,
      };
      Constraint constraint;
      string reason;
      Assert.True(Constraint.TryFromMate(mate, row.EntityA, row.EntityB, out constraint, out reason), reason);
      // The tangent of two cylinders takes its direction sign from the placements.
      return constraint.S == 0.0 ? constraint.WithS(1.0) : constraint;
    }

    static double Largest(Constraint constraint, Pose poseA, Pose poseB, double length = 1.0)
    {
      Pose first = constraint.First == A ? poseA : poseB;
      Pose second = constraint.Second == A ? poseA : poseB;
      return Residuals.Evaluate(constraint, first, second, length).Max(value => System.Math.Abs(value));
    }

    [Fact]
    public void ThereIsACaseForEveryForm()
    {
      var covered = new HashSet<MateForm>(Rows().Select(row => row.Form));

      foreach (MateForm form in Enum.GetValues(typeof(MateForm)).Cast<MateForm>())
        Assert.Contains(form, covered);
    }

    [Theory]
    [MemberData(nameof(RowNames))]
    public void TheRowTakesItsForm(string name)
    {
      Row row = Find(name);

      Assert.Equal(row.Form, Build(row).Form);
    }

    [Theory]
    [MemberData(nameof(RowNames))]
    public void ZeroAtAPlacementThatSatisfiesIt(string name)
    {
      Row row = Find(name);

      TestHelp.Near(0.0, Largest(Build(row), Pose.Identity, row.PoseB), Zero);
    }

    [Theory]
    [MemberData(nameof(RowNames))]
    public void NotZeroAfterAMovementItForbids(string name)
    {
      Row row = Find(name);
      Constraint constraint = Build(row);

      Assert.NotEmpty(row.Forbidden);
      foreach (Func<Pose, Pose> move in row.Forbidden)
      {
        double largest = Largest(constraint, Pose.Identity, move(row.PoseB));
        Assert.True(largest > Moved, name + ": a forbidden movement left the residual at " + largest);
      }
    }

    [Theory]
    [MemberData(nameof(RowNames))]
    public void UnchangedAfterAMovementItLeavesFree(string name)
    {
      Row row = Find(name);
      Constraint constraint = Build(row);

      Assert.NotEmpty(row.Allowed);
      foreach (Func<Pose, Pose> move in row.Allowed)
      {
        Pose poseA = row.AllowedMovesBoth ? move(Pose.Identity) : Pose.Identity;
        double largest = Largest(constraint, poseA, move(row.PoseB));
        Assert.True(largest <= Free, name + ": a free movement raised the residual to " + largest);
      }
    }

    [Theory]
    [MemberData(nameof(RowNames))]
    public void TheFormWritesExactlyItsCountOfRows(string name)
    {
      Row row = Find(name);
      Constraint constraint = Build(row);
      int count = Residuals.Count(constraint.Form);

      // Writing into a buffer of NaN shows exactly which rows the form fills.
      var buffer = new double[count + 4];
      for (int i = 0; i < buffer.Length; i++)
        buffer[i] = double.NaN;
      Residuals.Evaluate(constraint, Pose.Identity, row.PoseB, 1.0, buffer, 2);

      Assert.True(double.IsNaN(buffer[0]) && double.IsNaN(buffer[1]));
      for (int i = 0; i < count; i++)
        Assert.False(double.IsNaN(buffer[2 + i]), name + ": row " + i + " was not written");
      Assert.True(double.IsNaN(buffer[count + 2]) && double.IsNaN(buffer[count + 3]));
    }

    [Theory]
    [MemberData(nameof(RowNames))]
    public void LengthsAreDividedByTheCharacteristicLengthAndDirectionsAreNot(string name)
    {
      Row row = Find(name);
      Constraint constraint = Build(row);
      Pose first = constraint.First == A ? Pose.Identity : row.Forbidden[0](row.PoseB);
      Pose second = constraint.Second == A ? Pose.Identity : row.Forbidden[0](row.PoseB);

      double[] one = Residuals.Evaluate(constraint, first, second, 1.0);
      double[] ten = Residuals.Evaluate(constraint, first, second, 10.0);

      for (int i = 0; i < one.Length; i++)
      {
        double expected = Residuals.IsLength(constraint.Form, i) ? one[i] / 10.0 : one[i];
        TestHelp.Near(expected, ten[i], 1e-14);
      }
    }
  }

  public class ConstraintTests
  {
    static readonly Guid A = new Guid("11111111-1111-4111-8111-111111111111");
    static readonly Guid B = new Guid("22222222-2222-4222-8222-222222222222");

    static Mate NewMate(MateType type, Guid a, Guid b)
      => new Mate(Guid.NewGuid(), type + "1", type,
                  a == Guid.Empty ? GeomRef.World(RefKind.Body) : GeomRef.Body(a),
                  b == Guid.Empty ? GeomRef.World(RefKind.Body) : GeomRef.Body(b));

    static Constraint Build(Mate mate, Entity a, Entity b)
    {
      Constraint constraint;
      string reason;
      Assert.True(Constraint.TryFromMate(mate, a, b, out constraint, out reason), reason);
      return constraint;
    }

    static readonly Entity Plane = Entity.Plane(Vec3.Zero, Vec3.UnitZ);
    static readonly Entity Line = Entity.Line(Vec3.Zero, Vec3.UnitX);

    [Fact]
    public void TheAlignmentBecomesTheDirectionSign()
    {
      Mate mate = NewMate(MateType.Coincident, A, B);
      mate.Align = Align.AntiAligned;

      Assert.Equal(-1.0, Build(mate, Plane, Plane).S);
      mate.Align = Align.Aligned;
      Assert.Equal(1.0, Build(mate, Plane, Plane).S);
      Assert.Equal(1.0, Build(mate, Plane, Plane).K);
    }

    [Fact]
    public void ForATangentTheAlignmentBecomesTheSide()
    {
      Mate mate = NewMate(MateType.Tangent, A, B);
      mate.Align = Align.AntiAligned;

      Constraint onPlane = Build(mate, Plane, Entity.Sphere(Vec3.Zero, 5.0));
      Constraint twoCylinders = Build(mate, Entity.Cylinder(Vec3.Zero, Vec3.UnitZ, 10.0), Entity.Cylinder(Vec3.Zero, Vec3.UnitZ, 2.0));

      Assert.Equal(-1.0, onPlane.K);
      Assert.Equal(1.0, onPlane.S);
      Assert.Equal(-1.0, twoCylinders.K);
      // The direction sign of two cylinders is settled when a solve starts.
      Assert.Equal(0.0, twoCylinders.S);
    }

    [Fact]
    public void TheBodiesFollowTheFormsOrder()
    {
      Mate mate = NewMate(MateType.Coincident, A, B);

      Constraint pointOnPlane = Build(mate, Plane, Entity.Point(Vec3.Zero));

      Assert.True(pointOnPlane.Swapped);
      Assert.Equal(B, pointOnPlane.First);
      Assert.Equal(A, pointOnPlane.Second);
      Assert.Equal(EntityType.Point, pointOnPlane.FirstEntity.Type);
      Assert.True(pointOnPlane.Touches(A) && pointOnPlane.Touches(B));
      Assert.Equal("Coincident1", pointOnPlane.Name);
    }

    [Fact]
    public void AMateCanBeToTheWorld()
    {
      Mate mate = NewMate(MateType.Coincident, Guid.Empty, B);

      Constraint constraint = Build(mate, Plane, Plane);

      Assert.Equal(Body.WorldId, constraint.First);
      Assert.Equal(B, constraint.Second);
    }

    [Fact]
    public void BothReferencesOnOneComponentAreRefused()
    {
      Constraint constraint;
      string reason;

      Assert.False(Constraint.TryFromMate(NewMate(MateType.Coincident, A, A), Plane, Plane, out constraint, out reason));
      Assert.Null(constraint);
      Assert.Contains("two different components", reason);
    }

    [Fact]
    public void APairTheTypeDoesNotAcceptIsRefused()
    {
      Constraint constraint;
      string reason;

      Assert.False(Constraint.TryFromMate(NewMate(MateType.Insert, A, B), Plane, Plane, out constraint, out reason));
      Assert.Contains("Insert", reason);
    }

    [Fact]
    public void OnlyDistanceAngleAndInsertCarryTheirValue()
    {
      Mate coincident = NewMate(MateType.Coincident, A, B);
      coincident.Value = 7.0;
      Mate distance = NewMate(MateType.Distance, A, B);
      distance.Value = 7.0;

      Assert.Equal(0.0, Build(coincident, Plane, Plane).Value);
      Assert.Equal(7.0, Build(distance, Plane, Plane).Value);
    }

    [Theory]
    [InlineData(0.0, MateForm.ParallelDirections, 1.0)]
    [InlineData(5e-7, MateForm.ParallelDirections, 1.0)]
    [InlineData(360.0, MateForm.ParallelDirections, 1.0)]
    [InlineData(180.0, MateForm.ParallelDirections, -1.0)]
    [InlineData(-180.0, MateForm.ParallelDirections, -1.0)]
    [InlineData(179.9999995, MateForm.ParallelDirections, -1.0)]
    [InlineData(30.0, MateForm.AngleDirections, 1.0)]
    [InlineData(1e-5, MateForm.AngleDirections, 1.0)]
    [InlineData(179.9, MateForm.AngleDirections, 1.0)]
    public void AnAngleOfZeroOrAHalfTurnIsSolvedAsParallel(double degrees, MateForm expected, double sign)
    {
      Mate mate = NewMate(MateType.Angle, A, B);
      mate.Value = degrees;

      Constraint constraint = Build(mate, Plane, Plane);

      Assert.Equal(expected, constraint.Form);
      Assert.Equal(sign, constraint.S);
    }

    [Theory]
    [InlineData(90.0, MateForm.PerpendicularLinePlane, 1.0)]
    [InlineData(-90.0, MateForm.PerpendicularLinePlane, -1.0)]
    [InlineData(270.0, MateForm.PerpendicularLinePlane, -1.0)]
    [InlineData(30.0, MateForm.AngleLinePlane, 1.0)]
    [InlineData(0.0, MateForm.AngleLinePlane, 1.0)]
    public void ALineStandingOnAPlaneIsSolvedAsPerpendicular(double degrees, MateForm expected, double sign)
    {
      Mate mate = NewMate(MateType.Angle, A, B);
      mate.Value = degrees;

      Constraint constraint = Build(mate, Line, Plane);

      Assert.Equal(expected, constraint.Form);
      Assert.Equal(sign, constraint.S);
    }
  }
}
