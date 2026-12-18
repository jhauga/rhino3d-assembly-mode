using System;
using System.Collections.Generic;
using AssemblyMode.Core.Math;

namespace AssemblyMode.Core.Tools
{
  /// <summary>One component as the explode planner sees it: its bounding box in the world.</summary>
  public sealed class ExplodeBox
  {
    public ExplodeBox(Guid id, Vec3 min, Vec3 max, bool isFixed)
    {
      Id = id;
      Min = min;
      Max = max;
      Fixed = isFixed;
    }

    public Guid Id { get; }

    public Vec3 Min { get; }

    public Vec3 Max { get; }

    /// <summary>True for a component that stays where it is: a grounded one.</summary>
    public bool Fixed { get; }

    public Vec3 Center => (Min + Max) * 0.5;
  }

  /// <summary>
  /// Plans an exploded view. Each free component moves straight away from the
  /// assembly's center: by <c>(center - assemblyCenter) * (factor - 1)</c>, so a
  /// factor of 2 doubles every component's distance from the center. The assembly's
  /// center is the center of the box round the grounded components, since those are
  /// what the rest is built on, or of the box round all of them when none is grounded.
  /// </summary>
  public static class ExplodePlanner
  {
    public const double DefaultFactor = 2.0;

    /// <summary>The center the components move away from. False when there is no component.</summary>
    public static bool TryAssemblyCenter(IReadOnlyList<ExplodeBox> boxes, out Vec3 center)
    {
      center = Vec3.Zero;
      if (boxes == null || boxes.Count == 0)
        return false;

      bool anyFixed = false;
      foreach (ExplodeBox box in boxes)
      {
        if (box.Fixed)
          anyFixed = true;
      }

      bool first = true;
      double minX = 0, minY = 0, minZ = 0, maxX = 0, maxY = 0, maxZ = 0;
      foreach (ExplodeBox box in boxes)
      {
        if (anyFixed && !box.Fixed)
          continue;
        if (first)
        {
          minX = box.Min.X; minY = box.Min.Y; minZ = box.Min.Z;
          maxX = box.Max.X; maxY = box.Max.Y; maxZ = box.Max.Z;
          first = false;
          continue;
        }
        minX = System.Math.Min(minX, box.Min.X);
        minY = System.Math.Min(minY, box.Min.Y);
        minZ = System.Math.Min(minZ, box.Min.Z);
        maxX = System.Math.Max(maxX, box.Max.X);
        maxY = System.Math.Max(maxY, box.Max.Y);
        maxZ = System.Math.Max(maxZ, box.Max.Z);
      }

      center = new Vec3((minX + maxX) * 0.5, (minY + maxY) * 0.5, (minZ + maxZ) * 0.5);
      return true;
    }

    /// <summary>How far each free component moves, by its id. A fixed component is not in the plan.</summary>
    public static Dictionary<Guid, Vec3> Plan(IReadOnlyList<ExplodeBox> boxes, double factor)
    {
      var offsets = new Dictionary<Guid, Vec3>();
      Vec3 center;
      if (!TryAssemblyCenter(boxes, out center))
        return offsets;

      foreach (ExplodeBox box in boxes)
      {
        if (!box.Fixed)
          offsets[box.Id] = (box.Center - center) * (factor - 1.0);
      }
      return offsets;
    }
  }
}
