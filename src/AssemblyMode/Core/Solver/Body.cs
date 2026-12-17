using System;
using AssemblyMode.Core.Math;

namespace AssemblyMode.Core.Solver
{
  /// <summary>
  /// A rigid body the solver places: its id, where it stands, and whether it may be
  /// moved. The world is a body too, fixed at the identity, with the empty id; it is
  /// never listed.
  /// </summary>
  public sealed class Body
  {
    /// <summary>The id that stands for the world in a constraint.</summary>
    public static readonly Guid WorldId = Guid.Empty;

    public Body(Guid id, Pose pose, bool isFixed)
    {
      if (id == WorldId)
        throw new ArgumentException("The empty id stands for the world and cannot name a body.", nameof(id));
      Id = id;
      Pose = pose;
      Fixed = isFixed;
    }

    public Guid Id { get; }

    public Pose Pose { get; }

    /// <summary>A fixed body is never moved by the solver.</summary>
    public bool Fixed { get; }
  }
}
