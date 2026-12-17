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
