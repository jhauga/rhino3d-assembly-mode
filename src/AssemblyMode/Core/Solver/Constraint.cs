using System;
using AssemblyMode.Core.Model;

namespace AssemblyMode.Core.Solver
{
  /// <summary>
  /// One mate as the solver sees it: a form, the two bodies in the form's order, each
  /// body's entity in that body's coordinates, a value and two signs. Immutable.
  /// </summary>
  public sealed class Constraint
  {
    public Constraint(string name, MateForm form, Guid first, Entity firstEntity, Guid second, Entity secondEntity,
                      double value = 0.0, double s = 1.0, double k = 1.0, bool swapped = false)
    {
      Name = name ?? string.Empty;
      Form = form;
      First = first;
      FirstEntity = firstEntity ?? throw new ArgumentNullException(nameof(firstEntity));
      Second = second;
      SecondEntity = secondEntity ?? throw new ArgumentNullException(nameof(secondEntity));
      Value = value;
      S = s;
      K = k;
      Swapped = swapped;
    }

    /// <summary>The mate's name, for reports.</summary>
    public string Name { get; }

    public MateForm Form { get; }

    /// <summary>The body that owns the form's first entity. The empty id is the world.</summary>
    public Guid First { get; }

    public Entity FirstEntity { get; }

    /// <summary>The body that owns the form's second entity. The empty id is the world.</summary>
    public Guid Second { get; }

    public Entity SecondEntity { get; }

    /// <summary>A distance in model units, or an angle in degrees.</summary>
    public double Value { get; }

    /// <summary>
    /// +1 when the two directions point the same way, -1 when they oppose. Zero means
    /// "whichever is nearer when the solve starts", which only the tangent of two
    /// cylinders uses.
    /// </summary>
    public double S { get; }

    /// <summary>The tangent side: +1 or -1.</summary>
    public double K { get; }

    /// <summary>True when the mate's reference B owns the first entity and its reference A the second.</summary>
    public bool Swapped { get; }

    /// <summary>The same constraint with another direction sign.</summary>
    public Constraint WithS(double s)
      => new Constraint(Name, Form, First, FirstEntity, Second, SecondEntity, Value, s, K, Swapped);

    /// <summary>True when the constraint is on this body.</summary>
    public bool Touches(Guid body) => First == body || Second == body;

    /// <summary>
    /// Builds the constraint of a mate from its two entities, each in its own
    /// component's coordinates. Returns false, with a reason to show the user, when
    /// the mate's type does not accept the pair or both references are on one
    /// component.
    /// </summary>
    public static bool TryFromMate(Mate mate, Entity entityA, Entity entityB, out Constraint constraint, out string reason)
    {
      if (mate == null) throw new ArgumentNullException(nameof(mate));
      constraint = null;

      if (mate.A.Component == mate.B.Component)
      {
        reason = "A mate needs two different components, or one component and the world.";
        return false;
      }

      MateShape shape;
      if (!MateRules.TryResolve(mate.Type, entityA, entityB, out shape, out reason))
        return false;

      Guid first = shape.Swapped ? mate.B.Component : mate.A.Component;
      Guid second = shape.Swapped ? mate.A.Component : mate.B.Component;
      // Only Distance, Angle and Insert carry a value; a Coincident mate is the zero distance.
      double value = mate.HasValue ? mate.Value : 0.0;
      constraint = Create(mate.Name, shape, first, second, value, mate.Align);
      return true;
    }

    /// <summary>
    /// Builds a constraint from a resolved shape. The alignment becomes the direction
    /// sign or the tangent side, whichever the form has, and an angle that the angle
    /// equation cannot solve is turned into the parallel or perpendicular form.
    /// </summary>
    public static Constraint Create(string name, MateShape shape, Guid first, Guid second, double value, Align align)
    {
      if (shape == null) throw new ArgumentNullException(nameof(shape));

      MateForm form = shape.Form;
      double s = 1.0;
      double k = 1.0;

      if (MateRules.UsesAlignment(form))
        s = align.Sign();
      if (MateRules.UsesSide(form))
        k = align.Sign();
      if (form == MateForm.TangentCylinderCylinder)
        s = 0.0;

      if (form == MateForm.AngleDirections)
      {
        // cos has no slope at 0 and 180 degrees, so those two are solved as parallel.
        double angle = System.Math.Abs(Wrap(value));
        if (angle <= MateRules.AngleSnapDegrees)
        {
          form = MateForm.ParallelDirections;
          s = 1.0;
        }
        else if (180.0 - angle <= MateRules.AngleSnapDegrees)
        {
          form = MateForm.ParallelDirections;
          s = -1.0;
        }
      }
      else if (form == MateForm.AngleLinePlane)
      {
        // sin has no slope at 90 and -90 degrees: the line stands on the plane.
        double angle = Wrap(value);
        if (System.Math.Abs(angle - 90.0) <= MateRules.AngleSnapDegrees)
        {
          form = MateForm.PerpendicularLinePlane;
          s = 1.0;
        }
        else if (System.Math.Abs(angle + 90.0) <= MateRules.AngleSnapDegrees)
        {
          form = MateForm.PerpendicularLinePlane;
          s = -1.0;
        }
      }

      bool takesValue = form == MateForm.PlanePlane || form == MateForm.PointPointDistance
                     || form == MateForm.PointLineDistance || form == MateForm.PointPlane
                     || form == MateForm.LineLineDistance || form == MateForm.LinePlane
                     || form == MateForm.AngleDirections || form == MateForm.AngleLinePlane
                     || form == MateForm.Insert;

      return new Constraint(name, form, first, shape.First, second, shape.Second,
                            takesValue ? value : 0.0, s, k, shape.Swapped);
    }

    /// <summary>An angle in degrees brought into the range from -180 (exclusive) to 180.</summary>
    static double Wrap(double degrees)
    {
      double wrapped = degrees % 360.0;
      if (wrapped > 180.0)
        wrapped -= 360.0;
      else if (wrapped <= -180.0)
        wrapped += 360.0;
      return wrapped;
    }

    public override string ToString() => Name + " (" + Form + ")";
  }
}
