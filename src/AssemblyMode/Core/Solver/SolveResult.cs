using System;
using System.Collections.Generic;
using System.Linq;
using AssemblyMode.Core.Math;

namespace AssemblyMode.Core.Solver
{
  /// <summary>How a solve, or one group of it, ended.</summary>
  public enum SolveStatus
  {
    /// <summary>Every constraint holds.</summary>
    Solved,

    /// <summary>The solver came to rest with some constraints not holding: they cannot all hold together.</summary>
    Conflict,

    /// <summary>The solver ran out of steps before it came to rest.</summary>
    NotConverged,
  }

  /// <summary>What a solve says about one body.</summary>
  public sealed class BodyResult
  {
    internal BodyResult(Guid id, Pose pose, bool isFixed)
    {
      Id = id;
      Pose = pose;
      Fixed = isFixed;
      Group = -1;
    }

    public Guid Id { get; }

    /// <summary>
    /// Where the body stands after the solve. For a body of a group that did not
    /// solve, and for a body with no constraints, this is the placement it came in
    /// with, bit for bit.
    /// </summary>
    public Pose Pose { get; internal set; }

    public bool Fixed { get; }

    /// <summary>True when the solve moved the body.</summary>
    public bool Moved { get; internal set; }

    /// <summary>
    /// How many independent movements the body has left: 0 when it is fixed or held
    /// by its mates, 6 when nothing holds it. Null when it was not counted.
    /// </summary>
    public int? Freedom { get; internal set; }

    /// <summary>The index of the body's group in <see cref="SolveResult.Groups"/>, or -1 when it is in none.</summary>
    public int Group { get; internal set; }
  }

  /// <summary>What a solve says about one constraint.</summary>
  public sealed class ConstraintResult
  {
    internal ConstraintResult(string name)
    {
      Name = name;
      Satisfied = true;
      Group = -1;
    }

    public string Name { get; }

    /// <summary>True when the length error and the direction error are both within tolerance.</summary>
    public bool Satisfied { get; internal set; }

    /// <summary>The largest error of the constraint's length equations, in model units.</summary>
    public double LengthError { get; internal set; }

    /// <summary>The largest error of the constraint's direction equations.</summary>
    public double DirectionError { get; internal set; }

    /// <summary>The largest residual of the constraint as the solver scales it.</summary>
    public double Residual { get; internal set; }

    /// <summary>The index of the constraint's group in <see cref="SolveResult.Groups"/>.</summary>
    public int Group { get; internal set; }
  }

  /// <summary>What a solve says about one group of bodies that are tied together by constraints.</summary>
  public sealed class GroupResult
  {
    internal GroupResult()
    {
      Bodies = new List<Guid>();
      Constraints = new List<int>();
    }

    public SolveStatus Status { get; internal set; }

    /// <summary>The free bodies of the group.</summary>
    public List<Guid> Bodies { get; }

    /// <summary>The group's constraints, as indices into the list the solve was given.</summary>
    public List<int> Constraints { get; }

    public int Iterations { get; internal set; }

    /// <summary>How many times the group was nudged off a flat point.</summary>
    public int Kicks { get; internal set; }

    /// <summary>The group's characteristic length.</summary>
    public double Length { get; internal set; }

    /// <summary>The largest residual of the group's constraints, as the solver scales it.</summary>
    public double MaxResidual { get; internal set; }

    /// <summary>Six times the free bodies less the rank of the constraints. Null when it was not counted.</summary>
    public int? Freedom { get; internal set; }
  }

  /// <summary>The outcome of a solve: a placement per body, a verdict per constraint, and the totals.</summary>
  public sealed class SolveResult
  {
    readonly Dictionary<Guid, BodyResult> _byId;

    internal SolveResult(List<BodyResult> bodies, List<ConstraintResult> constraints, List<GroupResult> groups)
    {
      Bodies = bodies;
      Constraints = constraints;
      Groups = groups;
      _byId = bodies.ToDictionary(b => b.Id);
    }

    /// <summary>Solved when every group solved; otherwise the worst of the groups.</summary>
    public SolveStatus Status { get; internal set; }

    /// <summary>One entry per body, in the order the bodies were given.</summary>
    public IReadOnlyList<BodyResult> Bodies { get; }

    /// <summary>One entry per constraint, in the order the constraints were given.</summary>
    public IReadOnlyList<ConstraintResult> Constraints { get; }

    public IReadOnlyList<GroupResult> Groups { get; }

    /// <summary>The steps taken, over all groups.</summary>
    public int Iterations { get; internal set; }

    /// <summary>The largest residual over all constraints, as the solver scales it.</summary>
    public double MaxResidual { get; internal set; }

    public double Milliseconds { get; internal set; }

    /// <summary>The movements left in the whole assembly. Null when some group was not counted.</summary>
    public int? Freedom { get; internal set; }

    /// <summary>The result of one body, or null when the solve was not given that id.</summary>
    public BodyResult Body(Guid id)
    {
      BodyResult body;
      return _byId.TryGetValue(id, out body) ? body : null;
    }

    /// <summary>Where a body stands after the solve. The world stands at the identity.</summary>
    public Pose PoseOf(Guid id)
    {
      if (id == Solver.Body.WorldId)
        return Pose.Identity;
      BodyResult body = Body(id);
      if (body == null)
        throw new ArgumentException("The solve was not given a body with this id.", nameof(id));
      return body.Pose;
    }

    /// <summary>The names of the constraints that do not hold.</summary>
    public List<string> Unsatisfied => Constraints.Where(c => !c.Satisfied).Select(c => c.Name).ToList();

    /// <summary>The bodies the solve moved.</summary>
    public List<Guid> Moved => Bodies.Where(b => b.Moved).Select(b => b.Id).ToList();
  }
}
