using System;
using System.Collections.Generic;
using System.Globalization;
using AssemblyMode.Core.Model;
using Rhino;
using Rhino.Geometry;

namespace AssemblyMode.Core.Runtime
{
  /// <summary>Which kinds of entity a pick may land on.</summary>
  internal enum PickKind
  {
    /// <summary>Whatever is nearest; a vertex beats an edge and an edge beats a face.</summary>
    Auto,
    Face,
    Edge,
    Vertex,
  }

  /// <summary>
  /// Finds the geometry a reference stands for. A stored reference is looked up by
  /// its index and checked against its signature; when the geometry has changed, the
  /// entity is searched for again by that signature. A new reference is made from a
  /// short text (face:3, origin, point:20,25,5) or from a point in the world.
  /// </summary>
  internal static class ReferenceResolver
  {
    /// <summary>A typed point finds entities within this many absolute tolerances.</summary>
    public const double PointReach = 10.0;

    /// <summary>
    /// The entity of a stored reference, in its component's coordinates.
    /// <paramref name="component"/> is null for the world. When the reference had to be
    /// found again, <paramref name="rebound"/> is the reference to store in its place.
    /// Returns false when the reference no longer stands for anything.
    /// </summary>
    public static bool TryResolve(RhinoDoc doc, AssemblyDoc state, ComponentInfo component, GeomRef reference,
                                  out Entity entity, out GeomRef rebound)
    {
      entity = null;
      rebound = reference;
      if (reference == null)
        return false;

      if (reference.Kind == RefKind.Body)
      {
        entity = reference.Signature != null && reference.Signature.Type == EntityType.Frame
          ? reference.Signature
          : Entity.Frame(Math.Pose.Identity);
        return true;
      }
      if (reference.Kind.IsFrame())
      {
        entity = Entity.FromFrameKind(reference.Kind);
        return true;
      }
      if (component == null)
        return false;

      double tolerance = doc.ModelAbsoluteTolerance;
      List<FlatObject> objects = state.Cache.Flatten(component.Definition);

      // First the object and the index the reference names.
      FlatObject named = null;
      foreach (FlatObject flat in objects)
      {
        if (flat.ObjectId == reference.Object && flat.SamePath(reference.Path))
        {
          named = flat;
          break;
        }
      }

      if (named != null)
      {
        Entity candidate = EntityExtractor.Extract(named, reference.Kind, reference.Index, tolerance);
        if (candidate != null && (reference.Signature == null || candidate.Matches(reference.Signature, tolerance)))
        {
          entity = candidate;
          return true;
        }
      }

      // The geometry changed. Without a signature there is nothing to look for.
      if (reference.Signature == null)
        return false;

      // The same object first, then every other object of the component.
      var order = new List<FlatObject>();
      if (named != null)
        order.Add(named);
      foreach (FlatObject flat in objects)
      {
        if (!ReferenceEquals(flat, named))
          order.Add(flat);
      }

      foreach (FlatObject flat in order)
      {
        int count = EntityExtractor.Count(flat, reference.Kind);
        for (int index = 0; index < count; index++)
        {
          Entity candidate = EntityExtractor.Extract(flat, reference.Kind, index, tolerance);
          if (candidate == null || !candidate.Matches(reference.Signature, tolerance))
            continue;
          entity = candidate;
          rebound = new GeomRef(reference.Component, flat.Path, flat.ObjectId, reference.Kind, index, candidate);
          return true;
        }
      }
      return false;
    }

    /// <summary>
    /// Makes a reference from text. Accepted: face:N, edge:N, vertex:N for the entity
    /// with that index on the component's first object that has such entities;
    /// origin, xy, yz, zx, x, y, z for the parts of the frame; body for the component
    /// as a whole; point:X,Y,Z for the nearest entity to a point of the world, and
    /// face:X,Y,Z, edge:X,Y,Z, vertex:X,Y,Z for the nearest of that kind.
    /// <paramref name="component"/> is null for the world, which has only the frame parts.
    /// </summary>
    public static bool TryParse(RhinoDoc doc, AssemblyDoc state, ComponentInfo component, string text,
                                out GeomRef reference, out string reason)
    {
      reference = null;
      reason = null;
      string spec = (text ?? string.Empty).Trim().ToLowerInvariant();
      Guid id = component == null ? Guid.Empty : component.Id;

      RefKind frameKind;
      if (TryFrameKind(spec, out frameKind))
      {
        reference = component == null ? GeomRef.World(frameKind) : GeomRef.Frame(id, frameKind);
        return true;
      }
      if (spec == "body" || spec.Length == 0)
      {
        reference = component == null ? GeomRef.World(RefKind.Body) : GeomRef.Body(id);
        return true;
      }

      int colon = spec.IndexOf(':');
      if (colon <= 0)
      {
        reason = "The reference \"" + text + "\" is not one of face:N, edge:N, vertex:N, point:X,Y,Z, origin, xy, yz, zx, x, y, z.";
        return false;
      }
      if (component == null)
      {
        reason = "The world has no faces, edges or vertices; use origin, xy, yz, zx, x, y or z.";
        return false;
      }

      string head = spec.Substring(0, colon);
      string tail = spec.Substring(colon + 1);
      PickKind pick;
      switch (head)
      {
        case "point": pick = PickKind.Auto; break;
        case "face": pick = PickKind.Face; break;
        case "edge": pick = PickKind.Edge; break;
        case "vertex": pick = PickKind.Vertex; break;
        default:
          reason = "The reference \"" + text + "\" does not start with face, edge, vertex or point.";
          return false;
      }

      string[] parts = tail.Split(',');
      if (parts.Length == 3)
      {
        double x, y, z;
        if (!TryNumber(parts[0], out x) || !TryNumber(parts[1], out y) || !TryNumber(parts[2], out z))
        {
          reason = "The point in \"" + text + "\" is not three numbers.";
          return false;
        }
        return FromPoint(doc, state, component, new Point3d(x, y, z), pick, out reference, out reason);
      }

      int index;
      if (pick == PickKind.Auto || parts.Length != 1
          || !int.TryParse(parts[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out index))
      {
        reason = "The reference \"" + text + "\" needs an index (face:3) or a point (face:20,25,5).";
        return false;
      }

      RefKind kind = pick == PickKind.Face ? RefKind.Face : (pick == PickKind.Edge ? RefKind.Edge : RefKind.Vertex);
      double tolerance = doc.ModelAbsoluteTolerance;
      foreach (FlatObject flat in state.Cache.Flatten(component.Definition))
      {
        if (EntityExtractor.Count(flat, kind) == 0)
          continue;
        Entity entity = EntityExtractor.Extract(flat, kind, index, tolerance);
        if (entity == null)
        {
          reason = index < EntityExtractor.Count(flat, kind)
            ? "That " + head + " of " + component.Name + " is freeform and cannot be mated; pick a flat or round one."
            : component.Name + " has no " + head + " " + index.ToString(CultureInfo.InvariantCulture) + ".";
          return false;
        }
        reference = GeomRef.Sub(id, flat.Path, flat.ObjectId, kind, index, entity);
        return true;
      }
      reason = component.Name + " has no " + head + " to mate.";
      return false;
    }

    /// <summary>
    /// The nearest entity of a component to a point of the world that a mate can use,
    /// within ten absolute tolerances. With <see cref="PickKind.Auto"/> a vertex in reach
    /// beats an edge, and an edge beats a face.
    /// </summary>
    public static bool FromPoint(RhinoDoc doc, AssemblyDoc state, ComponentInfo component, Point3d worldPoint, PickKind pick,
                                 out GeomRef reference, out string reason)
    {
      reference = null;
      reason = null;
      if (component == null)
      {
        reason = "A point needs a component to look on.";
        return false;
      }

      double tolerance = doc.ModelAbsoluteTolerance;
      double reach = PointReach * tolerance;
      Transform toLocal;
      if (!component.Xform.TryGetInverse(out toLocal))
      {
        reason = component.Name + " has a transform that cannot be undone.";
        return false;
      }
      Point3d local = worldPoint;
      local.Transform(toLocal);

      // The best hit per kind: a vertex, then an edge, then a face.
      var kinds = new[] { RefKind.Vertex, RefKind.Edge, RefKind.Face };
      foreach (RefKind kind in kinds)
      {
        if (pick == PickKind.Face && kind != RefKind.Face) continue;
        if (pick == PickKind.Edge && kind != RefKind.Edge) continue;
        if (pick == PickKind.Vertex && kind != RefKind.Vertex) continue;

        double best = reach;
        bool sawFreeform = false;
        GeomRef found = null;

        foreach (FlatObject flat in state.Cache.Flatten(component.Definition))
        {
          Transform toOwn;
          if (!flat.ToComponent.TryGetInverse(out toOwn))
            continue;
          Point3d own = local;
          own.Transform(toOwn);

          int count = EntityExtractor.Count(flat, kind);
          for (int index = 0; index < count; index++)
          {
            double distance = double.MaxValue;
            Point3d nearest;
            if (Nearest(flat, kind, index, own, out nearest))
            {
              nearest.Transform(flat.ToComponent);
              distance = nearest.DistanceTo(local);
            }

            Entity entity = null;
            if (distance > best)
            {
              // A hole is known by its center line as often as by its wall, and a rim
              // by its center: a point there stands for the round thing around it.
              if (!NearMiddle(flat, kind, index, own, reach))
                continue;
              entity = EntityExtractor.Extract(flat, kind, index, tolerance);
              distance = MiddleDistance(entity, local);
              if (distance > best)
                continue;
            }

            if (entity == null)
              entity = EntityExtractor.Extract(flat, kind, index, tolerance);
            if (entity == null)
            {
              sawFreeform = true;
              continue;
            }
            best = distance;
            found = GeomRef.Sub(component.Id, flat.Path, flat.ObjectId, kind, index, entity);
          }
        }

        if (found != null)
        {
          reference = found;
          return true;
        }
        if (sawFreeform && pick != PickKind.Auto)
        {
          reason = "The geometry of " + component.Name + " at that point is freeform and cannot be mated; pick a flat or round face, a straight or round edge, or a vertex.";
          return false;
        }
      }

      reason = "Nothing of " + component.Name + " that can be mated lies at "
             + worldPoint.X.ToString("R", CultureInfo.InvariantCulture) + ","
             + worldPoint.Y.ToString("R", CultureInfo.InvariantCulture) + ","
             + worldPoint.Z.ToString("R", CultureInfo.InvariantCulture) + ".";
      return false;
    }

    /// <summary>
    /// The nearest entity to a point of the world among every component but one, as a
    /// typed point in a macro picks it. A vertex in reach beats an edge and an edge a
    /// face, whichever components they are on; of two components with the same kind
    /// of entity there, the one first by name is taken, so a point on two faces that
    /// touch picks one of them first and, with that component skipped, the other next.
    /// </summary>
    public static bool FromPointAny(RhinoDoc doc, AssemblyDoc state, Point3d worldPoint, PickKind pick, Guid skipComponent,
                                    out GeomRef reference, out ComponentInfo owner, out string reason)
    {
      reference = null;
      owner = null;
      reason = null;
      List<ComponentInfo> components = ComponentTable.List(doc);
      var passes = pick == PickKind.Auto
        ? new[] { PickKind.Vertex, PickKind.Edge, PickKind.Face }
        : new[] { pick };

      string firstReason = null;
      foreach (PickKind pass in passes)
      {
        foreach (ComponentInfo component in components)
        {
          if (component.Id == skipComponent)
            continue;
          string why;
          if (FromPoint(doc, state, component, worldPoint, pass, out reference, out why))
          {
            owner = component;
            return true;
          }
          if (firstReason == null && why != null && why.Contains("freeform"))
            firstReason = why;
        }
      }

      reason = firstReason ?? "No component has geometry that can be mated at "
             + worldPoint.X.ToString("R", CultureInfo.InvariantCulture) + ","
             + worldPoint.Y.ToString("R", CultureInfo.InvariantCulture) + ","
             + worldPoint.Z.ToString("R", CultureInfo.InvariantCulture) + ".";
      return false;
    }

    /// <summary>
    /// True when a point lies inside the box around a round face or a round edge,
    /// which is where its axis or its center is.
    /// </summary>
    static bool NearMiddle(FlatObject flat, RefKind kind, int index, Point3d own, double reach)
    {
      if (flat.Brep == null || kind == RefKind.Vertex)
        return false;
      BoundingBox box = kind == RefKind.Face
        ? flat.Brep.Faces[index].GetBoundingBox(true)
        : flat.Brep.Edges[index].GetBoundingBox(true);
      if (!box.IsValid)
        return false;
      box.Inflate(reach);
      return box.Contains(own);
    }

    /// <summary>
    /// How far a point is from the middle of a round entity: the axis of a cylinder,
    /// the center of a sphere or of a circle. Out of reach for anything else.
    /// </summary>
    static double MiddleDistance(Entity entity, Point3d local)
    {
      if (entity == null)
        return double.MaxValue;
      Math.Vec3 point = PoseBridge.ToVec(local);
      switch (entity.Type)
      {
        case EntityType.Cylinder:
          return Math.Vec3.Perp(point - entity.Origin, entity.Direction).Length;
        case EntityType.Sphere:
        case EntityType.Circle:
          return Math.Vec3.Distance(point, entity.Origin);
        default:
          return double.MaxValue;
      }
    }

    /// <summary>The point of one face, edge or vertex nearest to a point, both in the object's own coordinates.</summary>
    static bool Nearest(FlatObject flat, RefKind kind, int index, Point3d point, out Point3d nearest)
    {
      nearest = Point3d.Unset;

      if (flat.Brep != null)
      {
        if (kind == RefKind.Vertex)
        {
          nearest = flat.Brep.Vertices[index].Location;
          return true;
        }
        if (kind == RefKind.Edge)
        {
          double t;
          BrepEdge edge = flat.Brep.Edges[index];
          if (!edge.ClosestPoint(point, out t))
            return false;
          nearest = edge.PointAt(t);
          return true;
        }

        double u, v;
        BrepFace face = flat.Brep.Faces[index];
        if (!face.ClosestPoint(point, out u, out v))
          return false;
        // The surface runs on past the face's trims; a point outside them is not on the face.
        if (face.IsPointOnFace(u, v) == PointFaceRelation.Exterior)
          return false;
        nearest = face.PointAt(u, v);
        return true;
      }

      var curve = flat.Geometry as Curve;
      if (curve != null && kind == RefKind.Edge)
      {
        double t;
        if (!curve.ClosestPoint(point, out t))
          return false;
        nearest = curve.PointAt(t);
        return true;
      }

      var pointObject = flat.Geometry as Point;
      if (pointObject != null && kind == RefKind.Vertex)
      {
        nearest = pointObject.Location;
        return true;
      }

      var mesh = flat.Geometry as Mesh;
      if (mesh != null && kind == RefKind.Vertex)
      {
        nearest = mesh.Vertices.Point3dAt(index);
        return true;
      }
      return false;
    }

    static bool TryFrameKind(string spec, out RefKind kind)
    {
      switch (spec)
      {
        case "origin": kind = RefKind.Origin; return true;
        case "xy": kind = RefKind.PlaneXY; return true;
        case "yz": kind = RefKind.PlaneYZ; return true;
        case "zx": kind = RefKind.PlaneZX; return true;
        case "x": kind = RefKind.AxisX; return true;
        case "y": kind = RefKind.AxisY; return true;
        case "z": kind = RefKind.AxisZ; return true;
        default: kind = RefKind.Origin; return false;
      }
    }

    static bool TryNumber(string text, out double value)
      => double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
  }
}
