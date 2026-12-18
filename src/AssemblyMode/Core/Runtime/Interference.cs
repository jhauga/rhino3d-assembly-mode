using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;

namespace AssemblyMode.Core.Runtime
{
  /// <summary>Two components that share space, or that only meet.</summary>
  internal sealed class InterferencePair
  {
    public string A;
    public string B;
    public Guid IdA;
    public Guid IdB;

    /// <summary>The volume the two share, in the model's units cubed. Zero for a pair that only meets.</summary>
    public double Volume;

    /// <summary>The shared space as solids, in the world.</summary>
    public readonly List<Brep> Solids = new List<Brep>();
  }

  /// <summary>What an interference check found.</summary>
  internal sealed class InterferenceReport
  {
    /// <summary>How many components were looked at.</summary>
    public int Components;

    /// <summary>How many pairs had bounding boxes that overlap and were examined.</summary>
    public int Checked;

    /// <summary>How many objects were left out because they are not closed solids.</summary>
    public int Skipped;

    /// <summary>The pairs that share more volume than faces that only touch could.</summary>
    public readonly List<InterferencePair> Pairs = new List<InterferencePair>();

    /// <summary>The pairs whose surfaces meet but for which no shared volume was measured.</summary>
    public readonly List<InterferencePair> Touching = new List<InterferencePair>();

    public string ToJson()
    {
      using (var stream = new MemoryStream())
      {
        using (var writer = new Utf8JsonWriter(stream))
        {
          writer.WriteStartObject();
          writer.WriteNumber("components", Components);
          writer.WriteNumber("checked", Checked);
          writer.WriteNumber("skipped", Skipped);
          writer.WriteStartArray("pairs");
          foreach (InterferencePair pair in Pairs)
            WritePair(writer, pair, true);
          writer.WriteEndArray();
          writer.WriteStartArray("touching");
          foreach (InterferencePair pair in Touching)
            WritePair(writer, pair, false);
          writer.WriteEndArray();
          writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
      }
    }

    static void WritePair(Utf8JsonWriter writer, InterferencePair pair, bool measured)
    {
      writer.WriteStartObject();
      writer.WriteString("a", pair.A);
      writer.WriteString("b", pair.B);
      writer.WriteString("idA", pair.IdA.ToString("D"));
      writer.WriteString("idB", pair.IdB.ToString("D"));
      if (measured)
        writer.WriteNumber("volume", double.IsNaN(pair.Volume) || double.IsInfinity(pair.Volume) ? 0.0 : pair.Volume);
      writer.WriteEndObject();
    }
  }

  /// <summary>
  /// Finds the components that share space. Two components whose bounding boxes
  /// overlap are compared solid by solid: the closed solids of each, taken from its
  /// block and the blocks nested in it and set in the world, go through a boolean
  /// intersection, and the pair interferes when the volume of what comes out is more
  /// than faces that only touch could give. A pair whose surfaces meet but for which
  /// no volume came out is reported as touching, not passed over. Geometry that is
  /// not a closed solid cannot be measured and is counted as left out.
  /// </summary>
  internal static class Interference
  {
    public const string ParentLayer = "Assembly Mode";
    public const string LayerName = "Interference";
    public const string LayerPath = ParentLayer + "::" + LayerName;

    /// <summary>One component with its solids in the world, made when a pair first needs them.</summary>
    sealed class Part
    {
      public ComponentInfo Component;
      public BoundingBox Box;
      public List<Brep> Solids;
      public List<BoundingBox> Boxes;
      public double Volume;
    }

    /// <summary>
    /// Checks the components with these ids against each other, or every component
    /// when <paramref name="only"/> is null or names fewer than two.
    /// </summary>
    public static InterferenceReport Check(RhinoDoc doc, AssemblyDoc state, ICollection<Guid> only)
    {
      var report = new InterferenceReport();
      double tolerance = doc.ModelAbsoluteTolerance;
      bool chosen = only != null && only.Count >= 2;

      var parts = new List<Part>();
      foreach (ComponentInfo component in ComponentTable.List(doc))
      {
        if (chosen && !only.Contains(component.Id))
          continue;
        BoundingBox box = component.Object.Geometry.GetBoundingBox(true);
        if (box.IsValid)
          parts.Add(new Part { Component = component, Box = box });
      }
      report.Components = parts.Count;

      for (int i = 0; i < parts.Count; i++)
      {
        for (int j = i + 1; j < parts.Count; j++)
        {
          if (!Overlap(parts[i].Box, parts[j].Box, tolerance))
            continue;
          report.Checked++;
          Load(state, parts[i], report);
          Load(state, parts[j], report);
          Examine(parts[i], parts[j], tolerance, report);
        }
      }
      return report;
    }

    /// <summary>True when two boxes share space or come within the tolerance of it.</summary>
    static bool Overlap(BoundingBox a, BoundingBox b, double tolerance)
    {
      return a.Min.X <= b.Max.X + tolerance && b.Min.X <= a.Max.X + tolerance
          && a.Min.Y <= b.Max.Y + tolerance && b.Min.Y <= a.Max.Y + tolerance
          && a.Min.Z <= b.Max.Z + tolerance && b.Min.Z <= a.Max.Z + tolerance;
    }

    /// <summary>Sets a component's closed solids in the world, once.</summary>
    static void Load(AssemblyDoc state, Part part, InterferenceReport report)
    {
      if (part.Solids != null)
        return;
      part.Solids = new List<Brep>();
      part.Boxes = new List<BoundingBox>();

      foreach (FlatObject flat in state.Cache.Flatten(part.Component.Definition))
      {
        if (flat.Brep == null)
        {
          // A mesh or a SubD takes up space too, but it cannot go through the boolean.
          if (flat.Geometry is Mesh || flat.Geometry is SubD)
            report.Skipped++;
          continue;
        }
        if (!flat.Brep.IsSolid)
        {
          report.Skipped++;
          continue;
        }

        Brep world = flat.Brep.DuplicateBrep();
        if (!world.Transform(part.Component.Xform * flat.ToComponent) || !world.IsValid)
        {
          report.Skipped++;
          continue;
        }
        part.Solids.Add(world);
        part.Boxes.Add(world.GetBoundingBox(true));
        part.Volume += VolumeOf(world);
      }
    }

    static double VolumeOf(Brep brep)
    {
      using (VolumeMassProperties properties = VolumeMassProperties.Compute(brep))
        return properties == null ? 0.0 : System.Math.Abs(properties.Volume);
    }

    static void Examine(Part a, Part b, double tolerance, InterferenceReport report)
    {
      var pair = new InterferencePair
      {
        A = a.Component.Name,
        B = b.Component.Name,
        IdA = a.Component.Id,
        IdB = b.Component.Id,
      };
      bool meet = false;

      for (int i = 0; i < a.Solids.Count; i++)
      {
        for (int j = 0; j < b.Solids.Count; j++)
        {
          if (!Overlap(a.Boxes[i], b.Boxes[j], tolerance))
            continue;
          Brep first = a.Solids[i];
          Brep second = b.Solids[j];

          Brep[] shared = null;
          try
          {
            shared = Brep.CreateBooleanIntersection(first, second, tolerance);
          }
          catch (Exception)
          {
            shared = null;
          }

          if (shared != null && shared.Length > 0)
          {
            foreach (Brep piece in shared)
            {
              if (piece == null)
                continue;
              pair.Volume += VolumeOf(piece);
              pair.Solids.Add(piece);
            }
            continue;
          }

          // Nothing came out. Either the surfaces cross and the boolean gave up, or
          // they only touch, or one solid lies wholly inside the other, or they are apart.
          Curve[] curves;
          Point3d[] points;
          bool crossing = Intersection.BrepBrep(first, second, tolerance, out curves, out points)
                       && curves != null && curves.Length > 0;
          if (crossing)
          {
            meet = true;
          }
          else if (Inside(second, first, tolerance))
          {
            pair.Volume += VolumeOf(first);
            pair.Solids.Add(first.DuplicateBrep());
          }
          else if (Inside(first, second, tolerance))
          {
            pair.Volume += VolumeOf(second);
            pair.Solids.Add(second.DuplicateBrep());
          }
        }
      }

      // Faces that only touch can leave a sliver; it takes more than that to interfere.
      double least = System.Math.Max(1000.0 * tolerance * tolerance * tolerance,
                                     1e-9 * System.Math.Min(a.Volume, b.Volume));
      if (pair.Volume > least)
      {
        report.Pairs.Add(pair);
      }
      else if (meet || pair.Volume > 0.0)
      {
        pair.Volume = 0.0;
        pair.Solids.Clear();
        report.Touching.Add(pair);
      }
    }

    /// <summary>
    /// True when a point of the inner solid's skin lies strictly inside the outer
    /// solid. Asked only of two solids whose surfaces do not cross, so one point
    /// speaks for the whole solid. The point is a corner or a point of an edge,
    /// because the middle of a face can fall in a hole cut out of it.
    /// </summary>
    static bool Inside(Brep outer, Brep inner, double tolerance)
    {
      Point3d point;
      if (inner.Vertices.Count > 0)
        point = inner.Vertices[0].Location;
      else if (inner.Edges.Count > 0)
        point = inner.Edges[0].PointAt(inner.Edges[0].Domain.Mid);
      else
        return false;
      return outer.IsPointInside(point, tolerance, true);
    }

    // ---- Marking ------------------------------------------------------------------

    /// <summary>
    /// Adds the shared solids of every interfering pair to the model, on the layer
    /// Assembly Mode::Interference, each named after its two components. Returns how
    /// many solids were added.
    /// </summary>
    public static int Mark(RhinoDoc doc, InterferenceReport report)
    {
      if (report == null || report.Pairs.Count == 0)
        return 0;
      int layer = EnsureLayer(doc);
      if (layer < 0)
        return 0;

      int added = 0;
      foreach (InterferencePair pair in report.Pairs)
      {
        foreach (Brep solid in pair.Solids)
        {
          var attributes = new ObjectAttributes { LayerIndex = layer, Name = pair.A + " and " + pair.B };
          if (doc.Objects.AddBrep(solid, attributes) != Guid.Empty)
            added++;
        }
      }
      if (added > 0)
        doc.Views.Redraw();
      return added;
    }

    /// <summary>Deletes everything on the layer the marks go on. Returns how many objects went.</summary>
    public static int Clear(RhinoDoc doc)
    {
      int index = doc.Layers.FindByFullPath(LayerPath, -1);
      if (index < 0)
        return 0;
      RhinoObject[] objects = doc.Objects.FindByLayer(doc.Layers[index]);
      int removed = 0;
      if (objects != null)
      {
        foreach (RhinoObject obj in objects)
        {
          if (doc.Objects.Delete(obj, true))
            removed++;
        }
      }
      if (removed > 0)
        doc.Views.Redraw();
      return removed;
    }

    static int EnsureLayer(RhinoDoc doc)
    {
      int index = doc.Layers.FindByFullPath(LayerPath, -1);
      if (index >= 0)
        return index;

      int parent = doc.Layers.FindByFullPath(ParentLayer, -1);
      if (parent < 0)
        parent = doc.Layers.Add(new Layer { Name = ParentLayer });
      if (parent < 0)
        return -1;

      var layer = new Layer
      {
        Name = LayerName,
        ParentLayerId = doc.Layers[parent].Id,
        Color = System.Drawing.Color.FromArgb(214, 40, 40),
      };
      return doc.Layers.Add(layer);
    }

    // ---- Words --------------------------------------------------------------------

    /// <summary>The report as lines for the command line.</summary>
    public static List<string> Lines(RhinoDoc doc, InterferenceReport report)
    {
      var lines = new List<string>();
      if (report.Components < 2)
      {
        lines.Add("Interference needs two components or more.");
        return lines;
      }

      string unit = doc.GetUnitSystemName(true, false, false, false);
      lines.Add("Interference: " + Number(report.Components) + " components, "
                + Number(report.Checked) + (report.Checked == 1 ? " pair" : " pairs") + " close enough to compare.");
      foreach (InterferencePair pair in report.Pairs)
        lines.Add("  " + pair.A + " and " + pair.B + " overlap by "
                  + pair.Volume.ToString("0.###", CultureInfo.InvariantCulture) + " cubic " + unit + ".");
      foreach (InterferencePair pair in report.Touching)
        lines.Add("  " + pair.A + " and " + pair.B + " touch; no overlap was measured.");

      lines.Add(report.Pairs.Count == 0
        ? "No components interfere."
        : Number(report.Pairs.Count) + (report.Pairs.Count == 1 ? " pair interferes." : " pairs interfere."));
      if (report.Skipped > 0)
        lines.Add(Number(report.Skipped) + (report.Skipped == 1 ? " object that is" : " objects that are")
                  + " not a closed solid could not be compared.");
      return lines;
    }

    static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
  }
}
