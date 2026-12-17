using System;
using System.Globalization;

namespace AssemblyMode.Core.Math
{
  /// <summary>
  /// A rotation as a unit quaternion (W + Xi + Yj + Zk). Immutable. A product
  /// <c>a * b</c> turns by <c>b</c> first and then by <c>a</c>.
  /// </summary>
  public readonly struct Quat : IEquatable<Quat>
  {
    public readonly double W;
    public readonly double X;
    public readonly double Y;
    public readonly double Z;

    public Quat(double w, double x, double y, double z)
    {
      W = w;
      X = x;
      Y = y;
      Z = z;
    }

    public static Quat Identity => new Quat(1.0, 0.0, 0.0, 0.0);

    public static Quat operator *(Quat a, Quat b) => new Quat(
      a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z,
      a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
      a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
      a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W);

    /// <summary>The opposite rotation, for a unit quaternion.</summary>
    public Quat Conjugate => new Quat(W, -X, -Y, -Z);

    public double Norm => System.Math.Sqrt(W * W + X * X + Y * Y + Z * Z);

    /// <summary>The same rotation with norm 1. A zero quaternion comes back as the identity.</summary>
    public Quat Normalized()
    {
      double norm = Norm;
      if (norm < 1e-300 || double.IsNaN(norm) || double.IsInfinity(norm))
        return Identity;
      return new Quat(W / norm, X / norm, Y / norm, Z / norm);
    }

    public static double Dot(Quat a, Quat b) => a.W * b.W + a.X * b.X + a.Y * b.Y + a.Z * b.Z;

    /// <summary>Turns a vector by this rotation.</summary>
    public Vec3 Rotate(Vec3 v)
    {
      var axis = new Vec3(X, Y, Z);
      Vec3 t = 2.0 * Vec3.Cross(axis, v);
      return v + W * t + Vec3.Cross(axis, t);
    }

    /// <summary>A turn of <paramref name="angle"/> radians about <paramref name="axis"/>, right-handed.</summary>
    public static Quat FromAxisAngle(Vec3 axis, double angle)
    {
      Vec3 unit = axis.Normalized();
      if (unit.LengthSquared == 0.0)
        return Identity;
      double half = 0.5 * angle;
      double s = System.Math.Sin(half);
      return new Quat(System.Math.Cos(half), unit.X * s, unit.Y * s, unit.Z * s);
    }

    /// <summary>
    /// The rotation whose axis is the direction of <paramref name="rotationVector"/> and
    /// whose angle, in radians, is its length (the exponential map).
    /// </summary>
    public static Quat Exp(Vec3 rotationVector)
    {
      double angle = rotationVector.Length;
      if (angle < 1e-12)
      {
        // First order: sin(a/2) / a tends to 1/2.
        return new Quat(1.0, 0.5 * rotationVector.X, 0.5 * rotationVector.Y, 0.5 * rotationVector.Z).Normalized();
      }
      double half = 0.5 * angle;
      double s = System.Math.Sin(half) / angle;
      return new Quat(System.Math.Cos(half), rotationVector.X * s, rotationVector.Y * s, rotationVector.Z * s);
    }

    /// <summary>
    /// The rotation vector of this rotation: its axis times its angle, the angle in
    /// [0, pi]. The inverse of <see cref="Exp"/>.
    /// </summary>
    public Vec3 Log()
    {
      Quat q = W < 0.0 ? new Quat(-W, -X, -Y, -Z) : this;
      var axis = new Vec3(q.X, q.Y, q.Z);
      double s = axis.Length;
      if (s < 1e-12)
        return 2.0 * axis;
      double angle = 2.0 * System.Math.Atan2(s, q.W);
      return axis * (angle / s);
    }

    /// <summary>The angle in radians, in [0, pi], of the turn that takes this rotation to <paramref name="other"/>.</summary>
    public double AngleTo(Quat other)
    {
      // Through the relative rotation and atan2, which stays exact for tiny angles
      // where an arc cosine of a dot product does not.
      Quat relative = Normalized().Conjugate * other.Normalized();
      double s = new Vec3(relative.X, relative.Y, relative.Z).Length;
      return 2.0 * System.Math.Atan2(s, System.Math.Abs(relative.W));
    }

    /// <summary>
    /// The smallest rotation that turns the direction <paramref name="from"/> onto the
    /// direction <paramref name="to"/>. Opposite directions give a half turn about a
    /// fixed axis perpendicular to <paramref name="from"/>, so the result never depends
    /// on chance.
    /// </summary>
    public static Quat FromTo(Vec3 from, Vec3 to)
    {
      Vec3 a = from.Normalized();
      Vec3 b = to.Normalized();
      if (a.LengthSquared == 0.0 || b.LengthSquared == 0.0)
        return Identity;

      double dot = Vec3.Dot(a, b);
      if (dot < -1.0 + 1e-12)
      {
        // Half turn: any axis perpendicular to a. Take the one from the world axis
        // least aligned with a.
        Vec3 helper = System.Math.Abs(a.X) <= System.Math.Abs(a.Y) && System.Math.Abs(a.X) <= System.Math.Abs(a.Z)
          ? Vec3.UnitX
          : (System.Math.Abs(a.Y) <= System.Math.Abs(a.Z) ? Vec3.UnitY : Vec3.UnitZ);
        Vec3 axis = Vec3.Cross(a, helper).Normalized();
        return new Quat(0.0, axis.X, axis.Y, axis.Z);
      }

      Vec3 cross = Vec3.Cross(a, b);
      return new Quat(1.0 + dot, cross.X, cross.Y, cross.Z).Normalized();
    }

    /// <summary>
    /// The rotation of a 3 by 3 rotation matrix given in row-major order
    /// (m[0..2] is the first row). The matrix must be a rotation.
    /// </summary>
    public static Quat FromMatrix(double[] m)
    {
      if (m == null || m.Length < 9)
        throw new ArgumentException("A 3 by 3 matrix needs nine numbers.", nameof(m));

      double r00 = m[0], r01 = m[1], r02 = m[2];
      double r10 = m[3], r11 = m[4], r12 = m[5];
      double r20 = m[6], r21 = m[7], r22 = m[8];
      double trace = r00 + r11 + r22;
      double w, x, y, z;

      if (trace > 0.0)
      {
        double s = System.Math.Sqrt(trace + 1.0) * 2.0;
        w = 0.25 * s;
        x = (r21 - r12) / s;
        y = (r02 - r20) / s;
        z = (r10 - r01) / s;
      }
      else if (r00 > r11 && r00 > r22)
      {
        double s = System.Math.Sqrt(1.0 + r00 - r11 - r22) * 2.0;
        w = (r21 - r12) / s;
        x = 0.25 * s;
        y = (r01 + r10) / s;
        z = (r02 + r20) / s;
      }
      else if (r11 > r22)
      {
        double s = System.Math.Sqrt(1.0 + r11 - r00 - r22) * 2.0;
        w = (r02 - r20) / s;
        x = (r01 + r10) / s;
        y = 0.25 * s;
        z = (r12 + r21) / s;
      }
      else
      {
        double s = System.Math.Sqrt(1.0 + r22 - r00 - r11) * 2.0;
        w = (r10 - r01) / s;
        x = (r02 + r20) / s;
        y = (r12 + r21) / s;
        z = 0.25 * s;
      }

      return new Quat(w, x, y, z).Normalized();
    }

    /// <summary>This rotation as a 3 by 3 matrix in row-major order.</summary>
    public double[] ToMatrix()
    {
      Quat q = Normalized();
      double xx = q.X * q.X, yy = q.Y * q.Y, zz = q.Z * q.Z;
      double xy = q.X * q.Y, xz = q.X * q.Z, yz = q.Y * q.Z;
      double wx = q.W * q.X, wy = q.W * q.Y, wz = q.W * q.Z;
      return new[]
      {
        1.0 - 2.0 * (yy + zz), 2.0 * (xy - wz), 2.0 * (xz + wy),
        2.0 * (xy + wz), 1.0 - 2.0 * (xx + zz), 2.0 * (yz - wx),
        2.0 * (xz - wy), 2.0 * (yz + wx), 1.0 - 2.0 * (xx + yy),
      };
    }

    /// <summary>
    /// True when both describe the same rotation within <paramref name="angleTolerance"/>
    /// radians. A quaternion and its negative are the same rotation.
    /// </summary>
    public bool SameRotation(Quat other, double angleTolerance) => AngleTo(other) <= angleTolerance;

    public bool Equals(Quat other) => W.Equals(other.W) && X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);

    public override bool Equals(object obj) => obj is Quat other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(W, X, Y, Z);

    public static bool operator ==(Quat a, Quat b) => a.Equals(b);
    public static bool operator !=(Quat a, Quat b) => !a.Equals(b);

    /// <summary>W, X, Y and Z separated by commas, written the same in every culture.</summary>
    public override string ToString()
      => W.ToString("R", CultureInfo.InvariantCulture) + ","
       + X.ToString("R", CultureInfo.InvariantCulture) + ","
       + Y.ToString("R", CultureInfo.InvariantCulture) + ","
       + Z.ToString("R", CultureInfo.InvariantCulture);
  }
}
