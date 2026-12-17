using System;
using System.Globalization;

namespace AssemblyMode.Core.Math
{
  // This namespace hides System.Math from every namespace under AssemblyMode.Core,
  // so code there writes System.Math in full.

  /// <summary>
  /// A point or a direction in three dimensions, in double precision. Immutable.
  /// </summary>
  public readonly struct Vec3 : IEquatable<Vec3>
  {
    public readonly double X;
    public readonly double Y;
    public readonly double Z;

    public Vec3(double x, double y, double z)
    {
      X = x;
      Y = y;
      Z = z;
    }

    public static Vec3 Zero => new Vec3(0.0, 0.0, 0.0);
    public static Vec3 UnitX => new Vec3(1.0, 0.0, 0.0);
    public static Vec3 UnitY => new Vec3(0.0, 1.0, 0.0);
    public static Vec3 UnitZ => new Vec3(0.0, 0.0, 1.0);

    /// <summary>The component at index 0, 1 or 2.</summary>
    public double this[int index]
    {
      get
      {
        switch (index)
        {
          case 0: return X;
          case 1: return Y;
          case 2: return Z;
          default: throw new ArgumentOutOfRangeException(nameof(index));
        }
      }
    }

    public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator -(Vec3 a) => new Vec3(-a.X, -a.Y, -a.Z);
    public static Vec3 operator *(Vec3 a, double s) => new Vec3(a.X * s, a.Y * s, a.Z * s);
    public static Vec3 operator *(double s, Vec3 a) => new Vec3(a.X * s, a.Y * s, a.Z * s);
    public static Vec3 operator /(Vec3 a, double s) => new Vec3(a.X / s, a.Y / s, a.Z / s);

    public static double Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

    public static Vec3 Cross(Vec3 a, Vec3 b)
      => new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

    public double LengthSquared => X * X + Y * Y + Z * Z;

    public double Length => System.Math.Sqrt(LengthSquared);

    /// <summary>
    /// The length with a tiny floor under the square root, so the length of a zero
    /// vector still has a finite derivative.
    /// </summary>
    public double GuardedLength => System.Math.Sqrt(LengthSquared + 1e-30);

    /// <summary>The largest absolute component.</summary>
    public double MaxAbs
      => System.Math.Max(System.Math.Abs(X), System.Math.Max(System.Math.Abs(Y), System.Math.Abs(Z)));

    /// <summary>
    /// The same direction with length 1. A vector too short to have a direction
    /// (shorter than 1e-300) comes back as zero.
    /// </summary>
    public Vec3 Normalized()
    {
      double length = Length;
      return length < 1e-300 ? Zero : this / length;
    }

    /// <summary>The part of <paramref name="w"/> perpendicular to the unit vector <paramref name="u"/>.</summary>
    public static Vec3 Perp(Vec3 w, Vec3 u) => w - Dot(w, u) * u;

    public static double Distance(Vec3 a, Vec3 b) => (a - b).Length;

    public bool IsFinite
      => !(double.IsNaN(X) || double.IsInfinity(X)
        || double.IsNaN(Y) || double.IsInfinity(Y)
        || double.IsNaN(Z) || double.IsInfinity(Z));

    /// <summary>True when every component differs by at most <paramref name="tolerance"/>.</summary>
    public bool EpsilonEquals(Vec3 other, double tolerance)
      => System.Math.Abs(X - other.X) <= tolerance
      && System.Math.Abs(Y - other.Y) <= tolerance
      && System.Math.Abs(Z - other.Z) <= tolerance;

    public bool Equals(Vec3 other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);

    public override bool Equals(object obj) => obj is Vec3 other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(X, Y, Z);

    public static bool operator ==(Vec3 a, Vec3 b) => a.Equals(b);
    public static bool operator !=(Vec3 a, Vec3 b) => !a.Equals(b);

    /// <summary>The three components separated by commas, written the same in every culture.</summary>
    public override string ToString()
      => X.ToString("R", CultureInfo.InvariantCulture) + ","
       + Y.ToString("R", CultureInfo.InvariantCulture) + ","
       + Z.ToString("R", CultureInfo.InvariantCulture);
  }
}
