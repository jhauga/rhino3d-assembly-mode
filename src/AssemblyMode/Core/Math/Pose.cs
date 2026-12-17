using System;

namespace AssemblyMode.Core.Math
{
  /// <summary>
  /// A rigid placement: a rotation followed by a translation. A point of a body is
  /// <c>P = R p + t</c> in the world and a direction is <c>u = R u_local</c>. Immutable.
  /// </summary>
  public readonly struct Pose : IEquatable<Pose>
  {
    /// <summary>How far the 3 by 3 part of a matrix may be from a rotation and still count as rigid.</summary>
    public const double RigidTolerance = 1e-9;

    public readonly Quat Rotation;
    public readonly Vec3 Translation;

    public Pose(Quat rotation, Vec3 translation)
    {
      Rotation = rotation;
      Translation = translation;
    }

    public static Pose Identity => new Pose(Quat.Identity, Vec3.Zero);

    public static Pose FromTranslation(Vec3 translation) => new Pose(Quat.Identity, translation);

    /// <summary>A local point in the world.</summary>
    public Vec3 Apply(Vec3 point) => Rotation.Rotate(point) + Translation;

    /// <summary>A local direction in the world.</summary>
    public Vec3 Rotate(Vec3 direction) => Rotation.Rotate(direction);

    /// <summary>The placement that applies <paramref name="b"/> first and then <paramref name="a"/>.</summary>
    public static Pose operator *(Pose a, Pose b)
      => new Pose((a.Rotation * b.Rotation).Normalized(), a.Rotation.Rotate(b.Translation) + a.Translation);

    /// <summary>The placement that undoes this one.</summary>
    public Pose Inverse()
    {
      Quat inverse = Rotation.Normalized().Conjugate;
      return new Pose(inverse, -inverse.Rotate(Translation));
    }

    /// <summary>
    /// This placement moved by a small step: the translation grows by
    /// <paramref name="translationStep"/>, and the rotation is turned by the rotation
    /// vector <paramref name="rotationStep"/>, given in the world frame.
    /// </summary>
    public Pose Stepped(Vec3 translationStep, Vec3 rotationStep)
      => new Pose((Quat.Exp(rotationStep) * Rotation).Normalized(), Translation + translationStep);

    /// <summary>
    /// True when the 3 by 3 part of a row-major 4 by 4 matrix is a rotation: its rows
    /// are orthonormal within <paramref name="tolerance"/> and its determinant is
    /// positive. A scaled, sheared or mirrored matrix is not rigid.
    /// </summary>
    public static bool IsRigid(double[] matrix, double tolerance = RigidTolerance)
    {
      if (matrix == null || matrix.Length < 16)
        return false;

      var r0 = new Vec3(matrix[0], matrix[1], matrix[2]);
      var r1 = new Vec3(matrix[4], matrix[5], matrix[6]);
      var r2 = new Vec3(matrix[8], matrix[9], matrix[10]);
      if (!r0.IsFinite || !r1.IsFinite || !r2.IsFinite)
        return false;

      if (System.Math.Abs(Vec3.Dot(r0, r0) - 1.0) > tolerance) return false;
      if (System.Math.Abs(Vec3.Dot(r1, r1) - 1.0) > tolerance) return false;
      if (System.Math.Abs(Vec3.Dot(r2, r2) - 1.0) > tolerance) return false;
      if (System.Math.Abs(Vec3.Dot(r0, r1)) > tolerance) return false;
      if (System.Math.Abs(Vec3.Dot(r0, r2)) > tolerance) return false;
      if (System.Math.Abs(Vec3.Dot(r1, r2)) > tolerance) return false;

      return Vec3.Dot(r0, Vec3.Cross(r1, r2)) > 0.0;
    }

    /// <summary>
    /// The placement of a row-major 4 by 4 matrix whose 3 by 3 part is a rotation and
    /// whose last column is the translation. Check <see cref="IsRigid"/> first.
    /// </summary>
    public static Pose FromMatrix(double[] matrix)
    {
      if (matrix == null || matrix.Length < 16)
        throw new ArgumentException("A 4 by 4 matrix needs sixteen numbers.", nameof(matrix));

      var rotation = Quat.FromMatrix(new[]
      {
        matrix[0], matrix[1], matrix[2],
        matrix[4], matrix[5], matrix[6],
        matrix[8], matrix[9], matrix[10],
      });
      return new Pose(rotation, new Vec3(matrix[3], matrix[7], matrix[11]));
    }

    /// <summary>The placement of a matrix, or false when the matrix is not rigid.</summary>
    public static bool TryFromMatrix(double[] matrix, out Pose pose, double tolerance = RigidTolerance)
    {
      if (!IsRigid(matrix, tolerance))
      {
        pose = Identity;
        return false;
      }
      pose = FromMatrix(matrix);
      return true;
    }

    /// <summary>This placement as a row-major 4 by 4 matrix, the translation in the last column.</summary>
    public double[] ToMatrix()
    {
      double[] r = Rotation.ToMatrix();
      return new[]
      {
        r[0], r[1], r[2], Translation.X,
        r[3], r[4], r[5], Translation.Y,
        r[6], r[7], r[8], Translation.Z,
        0.0, 0.0, 0.0, 1.0,
      };
    }

    /// <summary>
    /// True when the translations differ by at most <paramref name="lengthTolerance"/>
    /// in every component and the rotations by at most <paramref name="angleTolerance"/> radians.
    /// </summary>
    public bool EpsilonEquals(Pose other, double lengthTolerance, double angleTolerance)
      => Translation.EpsilonEquals(other.Translation, lengthTolerance)
      && Rotation.SameRotation(other.Rotation, angleTolerance);

    public bool Equals(Pose other) => Rotation.Equals(other.Rotation) && Translation.Equals(other.Translation);

    public override bool Equals(object obj) => obj is Pose other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Rotation, Translation);

    public static bool operator ==(Pose a, Pose b) => a.Equals(b);
    public static bool operator !=(Pose a, Pose b) => !a.Equals(b);

    public override string ToString() => "q(" + Rotation + ") t(" + Translation + ")";
  }
}
