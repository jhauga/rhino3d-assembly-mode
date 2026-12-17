using System;
using AssemblyMode.Core.Math;

namespace AssemblyMode.Core.Model
{
  /// <summary>The geometric things a mate can relate.</summary>
  public enum EntityType
  {
    /// <summary>A point.</summary>
    Point,

    /// <summary>An endless line: a point on it and a unit direction.</summary>
    Line,

    /// <summary>An endless plane: a point on it and a unit normal.</summary>
    Plane,

    /// <summary>A circle: its center, the unit normal of its plane and its radius.</summary>
    Circle,

    /// <summary>A cylinder: its axis as a line, and its radius.</summary>
    Cylinder,

    /// <summary>A sphere: its center and its radius.</summary>
    Sphere,

    /// <summary>A whole frame: an origin and a rotation. A Lock mate relates two of them.</summary>
    Frame,
  }

  /// <summary>
  /// What a geometry reference resolves to, in the coordinates of the component it
  /// belongs to: a point, a line, a plane, a circle, a cylinder, a sphere or a frame.
  /// Immutable. Directions are kept at length 1.
  /// </summary>
  public sealed class Entity : IEquatable<Entity>
  {
    /// <summary>How far two unit directions may differ and still count as the same.</summary>
    public const double DirectionTolerance = 1e-6;

    Entity(EntityType type, Vec3 origin, Vec3 direction, double radius, Quat rotation)
    {
      Type = type;
      Origin = origin;
      Direction = direction;
      Radius = radius;
      Rotation = rotation;
    }

    public EntityType Type { get; }

    /// <summary>The point, the anchor of a line or an axis, a point on a plane, or a center.</summary>
    public Vec3 Origin { get; }

    /// <summary>The unit direction of a line or an axis, or the unit normal of a plane or a circle. Zero for a point, a sphere and a frame.</summary>
    public Vec3 Direction { get; }

    /// <summary>The radius of a circle, a cylinder or a sphere. Zero otherwise.</summary>
    public double Radius { get; }

    /// <summary>The rotation of a frame. The identity otherwise.</summary>
    public Quat Rotation { get; }

    public static Entity Point(Vec3 point)
      => new Entity(EntityType.Point, point, Vec3.Zero, 0.0, Quat.Identity);

    public static Entity Line(Vec3 anchor, Vec3 direction)
      => new Entity(EntityType.Line, anchor, direction.Normalized(), 0.0, Quat.Identity);

    public static Entity Plane(Vec3 point, Vec3 normal)
      => new Entity(EntityType.Plane, point, normal.Normalized(), 0.0, Quat.Identity);

    public static Entity Circle(Vec3 center, Vec3 normal, double radius)
      => new Entity(EntityType.Circle, center, normal.Normalized(), radius, Quat.Identity);

    public static Entity Cylinder(Vec3 anchor, Vec3 direction, double radius)
      => new Entity(EntityType.Cylinder, anchor, direction.Normalized(), radius, Quat.Identity);

    public static Entity Sphere(Vec3 center, double radius)
      => new Entity(EntityType.Sphere, center, Vec3.Zero, radius, Quat.Identity);

    public static Entity Frame(Vec3 origin, Quat rotation)
      => new Entity(EntityType.Frame, origin, Vec3.Zero, 0.0, rotation.Normalized());

    public static Entity Frame(Pose pose) => Frame(pose.Translation, pose.Rotation);

    /// <summary>
    /// An entity from numbers that were stored earlier. A direction or a rotation that
    /// already has length 1 is taken exactly as stored, so text written from an entity
    /// reads back to the same entity; one that does not is brought to length 1.
    /// </summary>
    public static Entity Restore(EntityType type, Vec3 origin, Vec3 direction, double radius, Quat rotation)
    {
      bool hasDirection = type == EntityType.Line || type == EntityType.Plane
                       || type == EntityType.Circle || type == EntityType.Cylinder;
      bool hasRadius = type == EntityType.Circle || type == EntityType.Cylinder || type == EntityType.Sphere;

      Vec3 kept = Vec3.Zero;
      if (hasDirection)
        kept = System.Math.Abs(direction.LengthSquared - 1.0) <= 1e-12 ? direction : direction.Normalized();

      Quat turn = Quat.Identity;
      if (type == EntityType.Frame)
        turn = System.Math.Abs(Quat.Dot(rotation, rotation) - 1.0) <= 1e-12 ? rotation : rotation.Normalized();

      return new Entity(type, origin, kept, hasRadius ? radius : 0.0, turn);
    }

    /// <summary>
    /// The entity of one of the frame kinds, in the frame's own coordinates: the origin
    /// as a point, a plane with its normal along the third axis, or an axis as a line.
    /// Null for a kind that is not a frame kind.
    /// </summary>
    public static Entity FromFrameKind(RefKind kind)
    {
      switch (kind)
      {
        case RefKind.Origin: return Point(Vec3.Zero);
        case RefKind.PlaneXY: return Plane(Vec3.Zero, Vec3.UnitZ);
        case RefKind.PlaneYZ: return Plane(Vec3.Zero, Vec3.UnitX);
        case RefKind.PlaneZX: return Plane(Vec3.Zero, Vec3.UnitY);
        case RefKind.AxisX: return Line(Vec3.Zero, Vec3.UnitX);
        case RefKind.AxisY: return Line(Vec3.Zero, Vec3.UnitY);
        case RefKind.AxisZ: return Line(Vec3.Zero, Vec3.UnitZ);
        default: return null;
      }
    }

    // ---- Views ------------------------------------------------------------------

    /// <summary>This entity taken as a point: a point, or the center of a circle or a sphere. Null otherwise.</summary>
    public Entity AsPoint()
    {
      switch (Type)
      {
        case EntityType.Point: return this;
        case EntityType.Circle:
        case EntityType.Sphere: return Point(Origin);
        default: return null;
      }
    }

    /// <summary>This entity taken as a line: a line, or the axis of a cylinder or a circle. Null otherwise.</summary>
    public Entity AsLine()
    {
      switch (Type)
      {
        case EntityType.Line: return this;
        case EntityType.Cylinder:
        case EntityType.Circle: return Line(Origin, Direction);
        default: return null;
      }
    }

    /// <summary>This entity taken as a plane: a plane, or the plane a circle lies in. Null otherwise.</summary>
    public Entity AsPlane()
    {
      switch (Type)
      {
        case EntityType.Plane: return this;
        case EntityType.Circle: return Plane(Origin, Direction);
        default: return null;
      }
    }

    /// <summary>The frame as a placement. The identity for anything but a frame.</summary>
    public Pose AsPose() => Type == EntityType.Frame ? new Pose(Rotation, Origin) : Pose.Identity;

    /// <summary>One lower-case word for the entity, as a label shows it: plane, cylinder, point.</summary>
    public string Word
    {
      get
      {
        switch (Type)
        {
          case EntityType.Point: return "point";
          case EntityType.Line: return "line";
          case EntityType.Plane: return "plane";
          case EntityType.Circle: return "circle";
          case EntityType.Cylinder: return "cylinder";
          case EntityType.Sphere: return "sphere";
          default: return "frame";
        }
      }
    }

    // ---- Moving and comparing ---------------------------------------------------

    /// <summary>The same entity after a rigid placement: points move, directions turn, radii stay.</summary>
    public Entity Transformed(Pose pose)
    {
      if (Type == EntityType.Frame)
        return Frame(pose * AsPose());
      return new Entity(Type, pose.Apply(Origin), pose.Rotate(Direction), Radius, Quat.Identity);
    }

    /// <summary>
    /// True when <paramref name="other"/> is the same geometric thing within
    /// <paramref name="tolerance"/> (a length). A line or a plane may be anchored at a
    /// different point of itself and still match; a direction must point the same
    /// way, because a mate's alignment depends on it.
    /// </summary>
    public bool Matches(Entity other, double tolerance, double directionTolerance = DirectionTolerance)
    {
      if (other == null || other.Type != Type)
        return false;

      switch (Type)
      {
        case EntityType.Point:
          return Vec3.Distance(Origin, other.Origin) <= tolerance;

        case EntityType.Sphere:
          return Vec3.Distance(Origin, other.Origin) <= tolerance
              && System.Math.Abs(Radius - other.Radius) <= tolerance;

        case EntityType.Plane:
          return SameDirection(other, directionTolerance)
              && System.Math.Abs(Vec3.Dot(Direction, other.Origin - Origin)) <= tolerance;

        case EntityType.Line:
          return SameDirection(other, directionTolerance)
              && Vec3.Perp(other.Origin - Origin, Direction).Length <= tolerance;

        case EntityType.Cylinder:
          return SameDirection(other, directionTolerance)
              && Vec3.Perp(other.Origin - Origin, Direction).Length <= tolerance
              && System.Math.Abs(Radius - other.Radius) <= tolerance;

        case EntityType.Circle:
          return SameDirection(other, directionTolerance)
              && Vec3.Distance(Origin, other.Origin) <= tolerance
              && System.Math.Abs(Radius - other.Radius) <= tolerance;

        default:
          return Vec3.Distance(Origin, other.Origin) <= tolerance
              && Rotation.SameRotation(other.Rotation, directionTolerance);
      }
    }

    bool SameDirection(Entity other, double directionTolerance)
      => (Direction - other.Direction).Length <= directionTolerance;

    /// <summary>Exact equality of every number. Use <see cref="Matches"/> to compare geometry.</summary>
    public bool Equals(Entity other)
      => other != null
      && Type == other.Type
      && Origin.Equals(other.Origin)
      && Direction.Equals(other.Direction)
      && Radius.Equals(other.Radius)
      && Rotation.Equals(other.Rotation);

    public override bool Equals(object obj) => Equals(obj as Entity);

    public override int GetHashCode() => HashCode.Combine(Type, Origin, Direction, Radius, Rotation);

    public override string ToString()
    {
      switch (Type)
      {
        case EntityType.Point: return "Point(" + Origin + ")";
        case EntityType.Sphere: return "Sphere(" + Origin + " r " + Format(Radius) + ")";
        case EntityType.Frame: return "Frame(" + Origin + " q " + Rotation + ")";
        case EntityType.Line:
        case EntityType.Plane: return Type + "(" + Origin + " dir " + Direction + ")";
        default: return Type + "(" + Origin + " dir " + Direction + " r " + Format(Radius) + ")";
      }
    }

    static string Format(double value) => value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
  }
}
