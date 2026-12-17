using System;
using System.Collections.Generic;
using AssemblyMode.Core.Math;

namespace AssemblyMode.Core.Solver
{
  /// <summary>The remaining freedom of an assembly: per body, per group and in total.</summary>
  public sealed class FreedomReport
  {
    internal FreedomReport(Dictionary<Guid, int?> bodies, int? total)
    {
      Bodies = bodies;
      Total = total;
    }

    /// <summary>
    /// The independent movements each body has left: 0 for a fixed body and for one
    /// held by its mates, 6 for one that nothing holds. Null when a body's group was
    /// too large to count.
    /// </summary>
    public IReadOnlyDictionary<Guid, int?> Bodies { get; }

    /// <summary>The movements left in the whole assembly. Null when some group was too large to count.</summary>
    public int? Total { get; }

    public int? Of(Guid body)
    {
      int? freedom;
      return Bodies.TryGetValue(body, out freedom) ? freedom : null;
    }
  }

  /// <summary>
  /// Counts degrees of freedom. At the placements the bodies stand in, the
  /// constraints of a group give a Jacobian J; the rank of J is the number of
  /// eigenvalues of J^T J above 1e-9 times the largest, and the group's freedom is
  /// six per free body less that rank. The eigenvectors of the remaining eigenvalues
  /// span the movements that are still possible, and a body's own freedom is the rank
  /// of its six rows of that basis.
  /// </summary>
  public static class DofAnalysis
  {
    /// <summary>An eigenvalue counts when it is above this times the largest.</summary>
    public const double RankThreshold = 1e-9;

    /// <summary>
    /// Counts the freedom the constraints leave at the placements the bodies are given
    /// in. The placements should satisfy the constraints; at placements that do not,
    /// the count describes the equations there and not the assembly.
    /// </summary>
    public static FreedomReport Analyze(IReadOnlyList<Body> bodies, IReadOnlyList<Constraint> constraints,
                                        SolveOptions options = null)
    {
      if (bodies == null) throw new ArgumentNullException(nameof(bodies));
      if (constraints == null) throw new ArgumentNullException(nameof(constraints));
      if (options == null) options = new SolveOptions();

      var index = new Dictionary<Guid, int>();
      var poses = new Pose[bodies.Count];
      var freedom = new Dictionary<Guid, int?>();
      for (int i = 0; i < bodies.Count; i++)
      {
        index[bodies[i].Id] = i;
        poses[i] = bodies[i].Pose;
        freedom[bodies[i].Id] = bodies[i].Fixed ? 0 : 6;
      }

      var active = new Constraint[constraints.Count];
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
      }

      List<int> fixedOnly;
      List<PartitionGroup> partition = Partition.Split(bodies, active, null, out fixedOnly);

      int? total = 0;
      var touched = new bool[bodies.Count];
      foreach (PartitionGroup part in partition)
      {
        var system = new GroupSystem(poses, part.Bodies, options);
        foreach (int c in part.Constraints)
          system.AddConstraint(active[c], c, IndexOf(active[c].First, index), IndexOf(active[c].Second, index));
        system.Measure();
        foreach (int b in part.Bodies)
          touched[b] = true;

        if (system.Unknowns > options.MaxFreedomUnknowns)
        {
          foreach (int b in part.Bodies)
            freedom[bodies[b].Id] = null;
          total = null;
          continue;
        }

        int[] perBody;
        int groupFreedom = Count(system, out perBody);
        for (int local = 0; local < perBody.Length; local++)
          freedom[bodies[system.BodyIndex(local)].Id] = perBody[local];
        if (total.HasValue)
          total += groupFreedom;
      }

      for (int i = 0; i < bodies.Count; i++)
      {
        if (!bodies[i].Fixed && !touched[i] && total.HasValue)
          total += 6;
      }

      return new FreedomReport(freedom, total);
    }

    /// <summary>
    /// The freedom of one group at its current placements, and of each of its free
    /// bodies in <paramref name="perBody"/>.
    /// </summary>
    internal static int Count(GroupSystem system, out int[] perBody)
    {
      int n = system.Unknowns;
      perBody = new int[system.FreeCount];
      if (n == 0)
        return 0;

      Matrix normal = system.ConstraintNormal();
      double[] values;
      Matrix vectors;
      Matrix.JacobiEigen(normal, out values, out vectors);

      double largest = values[0];
      int rank = 0;
      if (largest > 0.0)
      {
        double threshold = RankThreshold * largest;
        while (rank < n && values[rank] > threshold)
          rank++;
      }
      int freedom = n - rank;
      if (freedom == 0)
        return 0;

      // The columns from rank on span what can still move. A body's share of them
      // is a 6 by freedom block; its rank is the body's own freedom.
      for (int local = 0; local < perBody.Length; local++)
      {
        var gram = new Matrix(6, 6);
        for (int i = 0; i < 6; i++)
        {
          for (int j = i; j < 6; j++)
          {
            double sum = 0.0;
            for (int column = rank; column < n; column++)
              sum += vectors[6 * local + i, column] * vectors[6 * local + j, column];
            gram[i, j] = sum;
            gram[j, i] = sum;
          }
        }

        double[] bodyValues;
        Matrix unused;
        Matrix.JacobiEigen(gram, out bodyValues, out unused);
        int bodyRank = 0;
        // The basis is orthonormal, so these eigenvalues lie between 0 and 1.
        while (bodyRank < 6 && bodyValues[bodyRank] > RankThreshold)
          bodyRank++;
        perBody[local] = bodyRank;
      }

      return freedom;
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
  }
}
