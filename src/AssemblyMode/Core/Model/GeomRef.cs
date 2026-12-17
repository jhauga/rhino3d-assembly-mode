using System;
using System.Collections.Generic;
using System.Linq;
using AssemblyMode.Core.Math;

namespace AssemblyMode.Core.Model
{
  /// <summary>
  /// One of the two things a mate relates: a face, an edge or a vertex of an object
  /// inside a component, a part of the component's frame, the component as a whole,
  /// or the same of the world. Immutable.
  /// </summary>
  public sealed class GeomRef : IEquatable<GeomRef>
  {
    static readonly Guid[] NoPath = new Guid[0];

    readonly Guid[] _path;

    public GeomRef(Guid component, IEnumerable<Guid> path, Guid objectId, RefKind kind, int index, Entity signature)
    {
      Component = component;
      _path = path == null ? NoPath : path.ToArray();
      Object = objectId;
      Kind = kind;
      Index = index;
      Signature = signature;
    }

    /// <summary>The id of the component's instance object. The empty id means the world.</summary>
    public Guid Component { get; }

    /// <summary>The ids of nested instances from the component's definition down. Empty for geometry directly in it.</summary>
    public IReadOnlyList<Guid> Path => _path;

    /// <summary>The id of the object inside the definition. The empty id for a frame kind and for the whole component.</summary>
    public Guid Object { get; }

    public RefKind Kind { get; }

    /// <summary>The face, edge or vertex index. Zero when the kind needs none.</summary>
    public int Index { get; }

    /// <summary>
    /// The entity as it was when the mate was made, in the component's coordinates.
    /// Used to find the entity again after the geometry changes. May be null for a
    /// frame kind, whose entity never changes.
    /// </summary>
    public Entity Signature { get; }

    /// <summary>True when the reference is to the world and not to a component.</summary>
    public bool IsWorld => Component == Guid.Empty;

    /// <summary>A part of the world frame.</summary>
    public static GeomRef World(RefKind kind)
    {
      if (!kind.IsFrame() && kind != RefKind.Body)
        throw new ArgumentException("The world has only frame kinds.", nameof(kind));
      return new GeomRef(Guid.Empty, null, Guid.Empty, kind, 0, FrameSignature(kind));
    }

    /// <summary>A part of a component's base frame.</summary>
    public static GeomRef Frame(Guid component, RefKind kind)
    {
      if (!kind.IsFrame())
        throw new ArgumentException("Not a frame kind.", nameof(kind));
      return new GeomRef(component, null, Guid.Empty, kind, 0, FrameSignature(kind));
    }

    /// <summary>
    /// A component as a whole, with a frame fixed in it. A null frame means the
    /// component's own base frame.
    /// </summary>
    public static GeomRef Body(Guid component, Entity frame = null)
    {
      if (frame != null && frame.Type != EntityType.Frame)
        throw new ArgumentException("The whole of a component is given by a frame.", nameof(frame));
      return new GeomRef(component, null, Guid.Empty, RefKind.Body, 0,
                         frame ?? Entity.Frame(Pose.Identity));
    }

    /// <summary>A face, an edge or a vertex of an object inside a component.</summary>
    public static GeomRef Sub(Guid component, IEnumerable<Guid> path, Guid objectId, RefKind kind, int index, Entity signature)
    {
      if (!kind.NeedsObject())
        throw new ArgumentException("Only a face, an edge or a vertex names an object.", nameof(kind));
      return new GeomRef(component, path, objectId, kind, index, signature);
    }

    static Entity FrameSignature(RefKind kind)
      => kind == RefKind.Body ? Entity.Frame(Pose.Identity) : Entity.FromFrameKind(kind);

    /// <summary>The same reference bound to another index and signature, as after a rebind.</summary>
    public GeomRef Rebound(int index, Entity signature)
      => new GeomRef(Component, _path, Object, Kind, index, signature);

    /// <summary>The same reference with another signature.</summary>
    public GeomRef WithSignature(Entity signature)
      => new GeomRef(Component, _path, Object, Kind, Index, signature);

    public bool Equals(GeomRef other)
    {
      if (other == null)
        return false;
      if (Component != other.Component || Object != other.Object || Kind != other.Kind || Index != other.Index)
        return false;
      if (!_path.SequenceEqual(other._path))
        return false;
      return Signature == null ? other.Signature == null : Signature.Equals(other.Signature);
    }

    public override bool Equals(object obj) => Equals(obj as GeomRef);

    public override int GetHashCode()
    {
      var hash = new HashCode();
      hash.Add(Component);
      hash.Add(Object);
      hash.Add(Kind);
      hash.Add(Index);
      foreach (Guid id in _path)
        hash.Add(id);
      return hash.ToHashCode();
    }

    public override string ToString()
      => (IsWorld ? "world" : Component.ToString("D")) + " " + Kind
       + (Kind.NeedsObject() ? " " + Index.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty);
  }
}
