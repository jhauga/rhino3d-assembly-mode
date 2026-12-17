using System;
using AssemblyMode.Core.Math;

namespace AssemblyMode.Core.Solver
{
  /// <summary>
  /// A soft wish for where a body should end up. The solver follows a goal as nearly
  /// as the constraints allow and never at their cost.
  /// </summary>
  public abstract class Goal
  {
    protected Goal(Guid body)
    {
      Body = body;
    }

    public Guid Body { get; }
  }

  /// <summary>A point of a body, given in the body's coordinates, should reach a point of the world.</summary>
  public sealed class PointGoal : Goal
  {
    public PointGoal(Guid body, Vec3 localPoint, Vec3 target) : base(body)
    {
      LocalPoint = localPoint;
      Target = target;
    }

    public Vec3 LocalPoint { get; }

    public Vec3 Target { get; }
  }

  /// <summary>A body should take a whole placement.</summary>
  public sealed class PoseGoal : Goal
  {
    public PoseGoal(Guid body, Pose target) : base(body)
    {
      Target = target;
    }

    public Pose Target { get; }
  }
}
