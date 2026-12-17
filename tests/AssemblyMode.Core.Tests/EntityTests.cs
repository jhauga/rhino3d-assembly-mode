using AssemblyMode.Core.Math;
using AssemblyMode.Core.Model;
using Xunit;

namespace AssemblyMode.Core.Tests
{
  public class EntityTests
  {
    const double Tolerance = 0.001;

    [Fact]
    public void FactoriesBringDirectionsToLengthOne()
    {
      Assert.Equal(new Vec3(0.0, 0.0, 1.0), Entity.Plane(Vec3.Zero, new Vec3(0.0, 0.0, 5.0)).Direction);
      TestHelp.Near(1.0, Entity.Line(Vec3.Zero, new Vec3(1.0, 2.0, 3.0)).Direction.Length, 1e-15);
      TestHelp.Near(1.0, Entity.Cylinder(Vec3.Zero, new Vec3(0.0, 3.0, 4.0), 5.0).Direction.Length, 1e-15);
      Assert.Equal(5.0, Entity.Circle(Vec3.Zero, Vec3.UnitZ, 5.0).Radius);
      Assert.Equal(Vec3.Zero, Entity.Point(new Vec3(1.0, 2.0, 3.0)).Direction);
    }

    [Fact]
    public void FrameKindsGiveTheFrameEntities()
    {
      Assert.Equal(Entity.Point(Vec3.Zero), Entity.FromFrameKind(RefKind.Origin));
      Assert.Equal(Entity.Plane(Vec3.Zero, Vec3.UnitZ), Entity.FromFrameKind(RefKind.PlaneXY));
      Assert.Equal(Entity.Plane(Vec3.Zero, Vec3.UnitX), Entity.FromFrameKind(RefKind.PlaneYZ));
      Assert.Equal(Entity.Plane(Vec3.Zero, Vec3.UnitY), Entity.FromFrameKind(RefKind.PlaneZX));
      Assert.Equal(Entity.Line(Vec3.Zero, Vec3.UnitX), Entity.FromFrameKind(RefKind.AxisX));
      Assert.Equal(Entity.Line(Vec3.Zero, Vec3.UnitY), Entity.FromFrameKind(RefKind.AxisY));
      Assert.Equal(Entity.Line(Vec3.Zero, Vec3.UnitZ), Entity.FromFrameKind(RefKind.AxisZ));
      Assert.Null(Entity.FromFrameKind(RefKind.Face));
      Assert.Null(Entity.FromFrameKind(RefKind.Body));
    }

    [Fact]
    public void RefKindsKnowWhatTheyAre()
    {
      Assert.True(RefKind.Origin.IsFrame());
      Assert.True(RefKind.AxisZ.IsFrame());
      Assert.False(RefKind.Face.IsFrame());
      Assert.False(RefKind.Body.IsFrame());
      Assert.True(RefKind.Face.NeedsObject());
      Assert.True(RefKind.Edge.NeedsObject());
      Assert.True(RefKind.Vertex.NeedsObject());
      Assert.False(RefKind.PlaneXY.NeedsObject());
      Assert.False(RefKind.Body.NeedsObject());
    }

    [Fact]
    public void ACircleServesAsItsCenterItsAxisAndItsPlane()
    {
      var center = new Vec3(20.0, 25.0, 30.0);
      Entity circle = Entity.Circle(center, Vec3.UnitZ, 5.0);

      Assert.Equal(Entity.Point(center), circle.AsPoint());
      Assert.Equal(Entity.Line(center, Vec3.UnitZ), circle.AsLine());
      Assert.Equal(Entity.Plane(center, Vec3.UnitZ), circle.AsPlane());
    }

    [Fact]
    public void ACylinderServesAsItsAxisOnly()
    {
      Entity cylinder = Entity.Cylinder(new Vec3(15.0, 15.0, 0.0), Vec3.UnitZ, 5.1);

      Assert.Equal(Entity.Line(new Vec3(15.0, 15.0, 0.0), Vec3.UnitZ), cylinder.AsLine());
      Assert.Null(cylinder.AsPoint());
      Assert.Null(cylinder.AsPlane());
    }

    [Fact]
    public void OtherViews()
    {
      Entity plane = Entity.Plane(Vec3.Zero, Vec3.UnitZ);
      Entity sphere = Entity.Sphere(new Vec3(1.0, 2.0, 3.0), 4.0);

      Assert.Same(plane, plane.AsPlane());
      Assert.Null(plane.AsPoint());
      Assert.Null(plane.AsLine());
      Assert.Equal(Entity.Point(new Vec3(1.0, 2.0, 3.0)), sphere.AsPoint());
      Assert.Null(sphere.AsLine());
      Assert.Null(Entity.Frame(Pose.Identity).AsPoint());
    }

    [Fact]
    public void WordsForLabels()
    {
      Assert.Equal("plane", Entity.Plane(Vec3.Zero, Vec3.UnitZ).Word);
      Assert.Equal("cylinder", Entity.Cylinder(Vec3.Zero, Vec3.UnitZ, 1.0).Word);
      Assert.Equal("point", Entity.Point(Vec3.Zero).Word);
      Assert.Equal("circle", Entity.Circle(Vec3.Zero, Vec3.UnitZ, 1.0).Word);
      Assert.Equal("line", Entity.Line(Vec3.Zero, Vec3.UnitZ).Word);
      Assert.Equal("sphere", Entity.Sphere(Vec3.Zero, 1.0).Word);
    }

    [Fact]
    public void TransformedMovesPointsAndTurnsDirections()
    {
      var pose = new Pose(Quat.FromAxisAngle(Vec3.UnitZ, 90.0 * TestHelp.Degrees), new Vec3(1.0, 2.0, 3.0));
      Entity cylinder = Entity.Cylinder(new Vec3(1.0, 0.0, 0.0), Vec3.UnitX, 5.0);

      Entity moved = cylinder.Transformed(pose);

      Assert.Equal(EntityType.Cylinder, moved.Type);
      TestHelp.Near(new Vec3(1.0, 3.0, 3.0), moved.Origin, 1e-15);
      TestHelp.Near(Vec3.UnitY, moved.Direction, 1e-15);
      Assert.Equal(5.0, moved.Radius);
    }

    [Fact]
    public void TransformedFrameComposesThePoses()
    {
      var pose = new Pose(Quat.FromAxisAngle(Vec3.UnitZ, 0.5), new Vec3(1.0, 2.0, 3.0));
      var local = new Pose(Quat.FromAxisAngle(Vec3.UnitX, 0.25), new Vec3(4.0, 5.0, 6.0));

      Pose moved = Entity.Frame(local).Transformed(pose).AsPose();

      Assert.True(moved.EpsilonEquals(pose * local, 1e-14, 1e-14));
    }

    [Fact]
    public void APlaneMatchesItselfAnchoredElsewhere()
    {
      Entity plane = Entity.Plane(new Vec3(0.0, 0.0, 10.0), Vec3.UnitZ);

      Assert.True(plane.Matches(Entity.Plane(new Vec3(40.0, -7.0, 10.0), Vec3.UnitZ), Tolerance));
      Assert.True(plane.Matches(Entity.Plane(new Vec3(0.0, 0.0, 10.0005), Vec3.UnitZ), Tolerance));
      Assert.False(plane.Matches(Entity.Plane(new Vec3(0.0, 0.0, 10.01), Vec3.UnitZ), Tolerance));
      // The same plane facing the other way is another entity: alignment depends on the normal.
      Assert.False(plane.Matches(Entity.Plane(new Vec3(0.0, 0.0, 10.0), -Vec3.UnitZ), Tolerance));
      Assert.False(plane.Matches(Entity.Plane(new Vec3(0.0, 0.0, 10.0), new Vec3(0.0, 0.001, 1.0)), Tolerance));
    }

    [Fact]
    public void ALineMatchesItselfAnchoredElsewhereAlongIt()
    {
      Entity line = Entity.Line(new Vec3(20.0, 25.0, 0.0), Vec3.UnitZ);

      Assert.True(line.Matches(Entity.Line(new Vec3(20.0, 25.0, 99.0), Vec3.UnitZ), Tolerance));
      Assert.False(line.Matches(Entity.Line(new Vec3(20.0, 25.5, 0.0), Vec3.UnitZ), Tolerance));
      Assert.False(line.Matches(Entity.Line(new Vec3(20.0, 25.0, 0.0), -Vec3.UnitZ), Tolerance));
      Assert.False(line.Matches(Entity.Cylinder(new Vec3(20.0, 25.0, 0.0), Vec3.UnitZ, 1.0), Tolerance));
    }

    [Fact]
    public void RoundEntitiesMatchByCenterAxisAndRadius()
    {
      Entity cylinder = Entity.Cylinder(new Vec3(15.0, 15.0, 0.0), Vec3.UnitZ, 5.1);
      Entity circle = Entity.Circle(new Vec3(0.0, 0.0, 30.0), Vec3.UnitZ, 5.0);
      Entity sphere = Entity.Sphere(new Vec3(1.0, 2.0, 3.0), 4.0);

      Assert.True(cylinder.Matches(Entity.Cylinder(new Vec3(15.0, 15.0, 20.0), Vec3.UnitZ, 5.1), Tolerance));
      Assert.False(cylinder.Matches(Entity.Cylinder(new Vec3(15.0, 15.0, 0.0), Vec3.UnitZ, 5.0), Tolerance));
      Assert.True(circle.Matches(Entity.Circle(new Vec3(0.0, 0.0, 30.0), Vec3.UnitZ, 5.0), Tolerance));
      Assert.False(circle.Matches(Entity.Circle(new Vec3(0.0, 0.0, 34.0), Vec3.UnitZ, 5.0), Tolerance));
      Assert.False(circle.Matches(Entity.Circle(new Vec3(0.0, 0.0, 30.0), Vec3.UnitZ, 8.0), Tolerance));
      Assert.True(sphere.Matches(Entity.Sphere(new Vec3(1.0, 2.0, 3.0005), 4.0), Tolerance));
      Assert.False(sphere.Matches(Entity.Sphere(new Vec3(1.0, 2.0, 3.0), 4.5), Tolerance));
    }

    [Fact]
    public void PointsAndFramesMatchWithinTheTolerance()
    {
      Entity point = Entity.Point(new Vec3(1.0, 2.0, 3.0));
      Entity frame = Entity.Frame(new Vec3(1.0, 2.0, 3.0), Quat.FromAxisAngle(Vec3.UnitZ, 0.5));

      Assert.True(point.Matches(Entity.Point(new Vec3(1.0005, 2.0, 3.0)), Tolerance));
      Assert.False(point.Matches(Entity.Point(new Vec3(1.01, 2.0, 3.0)), Tolerance));
      Assert.False(point.Matches(null, Tolerance));
      Assert.True(frame.Matches(Entity.Frame(new Vec3(1.0, 2.0, 3.0), Quat.FromAxisAngle(Vec3.UnitZ, 0.5)), Tolerance));
      Assert.False(frame.Matches(Entity.Frame(new Vec3(1.0, 2.0, 3.0), Quat.FromAxisAngle(Vec3.UnitZ, 0.6)), Tolerance));
    }

    [Fact]
    public void RestoreKeepsUnitDirectionsExactlyAndFixesOthers()
    {
      Vec3 unit = new Vec3(1.0, 2.0, 3.0).Normalized();

      Entity kept = Entity.Restore(EntityType.Plane, Vec3.Zero, unit, 7.0, Quat.Identity);
      Entity fixedUp = Entity.Restore(EntityType.Line, Vec3.Zero, new Vec3(0.0, 0.0, 2.0), 0.0, Quat.Identity);

      Assert.Equal(unit, kept.Direction);
      Assert.Equal(0.0, kept.Radius);
      Assert.Equal(Vec3.UnitZ, fixedUp.Direction);
    }
  }
}
