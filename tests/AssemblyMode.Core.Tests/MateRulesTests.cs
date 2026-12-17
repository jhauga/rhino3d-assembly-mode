using AssemblyMode.Core.Math;
using AssemblyMode.Core.Model;
using Xunit;

namespace AssemblyMode.Core.Tests
{
  public class MateRulesTests
  {
    static Entity Make(EntityType type)
    {
      switch (type)
      {
        case EntityType.Point: return Entity.Point(new Vec3(1.0, 2.0, 3.0));
        case EntityType.Line: return Entity.Line(new Vec3(1.0, 0.0, 0.0), Vec3.UnitX);
        case EntityType.Plane: return Entity.Plane(new Vec3(0.0, 0.0, 10.0), Vec3.UnitZ);
        case EntityType.Circle: return Entity.Circle(new Vec3(0.0, 0.0, 30.0), Vec3.UnitZ, 5.0);
        case EntityType.Cylinder: return Entity.Cylinder(new Vec3(15.0, 15.0, 0.0), Vec3.UnitZ, 5.1);
        case EntityType.Sphere: return Entity.Sphere(new Vec3(4.0, 5.0, 6.0), 2.0);
        default: return Entity.Frame(Pose.Identity);
      }
    }

    // One line per row of the mate table: the type, the pair, the form it takes and
    // the number of movements the form removes.
    [Theory]
    [InlineData(MateType.Coincident, EntityType.Plane, EntityType.Plane, MateForm.PlanePlane, 3)]
    [InlineData(MateType.Coincident, EntityType.Point, EntityType.Point, MateForm.PointPoint, 3)]
    [InlineData(MateType.Coincident, EntityType.Point, EntityType.Line, MateForm.PointLine, 2)]
    [InlineData(MateType.Coincident, EntityType.Point, EntityType.Plane, MateForm.PointPlane, 1)]
    [InlineData(MateType.Coincident, EntityType.Line, EntityType.Line, MateForm.LineLine, 4)]
    [InlineData(MateType.Coincident, EntityType.Line, EntityType.Plane, MateForm.LinePlane, 2)]
    [InlineData(MateType.Concentric, EntityType.Cylinder, EntityType.Cylinder, MateForm.LineLine, 4)]
    [InlineData(MateType.Concentric, EntityType.Circle, EntityType.Cylinder, MateForm.LineLine, 4)]
    [InlineData(MateType.Concentric, EntityType.Line, EntityType.Circle, MateForm.LineLine, 4)]
    [InlineData(MateType.Concentric, EntityType.Sphere, EntityType.Sphere, MateForm.PointPoint, 3)]
    [InlineData(MateType.Concentric, EntityType.Sphere, EntityType.Point, MateForm.PointPoint, 3)]
    [InlineData(MateType.Distance, EntityType.Plane, EntityType.Plane, MateForm.PlanePlane, 3)]
    [InlineData(MateType.Distance, EntityType.Point, EntityType.Point, MateForm.PointPointDistance, 1)]
    [InlineData(MateType.Distance, EntityType.Point, EntityType.Plane, MateForm.PointPlane, 1)]
    [InlineData(MateType.Distance, EntityType.Point, EntityType.Line, MateForm.PointLineDistance, 1)]
    [InlineData(MateType.Distance, EntityType.Line, EntityType.Line, MateForm.LineLineDistance, 3)]
    [InlineData(MateType.Distance, EntityType.Line, EntityType.Plane, MateForm.LinePlane, 2)]
    [InlineData(MateType.Angle, EntityType.Plane, EntityType.Plane, MateForm.AngleDirections, 1)]
    [InlineData(MateType.Angle, EntityType.Line, EntityType.Line, MateForm.AngleDirections, 1)]
    [InlineData(MateType.Angle, EntityType.Line, EntityType.Plane, MateForm.AngleLinePlane, 1)]
    [InlineData(MateType.Parallel, EntityType.Plane, EntityType.Plane, MateForm.ParallelDirections, 2)]
    [InlineData(MateType.Parallel, EntityType.Line, EntityType.Line, MateForm.ParallelDirections, 2)]
    [InlineData(MateType.Parallel, EntityType.Line, EntityType.Plane, MateForm.ParallelLinePlane, 1)]
    [InlineData(MateType.Perpendicular, EntityType.Plane, EntityType.Plane, MateForm.PerpendicularDirections, 1)]
    [InlineData(MateType.Perpendicular, EntityType.Line, EntityType.Line, MateForm.PerpendicularDirections, 1)]
    [InlineData(MateType.Perpendicular, EntityType.Line, EntityType.Plane, MateForm.PerpendicularLinePlane, 2)]
    [InlineData(MateType.Tangent, EntityType.Plane, EntityType.Cylinder, MateForm.TangentPlaneCylinder, 2)]
    [InlineData(MateType.Tangent, EntityType.Plane, EntityType.Sphere, MateForm.TangentPlaneSphere, 1)]
    [InlineData(MateType.Tangent, EntityType.Cylinder, EntityType.Cylinder, MateForm.TangentCylinderCylinder, 3)]
    [InlineData(MateType.Insert, EntityType.Circle, EntityType.Circle, MateForm.Insert, 5)]
    [InlineData(MateType.Lock, EntityType.Frame, EntityType.Frame, MateForm.Lock, 6)]
    public void EachRowOfTheTableIsAccepted(MateType type, EntityType a, EntityType b, MateForm form, int removes)
    {
      MateShape shape;
      string reason;

      Assert.True(MateRules.TryResolve(type, Make(a), Make(b), out shape, out reason), reason);

      Assert.Equal(form, shape.Form);
      Assert.Equal(removes, shape.Removes);
      Assert.False(shape.Swapped);
      Assert.Null(reason);
      Assert.NotNull(shape.First);
      Assert.NotNull(shape.Second);
    }

    [Theory]
    [InlineData(MateType.Coincident, EntityType.Frame, EntityType.Plane)]
    [InlineData(MateType.Concentric, EntityType.Plane, EntityType.Plane)]
    [InlineData(MateType.Concentric, EntityType.Point, EntityType.Point)]
    [InlineData(MateType.Concentric, EntityType.Sphere, EntityType.Cylinder)]
    [InlineData(MateType.Distance, EntityType.Frame, EntityType.Frame)]
    [InlineData(MateType.Angle, EntityType.Point, EntityType.Plane)]
    [InlineData(MateType.Parallel, EntityType.Sphere, EntityType.Plane)]
    [InlineData(MateType.Perpendicular, EntityType.Point, EntityType.Line)]
    [InlineData(MateType.Tangent, EntityType.Plane, EntityType.Plane)]
    [InlineData(MateType.Tangent, EntityType.Sphere, EntityType.Sphere)]
    [InlineData(MateType.Tangent, EntityType.Line, EntityType.Plane)]
    [InlineData(MateType.Insert, EntityType.Circle, EntityType.Plane)]
    [InlineData(MateType.Insert, EntityType.Cylinder, EntityType.Cylinder)]
    [InlineData(MateType.Lock, EntityType.Plane, EntityType.Plane)]
    public void OtherPairsAreRefusedWithAReason(MateType type, EntityType a, EntityType b)
    {
      MateShape shape;
      string reason;

      Assert.False(MateRules.TryResolve(type, Make(a), Make(b), out shape, out reason));

      Assert.Null(shape);
      Assert.False(string.IsNullOrWhiteSpace(reason));
      Assert.False(MateRules.Accepts(type, Make(a), Make(b)));
    }

    [Fact]
    public void AMissingEntityIsRefused()
    {
      MateShape shape;
      string reason;

      Assert.False(MateRules.TryResolve(MateType.Coincident, null, Make(EntityType.Plane), out shape, out reason));
      Assert.NotNull(reason);
    }

    [Fact]
    public void ThePairIsPutInTheFormsOrder()
    {
      Entity plane = Make(EntityType.Plane);
      Entity point = Make(EntityType.Point);
      MateShape shape;
      string reason;

      Assert.True(MateRules.TryResolve(MateType.Coincident, plane, point, out shape, out reason));

      Assert.Equal(MateForm.PointPlane, shape.Form);
      Assert.True(shape.Swapped);
      Assert.Equal(EntityType.Point, shape.First.Type);
      Assert.Equal(EntityType.Plane, shape.Second.Type);
    }

    [Fact]
    public void TangentPutsThePlaneFirst()
    {
      MateShape shape;
      string reason;

      Assert.True(MateRules.TryResolve(MateType.Tangent, Make(EntityType.Cylinder), Make(EntityType.Plane), out shape, out reason));
      Assert.True(shape.Swapped);
      Assert.Equal(EntityType.Plane, shape.First.Type);
      Assert.Equal(EntityType.Cylinder, shape.Second.Type);

      Assert.True(MateRules.TryResolve(MateType.Tangent, Make(EntityType.Sphere), Make(EntityType.Plane), out shape, out reason));
      Assert.True(shape.Swapped);
      Assert.Equal(MateForm.TangentPlaneSphere, shape.Form);
    }

    [Fact]
    public void RoundEntitiesAreSeenInTheirRoles()
    {
      MateShape shape;
      string reason;

      // A cylinder is its axis.
      Assert.True(MateRules.TryResolve(MateType.Concentric, Make(EntityType.Cylinder), Make(EntityType.Circle), out shape, out reason));
      Assert.Equal(EntityType.Line, shape.First.Type);
      Assert.Equal(EntityType.Line, shape.Second.Type);
      Assert.Equal(new Vec3(15.0, 15.0, 0.0), shape.First.Origin);

      // A circle against a plane is the plane it lies in.
      Assert.True(MateRules.TryResolve(MateType.Coincident, Make(EntityType.Circle), Make(EntityType.Plane), out shape, out reason));
      Assert.Equal(MateForm.PlanePlane, shape.Form);
      Assert.Equal(EntityType.Plane, shape.First.Type);

      // A circle against anything else is its center.
      Assert.True(MateRules.TryResolve(MateType.Coincident, Make(EntityType.Circle), Make(EntityType.Line), out shape, out reason));
      Assert.Equal(MateForm.PointLine, shape.Form);
      Assert.Equal(new Vec3(0.0, 0.0, 30.0), shape.First.Origin);

      Assert.True(MateRules.TryResolve(MateType.Distance, Make(EntityType.Circle), Make(EntityType.Circle), out shape, out reason));
      Assert.Equal(MateForm.PointPointDistance, shape.Form);

      // A sphere is its center.
      Assert.True(MateRules.TryResolve(MateType.Coincident, Make(EntityType.Sphere), Make(EntityType.Plane), out shape, out reason));
      Assert.Equal(MateForm.PointPlane, shape.Form);
      Assert.Equal(new Vec3(4.0, 5.0, 6.0), shape.First.Origin);

      // In a mate of directions a circle faces the way its plane does.
      Assert.True(MateRules.TryResolve(MateType.Parallel, Make(EntityType.Circle), Make(EntityType.Line), out shape, out reason));
      Assert.Equal(MateForm.ParallelLinePlane, shape.Form);
      Assert.True(shape.Swapped);
      Assert.Equal(EntityType.Line, shape.First.Type);
      Assert.Equal(EntityType.Plane, shape.Second.Type);
    }

    [Theory]
    [InlineData(EntityType.Plane, EntityType.Plane, MateType.Coincident)]
    [InlineData(EntityType.Cylinder, EntityType.Cylinder, MateType.Concentric)]
    [InlineData(EntityType.Circle, EntityType.Cylinder, MateType.Concentric)]
    [InlineData(EntityType.Cylinder, EntityType.Line, MateType.Concentric)]
    [InlineData(EntityType.Sphere, EntityType.Sphere, MateType.Concentric)]
    [InlineData(EntityType.Plane, EntityType.Cylinder, MateType.Tangent)]
    [InlineData(EntityType.Cylinder, EntityType.Plane, MateType.Tangent)]
    [InlineData(EntityType.Plane, EntityType.Sphere, MateType.Tangent)]
    [InlineData(EntityType.Point, EntityType.Plane, MateType.Coincident)]
    [InlineData(EntityType.Point, EntityType.Cylinder, MateType.Coincident)]
    [InlineData(EntityType.Point, EntityType.Point, MateType.Coincident)]
    [InlineData(EntityType.Line, EntityType.Line, MateType.Coincident)]
    [InlineData(EntityType.Line, EntityType.Plane, MateType.Coincident)]
    [InlineData(EntityType.Circle, EntityType.Plane, MateType.Coincident)]
    [InlineData(EntityType.Frame, EntityType.Frame, MateType.Lock)]
    public void ThePairSuggestsAMate(EntityType a, EntityType b, MateType expected)
    {
      Assert.Equal(expected, MateRules.Suggest(Make(a), Make(b)));
    }

    [Fact]
    public void APairThatFitsNoMateSuggestsNothing()
    {
      Assert.Null(MateRules.Suggest(Make(EntityType.Frame), Make(EntityType.Plane)));
      Assert.Null(MateRules.Suggest(null, Make(EntityType.Plane)));
    }

    [Fact]
    public void FacesAndInsertsStartAntiAligned()
    {
      Assert.Equal(AlignChoice.AntiAligned, MateRules.DefaultAlign(MateForm.PlanePlane));
      Assert.Equal(AlignChoice.AntiAligned, MateRules.DefaultAlign(MateForm.Insert));
      Assert.Equal(AlignChoice.Closest, MateRules.DefaultAlign(MateForm.LineLine));
      Assert.Equal(AlignChoice.Closest, MateRules.DefaultAlign(MateForm.ParallelDirections));
      Assert.Equal(AlignChoice.Closest, MateRules.DefaultAlign(MateForm.TangentPlaneCylinder));
    }

    [Fact]
    public void FormsKnowWhetherTheyUseTheAlignment()
    {
      Assert.True(MateRules.UsesAlignment(MateForm.PlanePlane));
      Assert.True(MateRules.UsesAlignment(MateForm.LineLine));
      Assert.True(MateRules.UsesAlignment(MateForm.Insert));
      Assert.False(MateRules.UsesAlignment(MateForm.PointPoint));
      Assert.False(MateRules.UsesAlignment(MateForm.AngleDirections));
      Assert.True(MateRules.UsesSide(MateForm.TangentPlaneSphere));
      Assert.False(MateRules.UsesSide(MateForm.PlanePlane));
    }

    [Fact]
    public void AnExplicitChoiceIsKept()
    {
      MateShape shape;
      string reason;
      MateRules.TryResolve(MateType.Coincident, Make(EntityType.Plane), Make(EntityType.Plane), out shape, out reason);

      Assert.Equal(Align.Aligned, MateRules.SettleAlign(shape, AlignChoice.Aligned, Pose.Identity, Pose.Identity));
      Assert.Equal(Align.AntiAligned, MateRules.SettleAlign(shape, AlignChoice.AntiAligned, Pose.Identity, Pose.Identity));
    }

    [Fact]
    public void ClosestFollowsTheWayThePartsPoint()
    {
      MateShape shape;
      string reason;
      MateRules.TryResolve(MateType.Coincident, Make(EntityType.Plane), Make(EntityType.Plane), out shape, out reason);
      var flipped = new Pose(Quat.FromAxisAngle(Vec3.UnitX, 170.0 * TestHelp.Degrees), new Vec3(5.0, 5.0, 5.0));
      var tilted = new Pose(Quat.FromAxisAngle(Vec3.UnitX, 20.0 * TestHelp.Degrees), new Vec3(5.0, 5.0, 5.0));

      Assert.Equal(Align.Aligned, MateRules.SettleAlign(shape, AlignChoice.Closest, Pose.Identity, tilted));
      Assert.Equal(Align.AntiAligned, MateRules.SettleAlign(shape, AlignChoice.Closest, Pose.Identity, flipped));
    }

    [Fact]
    public void ClosestPicksTheSideOfThePlaneTheCylinderIsOn()
    {
      Entity plane = Entity.Plane(Vec3.Zero, Vec3.UnitZ);
      Entity cylinder = Entity.Cylinder(Vec3.Zero, Vec3.UnitX, 5.0);
      MateShape shape;
      string reason;
      MateRules.TryResolve(MateType.Tangent, plane, cylinder, out shape, out reason);

      Align above = MateRules.SettleAlign(shape, AlignChoice.Closest, Pose.Identity, Pose.FromTranslation(new Vec3(0.0, 0.0, 7.0)));
      Align below = MateRules.SettleAlign(shape, AlignChoice.Closest, Pose.Identity, Pose.FromTranslation(new Vec3(0.0, 0.0, -7.0)));

      Assert.Equal(Align.Aligned, above);
      Assert.Equal(Align.AntiAligned, below);
    }

    [Fact]
    public void ClosestPicksOutsideOrInsideTangencyForTwoCylinders()
    {
      Entity large = Entity.Cylinder(Vec3.Zero, Vec3.UnitZ, 10.0);
      Entity small = Entity.Cylinder(Vec3.Zero, Vec3.UnitZ, 2.0);
      MateShape shape;
      string reason;
      MateRules.TryResolve(MateType.Tangent, large, small, out shape, out reason);

      // Axes 11 apart: nearer to 10 + 2 than to 10 - 2.
      Align outside = MateRules.SettleAlign(shape, AlignChoice.Closest, Pose.Identity, Pose.FromTranslation(new Vec3(11.0, 0.0, 0.0)));
      // Axes 7 apart: nearer to 10 - 2.
      Align inside = MateRules.SettleAlign(shape, AlignChoice.Closest, Pose.Identity, Pose.FromTranslation(new Vec3(7.0, 0.0, 0.0)));

      Assert.Equal(Align.Aligned, outside);
      Assert.Equal(Align.AntiAligned, inside);
    }

    [Fact]
    public void AlignSignsAndFlip()
    {
      Assert.Equal(1.0, Align.Aligned.Sign());
      Assert.Equal(-1.0, Align.AntiAligned.Sign());
      Assert.Equal(Align.AntiAligned, Align.Aligned.Flipped());
      Assert.Equal(Align.Aligned, Align.AntiAligned.Flipped());
    }
  }
}
