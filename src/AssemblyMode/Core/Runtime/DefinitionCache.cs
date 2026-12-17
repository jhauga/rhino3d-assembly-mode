using System;
using System.Collections.Generic;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace AssemblyMode.Core.Runtime
{
  /// <summary>
  /// One geometry object of a component: an object of the component's block, or of a
  /// block nested in it, with the way from its own coordinates into the component's.
  /// </summary>
  internal sealed class FlatObject
  {
    /// <summary>The ids of the nested instances from the component's definition down. Empty for an object directly in it.</summary>
    public Guid[] Path;

    /// <summary>The id of the object inside its definition.</summary>
    public Guid ObjectId;

    public string Name;

    /// <summary>The geometry in its own coordinates.</summary>
    public GeometryBase Geometry;

    /// <summary>The geometry as a Brep when it is a Brep, an extrusion or a surface. Null otherwise.</summary>
    public Brep Brep;

    /// <summary>From the object's own coordinates into the component's frame.</summary>
    public Transform ToComponent;

    Mesh[] _faceMeshes;
    Point3d[][] _edgePoints;

    /// <summary>
    /// One mesh per face of the Brep, in face order, for hit testing and for drawing
    /// a face. Made on first use and kept. Empty when the object has no faces.
    /// </summary>
    public Mesh[] FaceMeshes()
    {
      if (_faceMeshes == null)
      {
        Mesh[] made = Brep == null ? null : Mesh.CreateFromBrep(Brep, MeshingParameters.FastRenderMesh);
        // One mesh per face is what makes an index a face index; anything else is unusable.
        _faceMeshes = made != null && made.Length == Brep.Faces.Count ? made : new Mesh[0];
      }
      return _faceMeshes;
    }

    /// <summary>
    /// Points along one edge of the Brep, or along the curve when the object is a
    /// curve, close enough together to stand for it on screen.
    /// </summary>
    public Point3d[] EdgePoints(int index)
    {
      int count = Brep != null ? Brep.Edges.Count : (Geometry is Curve ? 1 : 0);
      if (index < 0 || index >= count)
        return new Point3d[0];
      if (_edgePoints == null)
        _edgePoints = new Point3d[count][];
      if (_edgePoints[index] == null)
      {
        Curve curve = Brep != null ? (Curve)Brep.Edges[index] : (Curve)Geometry;
        if (curve.IsLinear())
        {
          _edgePoints[index] = new[] { curve.PointAtStart, curve.PointAtEnd };
        }
        else
        {
          double[] parameters = curve.DivideByCount(32, true);
          var points = new List<Point3d>();
          if (parameters != null)
          {
            foreach (double t in parameters)
              points.Add(curve.PointAt(t));
            if (curve.IsClosed && points.Count > 0)
              points.Add(points[0]);
          }
          _edgePoints[index] = points.ToArray();
        }
      }
      return _edgePoints[index];
    }

    public bool SamePath(IReadOnlyList<Guid> other)
    {
      if (other == null || other.Count != Path.Length)
        return false;
      for (int i = 0; i < Path.Length; i++)
      {
        if (Path[i] != other[i])
          return false;
      }
      return true;
    }
  }

  /// <summary>
  /// The flattened geometry of block definitions, kept per definition until the
  /// definition changes. The picker, the entity extractor and the tools all read this
  /// one list, so they agree on which object is which.
  /// </summary>
  internal sealed class DefinitionCache
  {
    const int MaxDepth = 32;

    readonly Dictionary<Guid, List<FlatObject>> _flat = new Dictionary<Guid, List<FlatObject>>();

    /// <summary>
    /// Every geometry object in a definition and in the blocks nested in it, depth
    /// first, each with its path of nested instance ids and its transform into the
    /// definition's frame.
    /// </summary>
    public List<FlatObject> Flatten(InstanceDefinition definition)
    {
      if (definition == null)
        return new List<FlatObject>();

      List<FlatObject> list;
      if (_flat.TryGetValue(definition.Id, out list))
        return list;

      list = new List<FlatObject>();
      Walk(definition, Transform.Identity, new List<Guid>(), list, 0);
      _flat[definition.Id] = list;
      return list;
    }

    /// <summary>Forgets one definition. A definition that nests it is forgotten too, since its list holds the same objects.</summary>
    public void Drop(Guid definitionId)
    {
      // Which definitions nest which is not tracked; block edits are rare, so
      // everything goes and is rebuilt on the next read.
      _flat.Clear();
    }

    public void Clear() => _flat.Clear();

    static void Walk(InstanceDefinition definition, Transform toComponent, List<Guid> path, List<FlatObject> into, int depth)
    {
      if (definition == null || depth > MaxDepth)
        return;

      RhinoObject[] objects = definition.GetObjects();
      if (objects == null)
        return;

      foreach (RhinoObject obj in objects)
      {
        if (obj == null)
          continue;

        var nested = obj as InstanceObject;
        if (nested != null)
        {
          path.Add(nested.Id);
          Walk(nested.InstanceDefinition, toComponent * nested.InstanceXform, path, into, depth + 1);
          path.RemoveAt(path.Count - 1);
          continue;
        }

        GeometryBase geometry = obj.Geometry;
        if (geometry == null)
          continue;

        into.Add(new FlatObject
        {
          Path = path.ToArray(),
          ObjectId = obj.Id,
          Name = obj.Attributes.Name ?? string.Empty,
          Geometry = geometry,
          Brep = AsBrep(geometry),
          ToComponent = toComponent,
        });
      }
    }

    static Brep AsBrep(GeometryBase geometry)
    {
      var brep = geometry as Brep;
      if (brep != null)
        return brep;
      var extrusion = geometry as Extrusion;
      if (extrusion != null)
        return extrusion.ToBrep();
      var surface = geometry as Surface;
      if (surface != null)
        return surface.ToBrep();
      return null;
    }
  }
}
