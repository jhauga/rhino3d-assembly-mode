using System;
using System.Collections.Generic;
using System.Diagnostics;
using AssemblyMode.Core.Math;

namespace AssemblyMode.Core.Solver
{
  /// <summary>
  /// The constraint solver. It moves the free bodies so that every constraint holds,
  /// one connected group at a time, by Levenberg-Marquardt: damped least squares over
  /// six unknowns per body. The damping keeps a body that is free to slide or spin
  /// close to where it was, and lets mates that repeat each other through.
  ///
  /// The class is named MateSolver because a type named Solver would hide behind the
  /// namespace of the same name.
  /// </summary>
  public static class MateSolver
  {
    /// <summary>The fixed axes a group is nudged about, one per nudge. Never random, so a solve repeats.</summary>
    static Vec3 KickAxis(int kick)
    {
      switch (kick % 3)
      {
        case 0: return new Vec3(0.36, 0.48, 0.80);
        case 1: return new Vec3(0.80, 0.36, 0.48);
        default: return new Vec3(0.48, 0.80, 0.36);
      }
    }

    enum Exit { Converged, Stalled, IterationCap }

    /// <summary>
    /// Solves the constraints. Bodies of a group that solves come back at their new
    /// placements; bodies of a group that does not solve, and bodies with no
    /// constraint and no goal, come back exactly as they were given.
    /// </summary>
    public static SolveResult Solve(IReadOnlyList<Body> bodies, IReadOnlyList<Constraint> constraints,
                                    IReadOnlyList<Goal> goals = null, SolveOptions options = null)
    {
      if (bodies == null) throw new ArgumentNullException(nameof(bodies));
      if (constraints == null) throw new ArgumentNullException(nameof(constraints));
      if (options == null) options = new SolveOptions();
      if (goals == null) goals = new Goal[0];

      Stopwatch watch = Stopwatch.StartNew();

      var index = new Dictionary<Guid, int>();
      var poses = new Pose[bodies.Count];
      var bodyResults = new List<BodyResult>(bodies.Count);
      for (int i = 0; i < bodies.Count; i++)
      {
        index[bodies[i].Id] = i;
        poses[i] = bodies[i].Pose;
        bodyResults.Add(new BodyResult(bodies[i].Id, bodies[i].Pose, bodies[i].Fixed));
      }

      // A direction sign of zero means "whichever is nearer now".
      var active = new Constraint[constraints.Count];
      var constraintResults = new List<ConstraintResult>(constraints.Count);
      for (int c = 0; c < constraints.Count; c++)
      {
        Constraint constraint = constraints[c];
        if (constraint.S == 0.0)
        {
          Vec3 d1 = PoseOf(constraint.First, poses, index).Rotate(constraint.FirstEntity.Direction);
          Vec3 d2 = PoseOf(constraint.Second, poses, index).Rotate(constraint.SecondEntity.Direction);
          constraint = constraint.WithS(Vec3.Dot(d1, d2) >= 0.0 ? 1.0 : -1.0);
        }
        active[c] = constraint;
        constraintResults.Add(new ConstraintResult(constraint.Name));
      }

      List<int> fixedOnly;
      List<PartitionGroup> partition = Partition.Split(bodies, active, goals, out fixedOnly);
      var groupResults = new List<GroupResult>();

      foreach (PartitionGroup part in partition)
      {
        var system = new GroupSystem(poses, part.Bodies, options);
        foreach (int c in part.Constraints)
          system.AddConstraint(active[c], c, IndexOf(active[c].First, index), IndexOf(active[c].Second, index));
        foreach (int g in part.Goals)
          system.AddGoal(goals[g], index[goals[g].Body]);
        system.Measure();

        var group = new GroupResult { Length = system.Length };
        int groupIndex = groupResults.Count;
        foreach (int b in part.Bodies)
        {
          group.Bodies.Add(bodies[b].Id);
          bodyResults[b].Group = groupIndex;
        }
        foreach (int c in part.Constraints)
        {
          group.Constraints.Add(c);
          constraintResults[c].Group = groupIndex;
        }

        Pose[] start = system.Save();
        int iterations = 0;
        int kicks = 0;

        // With goals: first follow them as soft residuals, then drop them and solve
        // the constraints alone from there, so the constraints hold exactly and the
        // goals as nearly as the constraints allow.
        if (part.Goals.Count > 0)
          Run(system, true, options, ref iterations, ref kicks);
        Exit exit = Run(system, false, options, ref iterations, ref kicks);

        system.Judge(constraintResults, options);
        bool allHold = true;
        double worst = 0.0;
        foreach (int c in part.Constraints)
        {
          allHold &= constraintResults[c].Satisfied;
          worst = System.Math.Max(worst, constraintResults[c].Residual);
        }

        group.Iterations = iterations;
        group.Kicks = kicks;
        group.MaxResidual = worst;
        group.Status = allHold ? SolveStatus.Solved
                     : (exit == Exit.IterationCap ? SolveStatus.NotConverged : SolveStatus.Conflict);

        if (group.Status == SolveStatus.Solved)
        {
          foreach (int b in part.Bodies)
          {
            bodyResults[b].Moved = !poses[b].Equals(bodies[b].Pose);
            bodyResults[b].Pose = poses[b];
          }
          if (options.ComputeFreedom && system.Unknowns <= options.MaxFreedomUnknowns)
          {
            int[] perBody;
            group.Freedom = DofAnalysis.Count(system, out perBody);
            for (int local = 0; local < perBody.Length; local++)
              bodyResults[system.BodyIndex(local)].Freedom = perBody[local];
          }
        }
        else
        {
          // Nothing of a group that did not solve is kept.
          system.Restore(start);
        }

        groupResults.Add(group);
      }

      // Constraints between things that cannot move have nothing to solve: they hold or they do not.
      if (fixedOnly.Count > 0)
      {
        var system = new GroupSystem(poses, new int[0], options);
        foreach (int c in fixedOnly)
          system.AddConstraint(active[c], c, IndexOf(active[c].First, index), IndexOf(active[c].Second, index));
        system.Measure();
        system.Judge(constraintResults, options);

        var group = new GroupResult { Length = system.Length, Freedom = 0 };
        int groupIndex = groupResults.Count;
        bool allHold = true;
        foreach (int c in fixedOnly)
        {
          group.Constraints.Add(c);
          constraintResults[c].Group = groupIndex;
          allHold &= constraintResults[c].Satisfied;
          group.MaxResidual = System.Math.Max(group.MaxResidual, constraintResults[c].Residual);
        }
        group.Status = allHold ? SolveStatus.Solved : SolveStatus.Conflict;
        groupResults.Add(group);
      }

      var result = new SolveResult(bodyResults, constraintResults, groupResults);
      result.Status = SolveStatus.Solved;
      int? freedom = 0;
      foreach (GroupResult group in groupResults)
      {
        result.Iterations += group.Iterations;
        result.MaxResidual = System.Math.Max(result.MaxResidual, group.MaxResidual);
        if (group.Status == SolveStatus.NotConverged)
          result.Status = SolveStatus.NotConverged;
        else if (group.Status == SolveStatus.Conflict && result.Status == SolveStatus.Solved)
          result.Status = SolveStatus.Conflict;
        freedom = freedom.HasValue && group.Freedom.HasValue ? freedom + group.Freedom : null;
      }

      // A fixed body has no freedom, and a free body that nothing touches has all six.
      for (int i = 0; i < bodies.Count; i++)
      {
        if (bodies[i].Fixed)
        {
          bodyResults[i].Freedom = 0;
        }
        else if (bodyResults[i].Group < 0)
        {
          bodyResults[i].Freedom = 6;
          if (freedom.HasValue)
            freedom += 6;
        }
      }
      result.Freedom = options.ComputeFreedom ? freedom : null;

      watch.Stop();
      result.Milliseconds = watch.Elapsed.TotalMilliseconds;
      return result;
    }

    /// <summary>
    /// One Levenberg-Marquardt run over a group, with or without its goals. Solves
    /// (J^T J + lambda (diag(J^T J) + m I)) dx = -J^T r with Cholesky, m being the
    /// largest entry of that diagonal; a step that lowers the cost is taken and
    /// lambda divided by 3, otherwise lambda is multiplied by 4 and the step tried
    /// again.
    ///
    /// The m I term is what keeps a free part where it is. Damping each unknown only
    /// in proportion to its own column makes a direction that a mate barely feels
    /// cheap to move in: a face that is a thousandth of a radian off square would let
    /// the part slide a thousand times farther sideways than it has to move at all.
    /// With the largest column added to every unknown, all six movements of a body
    /// cost about the same, and the step taken is close to the smallest one that
    /// satisfies the mates.
    /// </summary>
    static Exit Run(GroupSystem system, bool withGoals, SolveOptions options, ref int iterations, ref int kicks)
    {
      int n = system.Unknowns;
      if (n == 0)
        return Exit.Converged;

      // With goals in, a run ends on a small step: the goals are only wishes, and
      // a wish that cannot be met leaves a residual that never falls to zero. The
      // run that follows makes the constraints exact, so this one need not be.
      double stepTolerance = withGoals ? System.Math.Max(options.StepTolerance, options.GoalStepTolerance) : options.StepTolerance;

      var r = new double[system.Rows];
      var trial = new double[system.Rows];
      var gradient = new double[n];
      var rhs = new double[n];

      system.Residual(r, withGoals);
      double cost = GroupSystem.SumOfSquares(r);
      // A goal's share of J^T J carries the square of its small weight. The damping
      // starts that much lower with goals in, or it would hold the goals back.
      double startDamping = withGoals
        ? System.Math.Max(options.InitialDamping * options.GoalWeight * options.GoalWeight, options.MinDamping)
        : options.InitialDamping;
      double lambda = startDamping;
      int steps = 0;

      while (true)
      {
        double worst = system.MaxConstraintResidual(r);
        if (withGoals)
          worst = System.Math.Max(worst, system.MaxGoalResidual(r));
        if (worst < options.ResidualTolerance)
          return Exit.Converged;
        if (steps >= (withGoals ? options.MaxGoalIterations : options.MaxIterations))
          return Exit.IterationCap;

        system.Differentiate(withGoals);
        var normal = new Matrix(n, n);
        system.Assemble(r, withGoals, gradient, normal);
        double gradientLength = System.Math.Sqrt(GroupSystem.SumOfSquares(gradient));
        for (int i = 0; i < n; i++)
          rhs[i] = -gradient[i];

        double largest = 0.0;
        for (int i = 0; i < n; i++)
          largest = System.Math.Max(largest, normal[i, i]);
        if (largest <= 0.0)
          largest = 1.0;

        // The step dies when it is too small to matter, or when no amount of
        // damping finds one that lowers the cost.
        bool died = true;
        for (int attempt = 0; attempt <= options.MaxRetries; attempt++)
        {
          Matrix damped = normal.Clone();
          for (int i = 0; i < n; i++)
            damped[i, i] += lambda * (normal[i, i] + largest);

          double[] dx;
          if (Matrix.TrySolveCholesky(damped, rhs, out dx) && IsFinite(dx))
          {
            // More damping only makes a step shorter, so a step this small is the end.
            if (MaxAbs(dx) < stepTolerance)
              break;

            Pose[] before = system.Save();
            system.Step(dx);
            system.Residual(trial, withGoals);
            double trialCost = GroupSystem.SumOfSquares(trial);

            if (trialCost < cost)
            {
              double gained = cost - trialCost;
              double[] swap = r;
              r = trial;
              trial = swap;
              cost = trialCost;
              lambda = System.Math.Max(lambda / 3.0, options.MinDamping);
              steps++;
              iterations++;
              // With goals in, a run that barely gains any more has found its balance.
              died = withGoals && gained <= options.GoalGainTolerance * cost;
              break;
            }
            system.Restore(before);
          }
          lambda *= 4.0;
        }

        if (died)
        {
          // A point where the gradient vanishes while a constraint does not hold is
          // a flat point, such as a part that must turn exactly half a turn. A small
          // fixed turn gets the solver off it. An assembly whose constraints all hold
          // is never turned: there the gradient is small only because the residuals are.
          bool flat = gradientLength < options.GradientTolerance;
          bool open = !system.Holds(r, options);
          if (!withGoals && flat && open && kicks < options.MaxKicks)
          {
            system.Turn(KickAxis(kicks) * options.KickAngle);
            kicks++;
            system.Residual(r, withGoals);
            cost = GroupSystem.SumOfSquares(r);
            lambda = startDamping;
            continue;
          }
          return Exit.Stalled;
        }
      }
    }

    static int IndexOf(Guid id, Dictionary<Guid, int> index)
    {
      if (id == Body.WorldId)
        return -1;
      int i;
      if (!index.TryGetValue(id, out i))
        throw new ArgumentException("A constraint names a body that was not given: " + id.ToString("D") + ".");
      return i;
    }

    static Pose PoseOf(Guid id, Pose[] poses, Dictionary<Guid, int> index)
    {
      int i = IndexOf(id, index);
      return i < 0 ? Pose.Identity : poses[i];
    }

    static double MaxAbs(double[] values)
    {
      double max = 0.0;
      for (int i = 0; i < values.Length; i++)
        max = System.Math.Max(max, System.Math.Abs(values[i]));
      return max;
    }

    static bool IsFinite(double[] values)
    {
      for (int i = 0; i < values.Length; i++)
      {
        if (double.IsNaN(values[i]) || double.IsInfinity(values[i]))
          return false;
      }
      return true;
    }
  }
}
