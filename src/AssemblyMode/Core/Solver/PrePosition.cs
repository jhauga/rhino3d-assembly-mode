using System;
using AssemblyMode.Core.Math;
using AssemblyMode.Core.Model;

namespace AssemblyMode.Core.Solver
{
  /// <summary>
  /// Turns a part the way a new mate wants it before the solver runs. A mate is often
  /// satisfied by more than one placement, and from a part's first position the
  /// solver would settle on the nearest of them in its own terms, which can be a
  /// distant one. Lining the part's direction up first, by the smallest rotation that
  /// does it, lands the part where the user expects.
  /// </summary>
  public static class PrePosition
  {
    /// <summary>
    /// The placement to give the moving body before solving a new constraint, or
    /// false when the constraint's form has no direction to line up.
    /// <paramref name="moveSecond"/> says which of the constraint's two bodies moves.
    /// The body turns about its own entity's anchor, so the picked geometry stays
    /// where it is.
    /// </summary>
    public static bool TryApply(Constraint constraint, Pose first, Pose second, bool moveSecond, out Pose moved)
    {
      if (constraint == null) throw new ArgumentNullException(nameof(constraint));
      moved = moveSecond ? second : first;

      if (constraint.Form == MateForm.Lock)
      {
        // The two frames coincide when the lock holds, so the placement is known outright.
        Pose frame1 = constraint.FirstEntity.AsPose();
        Pose frame2 = constraint.SecondEntity.AsPose();
        moved = moveSecond ? first * frame1 * frame2.Inverse() : second * frame2 * frame1.Inverse();
        return true;
      }

      if (!HasDirectionToLineUp(constraint.Form))
        return false;

      Vec3 d1 = first.Rotate(constraint.FirstEntity.Direction);
      Vec3 d2 = second.Rotate(constraint.SecondEntity.Direction);
      double s = constraint.S;
      if (s == 0.0)
        s = Vec3.Dot(d1, d2) >= 0.0 ? 1.0 : -1.0;

      // The residual is d1 - s d2, so the moving direction goes to s times the other.
      Quat turn = moveSecond ? Quat.FromTo(d2, d1 * s) : Quat.FromTo(d1, d2 * s);
      Pose pose = moveSecond ? second : first;
      Entity entity = moveSecond ? constraint.SecondEntity : constraint.FirstEntity;
      Vec3 anchor = pose.Apply(entity.Origin);

      moved = new Pose((turn * pose.Rotation).Normalized(), anchor + turn.Rotate(pose.Translation - anchor));
      return true;
    }

    /// <summary>True for the forms whose equations hold a term d1 - s d2.</summary>
    static bool HasDirectionToLineUp(MateForm form)
    {
      switch (form)
      {
        case MateForm.PlanePlane:
        case MateForm.LineLine:
        case MateForm.LineLineDistance:
        case MateForm.ParallelDirections:
        case MateForm.PerpendicularLinePlane:
        case MateForm.TangentCylinderCylinder:
        case MateForm.Insert:
          return true;
        default:
          return false;
      }
    }
  }
}
