using AssemblyMode.Core.Math;

namespace AssemblyMode.Core.Model
{
  /// <summary>
  /// The shape of the equations a mate turns into. Each value is one row of the mate
  /// table: a pair of roles and the residuals the solver drives to zero for it. In the
  /// notes, 1 and 2 are the first and second entity, <c>s</c> is +1 for aligned and -1
  /// for anti-aligned, <c>k</c> is the tangent side, <c>d</c> a distance, <c>a</c> an
  /// angle, and <c>perp(w, u)</c> is the part of w perpendicular to u.
  /// </summary>
  public enum MateForm
  {
    /// <summary>Plane, Plane: n1 - s n2; n1 . (O2 - O1) - d. Coincident with d = 0, or Distance.</summary>
    PlanePlane,

    /// <summary>Point, Point: P1 - P2. Coincident, or Concentric of spheres.</summary>
    PointPoint,

    /// <summary>Point, Point: length(P1 - P2) - d. Distance.</summary>
    PointPointDistance,

    /// <summary>Point, Line: perp(P - A, u). Coincident.</summary>
    PointLine,

    /// <summary>Point, Line: length(perp(P - A, u)) - d. Distance.</summary>
    PointLineDistance,

    /// <summary>Point, Plane: n . (P - O) - d. Coincident with d = 0, or Distance.</summary>
    PointPlane,

    /// <summary>Line, Line: u1 - s u2; perp(A2 - A1, u1). Coincident, or Concentric of axes.</summary>
    LineLine,

    /// <summary>Line, Line: u1 - s u2; length(perp(A2 - A1, u1)) - d. Distance.</summary>
    LineLineDistance,

    /// <summary>Line, Plane: u . n; n . (A - O) - d. Coincident with d = 0, or Distance.</summary>
    LinePlane,

    /// <summary>Two directions (two planes or two lines): a1 . a2 - cos(a). Angle.</summary>
    AngleDirections,

    /// <summary>Line, Plane: u . n - sin(a). Angle.</summary>
    AngleLinePlane,

    /// <summary>Two directions: a1 - s a2. Parallel.</summary>
    ParallelDirections,

    /// <summary>Line, Plane: u . n. Parallel.</summary>
    ParallelLinePlane,

    /// <summary>Two directions: a1 . a2. Perpendicular.</summary>
    PerpendicularDirections,

    /// <summary>Line, Plane: u - s n. Perpendicular.</summary>
    PerpendicularLinePlane,

    /// <summary>Plane, Cylinder: u . n; n . (A - O) - k r. Tangent.</summary>
    TangentPlaneCylinder,

    /// <summary>Plane, Sphere: n . (C - O) - k r. Tangent.</summary>
    TangentPlaneSphere,

    /// <summary>Cylinder, Cylinder: u1 - s u2; length(perp(A2 - A1, u1)) - (r1 + k r2). Tangent.</summary>
    TangentCylinderCylinder,

    /// <summary>Circle, Circle: n1 - s n2; perp(C2 - C1, n1); n1 . (C2 - C1) - d. Insert.</summary>
    Insert,

    /// <summary>Frame, Frame: the relative rotation as a rotation vector; the relative translation. Lock.</summary>
    Lock,
  }

  /// <summary>
  /// How one mate's two entities fit a <see cref="MateForm"/>: which form, which of
  /// the two references plays the form's first role, and the two entities seen in
  /// their roles (a circle as its plane, a cylinder as its axis).
  /// </summary>
  public sealed class MateShape
  {
    public MateShape(MateForm form, bool swapped, Entity first, Entity second)
    {
      Form = form;
      Swapped = swapped;
      First = first;
      Second = second;
    }

    public MateForm Form { get; }

    /// <summary>True when reference B plays the form's first role and reference A its second.</summary>
    public bool Swapped { get; }

    /// <summary>The entity in the form's first role, in its own component's coordinates.</summary>
    public Entity First { get; }

    /// <summary>The entity in the form's second role, in its own component's coordinates.</summary>
    public Entity Second { get; }

    /// <summary>How many of the six movements between two free parts this form takes away.</summary>
    public int Removes => MateRules.Removes(Form);
  }

  /// <summary>
  /// The mate table as data: which pairs of entities each mate type accepts, the form
  /// each pair takes, how much freedom the form removes, and the alignment a new mate
  /// starts with.
  /// </summary>
  public static class MateRules
  {
    /// <summary>An angle this close to 0 or 180 degrees is solved as a parallel mate, and one this close to 90 as a perpendicular one.</summary>
    public const double AngleSnapDegrees = 1e-6;

    enum Role { None, Point, Line, Plane }

    /// <summary>
    /// Fits the two entities of a mate to a form. Returns false, with a reason to show
    /// the user, when the type does not accept the pair.
    /// </summary>
    public static bool TryResolve(MateType type, Entity a, Entity b, out MateShape shape, out string reason)
    {
      shape = null;
      reason = null;
      if (a == null || b == null)
      {
        reason = "A mate needs two entities.";
        return false;
      }

      switch (type)
      {
        case MateType.Coincident:
          shape = Positional(a, b, false);
          if (shape == null)
            reason = "A Coincident mate needs planes, lines or points.";
          break;

        case MateType.Distance:
          shape = Positional(a, b, true);
          if (shape == null)
            reason = "A Distance mate needs planes, lines or points.";
          break;

        case MateType.Concentric:
          shape = Concentric(a, b);
          if (shape == null)
            reason = "A Concentric mate needs two axes (cylinders, circles or lines), or a sphere and a sphere or a point.";
          break;

        case MateType.Angle:
          shape = Directional(a, b, MateForm.AngleDirections, MateForm.AngleLinePlane);
          if (shape == null)
            reason = "An Angle mate needs planes or lines.";
          break;

        case MateType.Parallel:
          shape = Directional(a, b, MateForm.ParallelDirections, MateForm.ParallelLinePlane);
          if (shape == null)
            reason = "A Parallel mate needs planes or lines.";
          break;

        case MateType.Perpendicular:
          shape = Directional(a, b, MateForm.PerpendicularDirections, MateForm.PerpendicularLinePlane);
          if (shape == null)
            reason = "A Perpendicular mate needs planes or lines.";
          break;

        case MateType.Tangent:
          shape = Tangent(a, b);
          if (shape == null)
            reason = "A Tangent mate needs a plane and a cylinder, a plane and a sphere, or two cylinders.";
          break;

        case MateType.Insert:
          if (a.Type == EntityType.Circle && b.Type == EntityType.Circle)
            shape = new MateShape(MateForm.Insert, false, a, b);
          else
            reason = "An Insert mate needs two circles, such as the edges of a pin's shoulder and of a hole.";
          break;

        case MateType.Lock:
          if (a.Type == EntityType.Frame && b.Type == EntityType.Frame)
            shape = new MateShape(MateForm.Lock, false, a, b);
          else
            reason = "A Lock mate needs two components.";
          break;
      }

      return shape != null;
    }

    /// <summary>True when the type accepts the pair.</summary>
    public static bool Accepts(MateType type, Entity a, Entity b)
    {
      MateShape shape;
      string reason;
      return TryResolve(type, a, b, out shape, out reason);
    }

    /// <summary>
    /// The mate a pair of entities suggests: two planes give Coincident, two axes
    /// Concentric, a plane with a cylinder or a sphere Tangent, two frames Lock, and
    /// anything with a point Coincident. Null when no mate fits the pair.
    /// </summary>
    public static MateType? Suggest(Entity a, Entity b)
    {
      if (a == null || b == null)
        return null;

      if (a.Type == EntityType.Frame && b.Type == EntityType.Frame)
        return MateType.Lock;
      if (a.Type == EntityType.Plane && b.Type == EntityType.Plane)
        return MateType.Coincident;
      if ((IsRound(a) && IsAxis(b)) || (IsAxis(a) && IsRound(b)))
        return MateType.Concentric;
      if (a.Type == EntityType.Sphere && b.Type == EntityType.Sphere)
        return MateType.Concentric;
      if (Accepts(MateType.Tangent, a, b))
        return MateType.Tangent;

      foreach (MateType type in new[] { MateType.Coincident, MateType.Concentric })
      {
        if (Accepts(type, a, b))
          return type;
      }
      return null;
    }

    /// <summary>How many of the six movements between two free parts a form takes away.</summary>
    public static int Removes(MateForm form)
    {
      switch (form)
      {
        case MateForm.PlanePlane: return 3;
        case MateForm.PointPoint: return 3;
        case MateForm.PointPointDistance: return 1;
        case MateForm.PointLine: return 2;
        case MateForm.PointLineDistance: return 1;
        case MateForm.PointPlane: return 1;
        case MateForm.LineLine: return 4;
        case MateForm.LineLineDistance: return 3;
        case MateForm.LinePlane: return 2;
        case MateForm.AngleDirections: return 1;
        case MateForm.AngleLinePlane: return 1;
        case MateForm.ParallelDirections: return 2;
        case MateForm.ParallelLinePlane: return 1;
        case MateForm.PerpendicularDirections: return 1;
        case MateForm.PerpendicularLinePlane: return 2;
        case MateForm.TangentPlaneCylinder: return 2;
        case MateForm.TangentPlaneSphere: return 1;
        case MateForm.TangentCylinderCylinder: return 3;
        case MateForm.Insert: return 5;
        default: return 6;
      }
    }

    /// <summary>True when the form's equations hold a direction sign that the alignment sets.</summary>
    public static bool UsesAlignment(MateForm form)
    {
      switch (form)
      {
        case MateForm.PlanePlane:
        case MateForm.LineLine:
        case MateForm.LineLineDistance:
        case MateForm.ParallelDirections:
        case MateForm.PerpendicularLinePlane:
        case MateForm.Insert:
          return true;
        default:
          return false;
      }
    }

    /// <summary>True when the form's equations hold a tangent side, which the alignment records.</summary>
    public static bool UsesSide(MateForm form)
      => form == MateForm.TangentPlaneCylinder
      || form == MateForm.TangentPlaneSphere
      || form == MateForm.TangentCylinderCylinder;

    /// <summary>
    /// The alignment a new mate starts with: two faces meet anti-aligned, an insert
    /// seats anti-aligned, and everything else stays the way the parts already point.
    /// </summary>
    public static AlignChoice DefaultAlign(MateForm form)
    {
      switch (form)
      {
        case MateForm.PlanePlane:
        case MateForm.Insert:
          return AlignChoice.AntiAligned;
        default:
          return AlignChoice.Closest;
      }
    }

    /// <summary>
    /// Settles an alignment choice into a stored value. Closest takes whichever
    /// alignment, or tangent side, is nearer to where the two components stand now.
    /// <paramref name="firstPose"/> and <paramref name="secondPose"/> are the placements
    /// of the components that own the shape's first and second entity.
    /// </summary>
    public static Align SettleAlign(MateShape shape, AlignChoice choice, Pose firstPose, Pose secondPose)
    {
      if (choice == AlignChoice.Aligned)
        return Align.Aligned;
      if (choice == AlignChoice.AntiAligned)
        return Align.AntiAligned;
      if (shape == null)
        return Align.Aligned;

      Entity first = shape.First.Transformed(firstPose);
      Entity second = shape.Second.Transformed(secondPose);

      switch (shape.Form)
      {
        case MateForm.TangentPlaneCylinder:
        case MateForm.TangentPlaneSphere:
          // Which side of the plane the axis or the center is on.
          return Vec3.Dot(first.Direction, second.Origin - first.Origin) >= 0.0 ? Align.Aligned : Align.AntiAligned;

        case MateForm.TangentCylinderCylinder:
        {
          // Outside tangency keeps the axes r1 + r2 apart, inside tangency |r1 - r2|.
          double apart = Vec3.Perp(second.Origin - first.Origin, first.Direction).Length;
          double outside = System.Math.Abs(apart - (first.Radius + second.Radius));
          double inside = System.Math.Abs(apart - System.Math.Abs(first.Radius - second.Radius));
          return outside <= inside ? Align.Aligned : Align.AntiAligned;
        }

        default:
          return Vec3.Dot(first.Direction, second.Direction) >= 0.0 ? Align.Aligned : Align.AntiAligned;
      }
    }

    // ---- The rows of the table --------------------------------------------------

    /// <summary>Coincident and Distance: planes, lines and points in any pairing.</summary>
    static MateShape Positional(Entity a, Entity b, bool distance)
    {
      Role roleA = PositionalRole(a, b);
      Role roleB = PositionalRole(b, a);
      if (roleA == Role.None || roleB == Role.None)
        return null;

      // The forms list their roles in the order Point, Line, Plane.
      bool swapped = roleA > roleB;
      Entity first = View(swapped ? b : a, swapped ? roleB : roleA);
      Entity second = View(swapped ? a : b, swapped ? roleA : roleB);
      Role low = swapped ? roleB : roleA;
      Role high = swapped ? roleA : roleB;

      MateForm form;
      if (low == Role.Point && high == Role.Point)
        form = distance ? MateForm.PointPointDistance : MateForm.PointPoint;
      else if (low == Role.Point && high == Role.Line)
        form = distance ? MateForm.PointLineDistance : MateForm.PointLine;
      else if (low == Role.Point && high == Role.Plane)
        form = MateForm.PointPlane;
      else if (low == Role.Line && high == Role.Line)
        form = distance ? MateForm.LineLineDistance : MateForm.LineLine;
      else if (low == Role.Line && high == Role.Plane)
        form = MateForm.LinePlane;
      else
        form = MateForm.PlanePlane;

      return new MateShape(form, swapped, first, second);
    }

    /// <summary>
    /// The role an entity plays in a Coincident or Distance mate. A circle is its plane
    /// against a plane, and its center against anything else.
    /// </summary>
    static Role PositionalRole(Entity entity, Entity partner)
    {
      switch (entity.Type)
      {
        case EntityType.Plane: return Role.Plane;
        case EntityType.Line:
        case EntityType.Cylinder: return Role.Line;
        case EntityType.Point:
        case EntityType.Sphere: return Role.Point;
        case EntityType.Circle: return partner.Type == EntityType.Plane ? Role.Plane : Role.Point;
        default: return Role.None;
      }
    }

    static MateShape Concentric(Entity a, Entity b)
    {
      if (IsAxis(a) && IsAxis(b))
        return new MateShape(MateForm.LineLine, false, a.AsLine(), b.AsLine());

      bool sphereA = a.Type == EntityType.Sphere;
      bool sphereB = b.Type == EntityType.Sphere;
      bool centerA = sphereA || a.Type == EntityType.Point;
      bool centerB = sphereB || b.Type == EntityType.Point;
      if ((sphereA || sphereB) && centerA && centerB)
        return new MateShape(MateForm.PointPoint, false, a.AsPoint(), b.AsPoint());

      return null;
    }

    /// <summary>Angle, Parallel and Perpendicular: two planes, two lines, or a line and a plane.</summary>
    static MateShape Directional(Entity a, Entity b, MateForm sameKind, MateForm linePlane)
    {
      Role roleA = DirectionalRole(a);
      Role roleB = DirectionalRole(b);
      if (roleA == Role.None || roleB == Role.None)
        return null;

      if (roleA == roleB)
        return new MateShape(sameKind, false, View(a, roleA), View(b, roleB));

      bool swapped = roleA == Role.Plane;
      return swapped
        ? new MateShape(linePlane, true, View(b, roleB), View(a, roleA))
        : new MateShape(linePlane, false, View(a, roleA), View(b, roleB));
    }

    /// <summary>The role an entity plays in a mate of directions. A circle faces the way its plane does.</summary>
    static Role DirectionalRole(Entity entity)
    {
      switch (entity.Type)
      {
        case EntityType.Plane:
        case EntityType.Circle: return Role.Plane;
        case EntityType.Line:
        case EntityType.Cylinder: return Role.Line;
        default: return Role.None;
      }
    }

    static MateShape Tangent(Entity a, Entity b)
    {
      if (a.Type == EntityType.Plane && b.Type == EntityType.Cylinder)
        return new MateShape(MateForm.TangentPlaneCylinder, false, a, b);
      if (a.Type == EntityType.Cylinder && b.Type == EntityType.Plane)
        return new MateShape(MateForm.TangentPlaneCylinder, true, b, a);
      if (a.Type == EntityType.Plane && b.Type == EntityType.Sphere)
        return new MateShape(MateForm.TangentPlaneSphere, false, a, b);
      if (a.Type == EntityType.Sphere && b.Type == EntityType.Plane)
        return new MateShape(MateForm.TangentPlaneSphere, true, b, a);
      if (a.Type == EntityType.Cylinder && b.Type == EntityType.Cylinder)
        return new MateShape(MateForm.TangentCylinderCylinder, false, a, b);
      return null;
    }

    static Entity View(Entity entity, Role role)
    {
      switch (role)
      {
        case Role.Point: return entity.AsPoint();
        case Role.Line: return entity.AsLine();
        case Role.Plane: return entity.AsPlane();
        default: return null;
      }
    }

    /// <summary>Something with an axis: a cylinder, a circle or a line.</summary>
    static bool IsAxis(Entity entity)
      => entity.Type == EntityType.Cylinder || entity.Type == EntityType.Circle || entity.Type == EntityType.Line;

    /// <summary>Something round, whose axis is the natural thing to mate: a cylinder or a circle.</summary>
    static bool IsRound(Entity entity)
      => entity.Type == EntityType.Cylinder || entity.Type == EntityType.Circle;
  }
}
