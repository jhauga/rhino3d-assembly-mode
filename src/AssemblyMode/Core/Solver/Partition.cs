using System;
using System.Collections.Generic;

namespace AssemblyMode.Core.Solver
{
  /// <summary>One connected group: free bodies tied together by constraints, with the goals on them.</summary>
  public sealed class PartitionGroup
  {
    /// <summary>Indices of the group's free bodies in the body list, in ascending order.</summary>
    public List<int> Bodies { get; } = new List<int>();

    /// <summary>Indices of the group's constraints in the constraint list, in ascending order.</summary>
    public List<int> Constraints { get; } = new List<int>();

    /// <summary>Indices of the group's goals in the goal list, in ascending order.</summary>
    public List<int> Goals { get; } = new List<int>();
  }

  /// <summary>
  /// Splits an assembly into groups that can be solved on their own. Free bodies are
  /// the nodes and constraints between two free bodies are the edges. A fixed body
  /// and the world tie nothing together: two free bodies that are each mated only to
  /// the ground are two groups, so a conflict in one never disturbs the other. A free
  /// body with no constraint and no goal is in no group at all.
  /// </summary>
  public static class Partition
  {
    /// <summary>
    /// The groups, ordered by their lowest body index. Constraints that touch no free
    /// body come back in <paramref name="fixedOnly"/>: they have nothing to solve, only
    /// to check.
    /// </summary>
    public static List<PartitionGroup> Split(IReadOnlyList<Body> bodies, IReadOnlyList<Constraint> constraints,
                                             IReadOnlyList<Goal> goals, out List<int> fixedOnly)
    {
      if (bodies == null) throw new ArgumentNullException(nameof(bodies));
      if (constraints == null) throw new ArgumentNullException(nameof(constraints));

      var index = new Dictionary<Guid, int>();
      for (int i = 0; i < bodies.Count; i++)
      {
        if (index.ContainsKey(bodies[i].Id))
          throw new ArgumentException("Two bodies share the id " + bodies[i].Id.ToString("D") + ".", nameof(bodies));
        index[bodies[i].Id] = i;
      }

      // Union-find over the bodies; only free bodies are ever joined.
      var parent = new int[bodies.Count];
      for (int i = 0; i < parent.Length; i++)
        parent[i] = i;

      var touched = new bool[bodies.Count];
      var firstFree = new int[constraints.Count];
      fixedOnly = new List<int>();

      for (int c = 0; c < constraints.Count; c++)
      {
        int a = FreeIndex(constraints[c].First, bodies, index);
        int b = FreeIndex(constraints[c].Second, bodies, index);
        firstFree[c] = a >= 0 ? a : b;
        if (a >= 0) touched[a] = true;
        if (b >= 0) touched[b] = true;
        if (a >= 0 && b >= 0)
          Union(parent, a, b);
        if (a < 0 && b < 0)
          fixedOnly.Add(c);
      }

      int goalCount = goals == null ? 0 : goals.Count;
      var goalBody = new int[goalCount];
      for (int g = 0; g < goalCount; g++)
      {
        goalBody[g] = FreeIndex(goals[g].Body, bodies, index);
        if (goalBody[g] >= 0)
          touched[goalBody[g]] = true;
      }

      var byRoot = new Dictionary<int, PartitionGroup>();
      var groups = new List<PartitionGroup>();
      for (int i = 0; i < bodies.Count; i++)
      {
        if (!touched[i])
          continue;
        int root = Find(parent, i);
        PartitionGroup group;
        if (!byRoot.TryGetValue(root, out group))
        {
          group = new PartitionGroup();
          byRoot[root] = group;
          groups.Add(group);
        }
        group.Bodies.Add(i);
      }

      for (int c = 0; c < constraints.Count; c++)
      {
        if (firstFree[c] >= 0)
          byRoot[Find(parent, firstFree[c])].Constraints.Add(c);
      }
      for (int g = 0; g < goalCount; g++)
      {
        if (goalBody[g] >= 0)
          byRoot[Find(parent, goalBody[g])].Goals.Add(g);
      }

      return groups;
    }

    /// <summary>The index of a free body, or -1 for the world and for a fixed body.</summary>
    static int FreeIndex(Guid id, IReadOnlyList<Body> bodies, Dictionary<Guid, int> index)
    {
      if (id == Body.WorldId)
        return -1;
      int i;
      if (!index.TryGetValue(id, out i))
        throw new ArgumentException("A constraint or a goal names a body that was not given: " + id.ToString("D") + ".");
      return bodies[i].Fixed ? -1 : i;
    }

    static int Find(int[] parent, int i)
    {
      while (parent[i] != i)
      {
        parent[i] = parent[parent[i]];
        i = parent[i];
      }
      return i;
    }

    static void Union(int[] parent, int a, int b)
    {
      int rootA = Find(parent, a);
      int rootB = Find(parent, b);
      if (rootA == rootB)
        return;
      // The lower index becomes the root, so the result never depends on the order of the constraints.
      if (rootA < rootB)
        parent[rootB] = rootA;
      else
        parent[rootA] = rootB;
    }
  }
}
