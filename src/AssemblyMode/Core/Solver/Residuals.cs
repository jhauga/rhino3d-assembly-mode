using System;
using AssemblyMode.Core.Math;
using AssemblyMode.Core.Model;

namespace AssemblyMode.Core.Solver
{
  /// <summary>
  /// The equations of every mate form. A residual is zero when its mate holds. A
  /// residual that measures a direction is a plain number; one that measures a length
  /// is divided by the group's characteristic length, so the two weigh the same.
  /// </summary>
  public static class Residuals
  {
    /// <summary>How many residuals a form has.</summary>
    public static int Count(MateForm form)
    {
      switch (form)
      {
        case MateForm.PlanePlane: return 4;
        case MateForm.PointPoint: return 3;
        case MateForm.PointPointDistance: return 1;
        case MateForm.PointLine: return 3;
        case MateForm.PointLineDistance: return 1;
        case MateForm.PointPlane: return 1;
        case MateForm.LineLine: return 6;
        case MateForm.LineLineDistance: return 4;
        case MateForm.LinePlane: return 2;
        case MateForm.AngleDirections: return 1;
        case MateForm.AngleLinePlane: return 1;
        case MateForm.ParallelDirections: return 3;
        case MateForm.ParallelLinePlane: return 1;
        case MateForm.PerpendicularDirections: return 1;
        case MateForm.PerpendicularLinePlane: return 3;
        case MateForm.TangentPlaneCylinder: return 2;
        case MateForm.TangentPlaneSphere: return 1;
        case MateForm.TangentCylinderCylinder: return 4;
        case MateForm.Insert: return 7;
        default: return 6;
      }
    }

    /// <summary>True when residual <paramref name="row"/> of a form measures a length, false when it measures a direction.</summary>
    public static bool IsLength(MateForm form, int row)
    {
      switch (form)
      {
        case MateForm.PlanePlane: return row == 3;
        case MateForm.PointPoint: return true;
        case MateForm.PointPointDistance: return true;
        case MateForm.PointLine: return true;
        case MateForm.PointLineDistance: return true;
        case MateForm.PointPlane: return true;
        case MateForm.LineLine: return row >= 3;
        case MateForm.LineLineDistance: return row == 3;
        case MateForm.LinePlane: return row == 1;
        case MateForm.TangentPlaneCylinder: return row == 1;
        case MateForm.TangentPlaneSphere: return true;
        case MateForm.TangentCylinderCylinder: return row == 3;
        case MateForm.Insert: return row >= 3;
        case MateForm.Lock: return row >= 3;
        default: return false;
      }
    }

    /// <summary>
    /// Writes the residuals of a constraint into <paramref name="into"/> from
    /// <paramref name="offset"/> on, for the two bodies standing at
    /// <paramref name="first"/> and <paramref name="second"/>. <paramref name="length"/>
    /// is the group's characteristic length.
    /// </summary>
    public static void Evaluate(Constraint constraint, Pose first, Pose second, double length, double[] into, int offset)
    {
      if (constraint == null) throw new ArgumentNullException(nameof(constraint));
      if (into == null) throw new ArgumentNullException(nameof(into));

      Entity e1 = constraint.FirstEntity;
      Entity e2 = constraint.SecondEntity;
      double s = constraint.S;
      double k = constraint.K;
      double value = constraint.Value;
      double inverse = 1.0 / length;

      if (constraint.Form == MateForm.Lock)
      {
        Pose frame1 = first * e1.AsPose();
        Pose frame2 = second * e2.AsPose();
        Put(into, offset, (frame2.Rotation * frame1.Rotation.Conjugate).Log());
        Put(into, offset + 3, (frame2.Translation - frame1.Translation) * inverse);
        return;
      }

      Vec3 o1 = first.Apply(e1.Origin);
      Vec3 o2 = second.Apply(e2.Origin);
      Vec3 d1 = first.Rotate(e1.Direction);
      Vec3 d2 = second.Rotate(e2.Direction);

      switch (constraint.Form)
      {
        case MateForm.PlanePlane:
          Put(into, offset, d1 - s * d2);
          into[offset + 3] = (Vec3.Dot(d1, o2 - o1) - value) * inverse;
          break;

        case MateForm.PointPoint:
          Put(into, offset, (o1 - o2) * inverse);
          break;

        case MateForm.PointPointDistance:
          into[offset] = ((o1 - o2).GuardedLength - value) * inverse;
          break;

        case MateForm.PointLine:
          Put(into, offset, Vec3.Perp(o1 - o2, d2) * inverse);
          break;

        case MateForm.PointLineDistance:
          into[offset] = (Vec3.Perp(o1 - o2, d2).GuardedLength - value) * inverse;
          break;

        case MateForm.PointPlane:
          into[offset] = (Vec3.Dot(d2, o1 - o2) - value) * inverse;
          break;

        case MateForm.LineLine:
          Put(into, offset, d1 - s * d2);
          Put(into, offset + 3, Vec3.Perp(o2 - o1, d1) * inverse);
          break;

        case MateForm.LineLineDistance:
          Put(into, offset, d1 - s * d2);
          into[offset + 3] = (Vec3.Perp(o2 - o1, d1).GuardedLength - value) * inverse;
          break;

        case MateForm.LinePlane:
          into[offset] = Vec3.Dot(d1, d2);
          into[offset + 1] = (Vec3.Dot(d2, o1 - o2) - value) * inverse;
          break;

        case MateForm.AngleDirections:
          into[offset] = Vec3.Dot(d1, d2) - System.Math.Cos(value * System.Math.PI / 180.0);
          break;

        case MateForm.AngleLinePlane:
          into[offset] = Vec3.Dot(d1, d2) - System.Math.Sin(value * System.Math.PI / 180.0);
          break;

        case MateForm.ParallelDirections:
        case MateForm.PerpendicularLinePlane:
          Put(into, offset, d1 - s * d2);
          break;

        case MateForm.ParallelLinePlane:
        case MateForm.PerpendicularDirections:
          into[offset] = Vec3.Dot(d1, d2);
          break;

        case MateForm.TangentPlaneCylinder:
          into[offset] = Vec3.Dot(d2, d1);
          into[offset + 1] = (Vec3.Dot(d1, o2 - o1) - k * e2.Radius) * inverse;
          break;

        case MateForm.TangentPlaneSphere:
          into[offset] = (Vec3.Dot(d1, o2 - o1) - k * e2.Radius) * inverse;
          break;

        case MateForm.TangentCylinderCylinder:
          Put(into, offset, d1 - s * d2);
          into[offset + 3] = (Vec3.Perp(o2 - o1, d1).GuardedLength - System.Math.Abs(e1.Radius + k * e2.Radius)) * inverse;
          break;

        case MateForm.Insert:
          Put(into, offset, d1 - s * d2);
          Put(into, offset + 3, Vec3.Perp(o2 - o1, d1) * inverse);
          into[offset + 6] = (Vec3.Dot(d1, o2 - o1) - value) * inverse;
          break;

        default:
          throw new ArgumentException("Unknown mate form " + constraint.Form + ".", nameof(constraint));
      }
    }

    /// <summary>
    /// The slopes of every residual of a constraint with respect to the four world
    /// quantities it is built from: the anchor and the direction of the first entity
    /// (<paramref name="o1"/>, <paramref name="d1"/>) and of the second
    /// (<paramref name="o2"/>, <paramref name="d2"/>). Row i of each output array is
    /// the gradient of residual i. Not for the Lock form, whose residual is built from
    /// two frames.
    /// </summary>
    public static void Gradients(Constraint constraint, Vec3 o1, Vec3 d1, Vec3 o2, Vec3 d2, double length,
                                 Vec3[] gO1, Vec3[] gD1, Vec3[] gO2, Vec3[] gD2)
    {
      if (constraint == null) throw new ArgumentNullException(nameof(constraint));
      int count = Count(constraint.Form);
      for (int i = 0; i < count; i++)
      {
        gO1[i] = Vec3.Zero;
        gD1[i] = Vec3.Zero;
        gO2[i] = Vec3.Zero;
        gD2[i] = Vec3.Zero;
      }

      double s = constraint.S;
      double inverse = 1.0 / length;

      switch (constraint.Form)
      {
        case MateForm.PlanePlane:
          DirectionRows(0, s, gD1, gD2);
          AlongFirst(3, o1, d1, o2, inverse, gO1, gD1, gO2);
          break;

        case MateForm.PointPoint:
          for (int i = 0; i < 3; i++)
          {
            gO1[i] = Axis(i) * inverse;
            gO2[i] = Axis(i) * -inverse;
          }
          break;

        case MateForm.PointPointDistance:
        {
          Vec3 w = o1 - o2;
          Vec3 unit = w / w.GuardedLength;
          gO1[0] = unit * inverse;
          gO2[0] = unit * -inverse;
          break;
        }

        case MateForm.PointLine:
          // perp(o1 - o2, d2): the point is the first entity and the line the second.
          PerpRows(0, o1 - o2, d2, inverse, gO1, gO2, gD2);
          break;

        case MateForm.PointLineDistance:
          PerpLengthRow(0, o1 - o2, d2, inverse, gO1, gO2, gD2);
          break;

        case MateForm.PointPlane:
          // d2 . (o1 - o2)
          gO1[0] = d2 * inverse;
          gO2[0] = d2 * -inverse;
          gD2[0] = (o1 - o2) * inverse;
          break;

        case MateForm.LineLine:
          DirectionRows(0, s, gD1, gD2);
          // perp(o2 - o1, d1)
          PerpRows(3, o2 - o1, d1, inverse, gO2, gO1, gD1);
          break;

        case MateForm.LineLineDistance:
        case MateForm.TangentCylinderCylinder:
          DirectionRows(0, s, gD1, gD2);
          PerpLengthRow(3, o2 - o1, d1, inverse, gO2, gO1, gD1);
          break;

        case MateForm.LinePlane:
          gD1[0] = d2;
          gD2[0] = d1;
          // d2 . (o1 - o2)
          gO1[1] = d2 * inverse;
          gO2[1] = d2 * -inverse;
          gD2[1] = (o1 - o2) * inverse;
          break;

        case MateForm.AngleDirections:
        case MateForm.AngleLinePlane:
        case MateForm.ParallelLinePlane:
        case MateForm.PerpendicularDirections:
          gD1[0] = d2;
          gD2[0] = d1;
          break;

        case MateForm.ParallelDirections:
        case MateForm.PerpendicularLinePlane:
          DirectionRows(0, s, gD1, gD2);
          break;

        case MateForm.TangentPlaneCylinder:
          gD1[0] = d2;
          gD2[0] = d1;
          AlongFirst(1, o1, d1, o2, inverse, gO1, gD1, gO2);
          break;

        case MateForm.TangentPlaneSphere:
          AlongFirst(0, o1, d1, o2, inverse, gO1, gD1, gO2);
          break;

        case MateForm.Insert:
          DirectionRows(0, s, gD1, gD2);
          PerpRows(3, o2 - o1, d1, inverse, gO2, gO1, gD1);
          AlongFirst(6, o1, d1, o2, inverse, gO1, gD1, gO2);
          break;

        default:
          throw new ArgumentException("The form " + constraint.Form + " has no gradients of this kind.", nameof(constraint));
      }
    }

    static Vec3 Axis(int i) => i == 0 ? Vec3.UnitX : (i == 1 ? Vec3.UnitY : Vec3.UnitZ);

    /// <summary>Rows of d1 - s d2.</summary>
    static void DirectionRows(int row, double s, Vec3[] gD1, Vec3[] gD2)
    {
      for (int i = 0; i < 3; i++)
      {
        gD1[row + i] = Axis(i);
        gD2[row + i] = Axis(i) * -s;
      }
    }

    /// <summary>The row d1 . (o2 - o1), scaled.</summary>
    static void AlongFirst(int row, Vec3 o1, Vec3 d1, Vec3 o2, double inverse, Vec3[] gO1, Vec3[] gD1, Vec3[] gO2)
    {
      gO1[row] = d1 * -inverse;
      gO2[row] = d1 * inverse;
      gD1[row] = (o2 - o1) * inverse;
    }

    /// <summary>
    /// Three rows of perp(w, u) = w - (w . u) u, scaled, where w = head - tail.
    /// <paramref name="gHead"/> and <paramref name="gTail"/> take the slopes for the
    /// two ends of w, and <paramref name="gU"/> those for u.
    /// </summary>
    static void PerpRows(int row, Vec3 w, Vec3 u, double inverse, Vec3[] gHead, Vec3[] gTail, Vec3[] gU)
    {
      double along = Vec3.Dot(w, u);
      for (int i = 0; i < 3; i++)
      {
        Vec3 forW = (Axis(i) - u * u[i]) * inverse;
        gHead[row + i] = forW;
        gTail[row + i] = -forW;
        gU[row + i] = (w * u[i] + Axis(i) * along) * -inverse;
      }
    }

    /// <summary>The row length(perp(w, u)), scaled, where w = head - tail.</summary>
    static void PerpLengthRow(int row, Vec3 w, Vec3 u, double inverse, Vec3[] gHead, Vec3[] gTail, Vec3[] gU)
    {
      double along = Vec3.Dot(w, u);
      Vec3 perp = w - u * along;
      Vec3 unit = perp / perp.GuardedLength;
      double unitAlong = Vec3.Dot(unit, u);
      Vec3 forW = (unit - u * unitAlong) * inverse;
      gHead[row] = forW;
      gTail[row] = -forW;
      gU[row] = (w * unitAlong + unit * along) * -inverse;
    }

    /// <summary>The residuals of a constraint as a new array.</summary>
    public static double[] Evaluate(Constraint constraint, Pose first, Pose second, double length)
    {
      var result = new double[Count(constraint.Form)];
      Evaluate(constraint, first, second, length, result, 0);
      return result;
    }

    static void Put(double[] into, int offset, Vec3 value)
    {
      into[offset] = value.X;
      into[offset + 1] = value.Y;
      into[offset + 2] = value.Z;
    }
  }
}
