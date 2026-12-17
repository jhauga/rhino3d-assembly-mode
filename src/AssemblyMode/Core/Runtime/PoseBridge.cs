using AssemblyMode.Core.Math;
using AssemblyMode.Core.Model;
using Rhino.Geometry;

namespace AssemblyMode.Core.Runtime
{
  /// <summary>
  /// Converts between Rhino's geometry types and the plain types the solver uses.
  /// </summary>
  internal static class PoseBridge
  {
    public static Vec3 ToVec(Point3d point) => new Vec3(point.X, point.Y, point.Z);

    public static Vec3 ToVec(Vector3d vector) => new Vec3(vector.X, vector.Y, vector.Z);

    public static Point3d ToPoint(Vec3 vec) => new Point3d(vec.X, vec.Y, vec.Z);

    public static Vector3d ToVector(Vec3 vec) => new Vector3d(vec.X, vec.Y, vec.Z);

    /// <summary>A transform as sixteen numbers in row-major order.</summary>
    public static double[] ToArray(Transform xform)
    {
      var m = new double[16];
      for (int row = 0; row < 4; row++)
        for (int column = 0; column < 4; column++)
          m[row * 4 + column] = xform[row, column];
      return m;
    }

    public static Transform ToTransform(Pose pose)
    {
      double[] m = pose.ToMatrix();
      Transform xform = Transform.Identity;
      for (int row = 0; row < 4; row++)
        for (int column = 0; column < 4; column++)
          xform[row, column] = m[row * 4 + column];
      return xform;
    }

    /// <summary>The placement of a transform, or false when the transform is scaled, sheared or mirrored.</summary>
    public static bool TryGetPose(Transform xform, out Pose pose) => Pose.TryFromMatrix(ToArray(xform), out pose);

    /// <summary>
    /// An entity carried through any transform, for geometry that sits in a nested or
    /// a scaled block: points move, directions turn, radii grow with the scale. Null
    /// when the transform would not leave the entity what it is, such as a circle
    /// under a stretch.
    /// </summary>
    public static Entity Carry(Entity entity, Transform xform)
    {
      if (entity == null)
        return null;
      if (xform.IsIdentity)
        return entity;

      Point3d origin = ToPoint(entity.Origin);
      origin.Transform(xform);

      double scale = 1.0;
      bool round = entity.Type == EntityType.Circle || entity.Type == EntityType.Cylinder || entity.Type == EntityType.Sphere;
      if (round)
      {
        // A round entity stays round only when all three axes scale alike.
        double sx = new Vector3d(xform[0, 0], xform[1, 0], xform[2, 0]).Length;
        double sy = new Vector3d(xform[0, 1], xform[1, 1], xform[2, 1]).Length;
        double sz = new Vector3d(xform[0, 2], xform[1, 2], xform[2, 2]).Length;
        double largest = System.Math.Max(sx, System.Math.Max(sy, sz));
        if (largest <= 0.0 || System.Math.Abs(sx - sy) > 1e-9 * largest || System.Math.Abs(sx - sz) > 1e-9 * largest)
          return null;
        scale = sx;
      }

      Vector3d direction = ToVector(entity.Direction);
      if (!direction.IsZero)
      {
        if (entity.Type == EntityType.Plane)
        {
          // A normal turns with the inverse transpose, so that it stays square to its plane.
          Transform inverse;
          if (!xform.TryGetInverse(out inverse))
            return null;
          Transform normalMap = inverse.Transpose();
          direction.Transform(normalMap);
        }
        else
        {
          direction.Transform(xform);
        }
        if (!direction.Unitize())
          return null;
      }

      switch (entity.Type)
      {
        case EntityType.Point: return Entity.Point(ToVec(origin));
        case EntityType.Line: return Entity.Line(ToVec(origin), ToVec(direction));
        case EntityType.Plane: return Entity.Plane(ToVec(origin), ToVec(direction));
        case EntityType.Circle: return Entity.Circle(ToVec(origin), ToVec(direction), entity.Radius * scale);
        case EntityType.Cylinder: return Entity.Cylinder(ToVec(origin), ToVec(direction), entity.Radius * scale);
        case EntityType.Sphere: return Entity.Sphere(ToVec(origin), entity.Radius * scale);
        default:
          Pose pose;
          return TryGetPose(xform, out pose) ? entity.Transformed(pose) : null;
      }
    }
  }
}
