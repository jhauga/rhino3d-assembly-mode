using System;
using System.Collections.Generic;
using System.Drawing;
using AssemblyMode.Core.Model;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;
using Rhino.Input.Custom;

namespace AssemblyMode.Core.Runtime
{
  /// <summary>What lies under the cursor: a face, an edge or a vertex of a component.</summary>
  internal sealed class PickHit
  {
    public ComponentInfo Component;
    public FlatObject Flat;
    public RefKind Kind;
    public int Index;

    /// <summary>The entity in the component's coordinates, or null when the geometry cannot be mated.</summary>
    public Entity Entity;

    /// <summary>How far the hit is from the eye, along the way the camera looks.</summary>
    public double Depth;

    /// <summary>How far from the cursor, in pixels. Zero for a face.</summary>
    public double Pixels;

    public Point3d WorldPoint;

    public GeomRef ToReference() => GeomRef.Sub(Component.Id, Flat.Path, Flat.ObjectId, Kind, Index, Entity);

    /// <summary>The words shown beside the cursor: the component and what the entity is.</summary>
    public string Label => Component.Name + " " + (Entity == null ? "freeform" : Entity.Word);
  }

  /// <summary>
  /// Picks a face, an edge or a vertex of a component with the mouse, or from a typed
  /// point. It does its own hit test and does not use Rhino's sub-object selection,
  /// so it behaves the same for geometry in nested blocks.
  ///
  /// A face is found by shooting the pick line at one mesh per face; the nearest hit
  /// along the line wins. An edge or a vertex is found on screen, within six pixels
  /// of the cursor, unless a nearer face hides it. With Kind = Auto a vertex beats an
  /// edge and an edge beats a face. What is under the cursor is drawn in the
  /// highlight colour with a short label; geometry that cannot be mated draws nothing
  /// and the prompt says why.
  /// </summary>
  internal sealed class ReferencePicker : GetPoint
  {
    /// <summary>How near the cursor an edge or a vertex must be, in pixels.</summary>
    public const double PixelReach = 6.0;

    readonly RhinoDoc _doc;
    readonly AssemblyDoc _state;
    readonly Guid _skip;
    readonly List<ComponentInfo> _components;
    readonly Color _colour;
    PickHit _hover;

    public ReferencePicker(RhinoDoc doc, AssemblyDoc state, Guid skipComponent)
    {
      _doc = doc;
      _state = state;
      _skip = skipComponent;
      _components = ComponentTable.List(doc);
      _colour = HighlightColour(state);
    }

    /// <summary>Which kinds of entity may be picked.</summary>
    public PickKind Kind { get; set; }

    /// <summary>True once a mouse button went down: the point came from the mouse and not from the keyboard.</summary>
    public bool Clicked { get; private set; }

    /// <summary>What was under the cursor when the mouse button went down, or null.</summary>
    public PickHit ClickHit { get; private set; }

    public static Color HighlightColour(AssemblyDoc state)
    {
      int r, g, b;
      return ModelSettings.TryParseColor(state.Model.Settings.Highlight, out r, out g, out b)
        ? System.Drawing.Color.FromArgb(r, g, b)
        : System.Drawing.Color.FromArgb(232, 89, 12);
    }

    protected override void OnMouseMove(GetPointMouseEventArgs e)
    {
      PickHit hit = HitTest(_doc, _state, _components, e.Viewport, e.WindowPoint, Kind, _skip);
      if (!Same(hit, _hover))
      {
        _hover = hit;
        if (hit != null && hit.Entity == null)
          RhinoApp.SetCommandPromptMessage("That geometry is freeform and cannot be mated; pick a flat or round face, a straight or round edge, or a vertex");
      }
      base.OnMouseMove(e);
    }

    protected override void OnMouseDown(GetPointMouseEventArgs e)
    {
      Clicked = true;
      ClickHit = HitTest(_doc, _state, _components, e.Viewport, e.WindowPoint, Kind, _skip);
      base.OnMouseDown(e);
    }

    protected override void OnDynamicDraw(GetPointDrawEventArgs e)
    {
      Draw(e.Display, _hover, _colour, true);
      base.OnDynamicDraw(e);
    }

    static bool Same(PickHit a, PickHit b)
    {
      if (a == null || b == null)
        return a == null && b == null;
      return a.Component.Id == b.Component.Id && ReferenceEquals(a.Flat, b.Flat) && a.Kind == b.Kind && a.Index == b.Index;
    }

    // ---- Hit test ---------------------------------------------------------------

    /// <summary>
    /// What a cursor position in a viewport points at. <paramref name="cursor"/> is in
    /// the viewport's client pixels. Components other than <paramref name="skip"/> are
    /// tried; null when nothing is hit.
    /// </summary>
    public static PickHit HitTest(RhinoDoc doc, AssemblyDoc state, IEnumerable<ComponentInfo> components,
                                  RhinoViewport viewport, System.Drawing.Point cursor, PickKind kind, Guid skip)
    {
      if (viewport == null)
        return null;
      Line pick = viewport.ClientToWorld(cursor);
      if (!pick.IsValid || pick.Length <= 0.0)
        return null;

      double tolerance = doc.ModelAbsoluteTolerance;
      var at = new Point2d(cursor.X, cursor.Y);

      // How far a point is from the eye, along the way the camera looks. The pick
      // line itself is no measure of that: Rhino hands it over running from the far
      // end to the near one.
      Point3d eye = viewport.CameraLocation;
      Vector3d look = viewport.CameraDirection;
      look.Unitize();
      PickHit face = null;
      PickHit edge = null;
      PickHit vertex = null;

      foreach (ComponentInfo component in components)
      {
        if (component.Id == skip)
          continue;

        // A component the pick line passes well clear of cannot be hit.
        BoundingBox box = component.Object.Geometry.GetBoundingBox(true);
        if (box.IsValid)
        {
          box.Inflate(0.05 * box.Diagonal.Length + 10.0 * tolerance);
          Interval range;
          if (!Intersection.LineBox(pick, box, tolerance, out range))
            continue;
        }

        foreach (FlatObject flat in state.Cache.Flatten(component.Definition))
        {
          Transform toWorld = component.Xform * flat.ToComponent;
          Transform toOwn;
          if (!toWorld.TryGetInverse(out toOwn))
            continue;

          // The line goes to the geometry, not the geometry to the line.
          Line own = pick;
          own.Transform(toOwn);

          Mesh[] meshes = flat.FaceMeshes();
          for (int i = 0; i < meshes.Length; i++)
          {
            Point3d[] hits = Intersection.MeshLine(meshes[i], own);
            if (hits == null)
              continue;
            foreach (Point3d hit in hits)
            {
              Point3d world = hit;
              world.Transform(toWorld);
              double depth = (world - eye) * look;
              if (face == null || depth < face.Depth)
                face = new PickHit { Component = component, Flat = flat, Kind = RefKind.Face, Index = i, Depth = depth, WorldPoint = world };
            }
          }

          int vertices = EntityExtractor.Count(flat, RefKind.Vertex);
          for (int i = 0; i < vertices; i++)
          {
            Point3d world = VertexLocation(flat, i);
            world.Transform(toWorld);
            double pixels = viewport.WorldToClient(world).DistanceTo(at);
            if (pixels > PixelReach || (vertex != null && pixels >= vertex.Pixels))
              continue;
            vertex = new PickHit { Component = component, Flat = flat, Kind = RefKind.Vertex, Index = i, Pixels = pixels,
                                   Depth = (world - eye) * look, WorldPoint = world };
          }

          int edges = EntityExtractor.Count(flat, RefKind.Edge);
          for (int i = 0; i < edges; i++)
          {
            Point3d[] points = flat.EdgePoints(i);
            double best = double.MaxValue;
            Point3d nearest = Point3d.Unset;
            Point2d previous = Rhino.Geometry.Point2d.Unset;
            Point3d previousWorld = Point3d.Unset;
            for (int k = 0; k < points.Length; k++)
            {
              Point3d world = points[k];
              world.Transform(toWorld);
              Point2d screen = viewport.WorldToClient(world);
              if (k > 0)
              {
                double t;
                double pixels = SegmentDistance(at, previous, screen, out t);
                if (pixels < best)
                {
                  best = pixels;
                  nearest = previousWorld + (world - previousWorld) * t;
                }
              }
              previous = screen;
              previousWorld = world;
            }
            if (best > PixelReach || (edge != null && best >= edge.Pixels))
              continue;
            edge = new PickHit { Component = component, Flat = flat, Kind = RefKind.Edge, Index = i, Pixels = best,
                                 Depth = (nearest - eye) * look, WorldPoint = nearest };
          }
        }
      }

      // An edge or a vertex behind the nearest face is hidden by it.
      double slack = 10.0 * tolerance;
      if (face != null)
      {
        if (vertex != null && vertex.Depth > face.Depth + slack) vertex = null;
        if (edge != null && edge.Depth > face.Depth + slack) edge = null;
      }

      PickHit chosen;
      switch (kind)
      {
        case PickKind.Face: chosen = face; break;
        case PickKind.Edge: chosen = edge; break;
        case PickKind.Vertex: chosen = vertex; break;
        default: chosen = vertex ?? edge ?? face; break;
      }
      if (chosen != null)
        chosen.Entity = EntityExtractor.Extract(chosen.Flat, chosen.Kind, chosen.Index, tolerance);
      return chosen;
    }

    static Point3d VertexLocation(FlatObject flat, int index)
    {
      if (flat.Brep != null)
        return flat.Brep.Vertices[index].Location;
      var point = flat.Geometry as Rhino.Geometry.Point;
      if (point != null)
        return point.Location;
      var mesh = flat.Geometry as Mesh;
      return mesh != null ? mesh.Vertices.Point3dAt(index) : Point3d.Unset;
    }

    /// <summary>The distance from a point to a segment on screen, and where along the segment the nearest point is.</summary>
    static double SegmentDistance(Point2d point, Point2d a, Point2d b, out double t)
    {
      double dx = b.X - a.X;
      double dy = b.Y - a.Y;
      double length = dx * dx + dy * dy;
      t = length <= 1e-12 ? 0.0 : ((point.X - a.X) * dx + (point.Y - a.Y) * dy) / length;
      t = System.Math.Max(0.0, System.Math.Min(1.0, t));
      double x = a.X + t * dx - point.X;
      double y = a.Y + t * dy - point.Y;
      return System.Math.Sqrt(x * x + y * y);
    }

    // ---- Drawing ----------------------------------------------------------------

    /// <summary>
    /// Draws a hit in a colour: a face shaded, an edge thick, a vertex as a dot, with
    /// its label when asked. A hit that cannot be mated draws nothing.
    /// </summary>
    public static void Draw(DisplayPipeline display, PickHit hit, Color colour, bool label)
    {
      if (display == null || hit == null || hit.Entity == null)
        return;

      Transform toWorld = hit.Component.Xform * hit.Flat.ToComponent;
      display.PushModelTransform(toWorld);
      try
      {
        if (hit.Kind == RefKind.Face)
        {
          Mesh[] meshes = hit.Flat.FaceMeshes();
          if (hit.Index < meshes.Length)
            display.DrawMeshShaded(meshes[hit.Index], new DisplayMaterial(colour, 0.35));
        }
        else if (hit.Kind == RefKind.Edge)
        {
          Curve curve = hit.Flat.Brep != null ? hit.Flat.Brep.Edges[hit.Index] : hit.Flat.Geometry as Curve;
          if (curve != null)
            display.DrawCurve(curve, colour, 5);
        }
      }
      finally
      {
        display.PopModelTransform();
      }

      if (hit.Kind == RefKind.Vertex)
        display.DrawPoint(hit.WorldPoint, PointStyle.RoundSimple, 7, colour);

      if (label && hit.WorldPoint.IsValid)
      {
        Point2d screen = display.Viewport.WorldToClient(hit.WorldPoint);
        display.Draw2dText(hit.Label, colour, new Point2d(screen.X + 14.0, screen.Y - 14.0), false, 14);
      }
    }

    /// <summary>
    /// For tests: what a cursor position points at, as text: the component's name,
    /// the kind, the index, the entity's word, how deep the object is nested, and the
    /// point that was hit, separated by bars. Empty when nothing is hit.
    /// </summary>
    public static string Describe(RhinoDoc doc, RhinoViewport viewport, int x, int y, string kind)
    {
      PickKind pick;
      if (!Enum.TryParse(kind, true, out pick))
        pick = PickKind.Auto;
      AssemblyDoc state = AssemblyDoc.For(doc);
      PickHit hit = HitTest(doc, state, ComponentTable.List(doc), viewport, new System.Drawing.Point(x, y), pick, Guid.Empty);
      if (hit == null)
        return string.Empty;
      return hit.Component.Name + "|" + hit.Kind + "|" + hit.Index.ToString(System.Globalization.CultureInfo.InvariantCulture)
           + "|" + (hit.Entity == null ? "freeform" : hit.Entity.Word) + "|" + hit.Flat.Path.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)
           + "|" + hit.WorldPoint.X.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)
           + "," + hit.WorldPoint.Y.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)
           + "," + hit.WorldPoint.Z.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
    }
  }
}
