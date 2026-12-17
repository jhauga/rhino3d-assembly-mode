namespace AssemblyMode.Core.Model
{
  /// <summary>What a geometry reference points at inside a component, or in the world.</summary>
  public enum RefKind
  {
    /// <summary>A face of a solid or surface, by index.</summary>
    Face,

    /// <summary>An edge of a solid or surface by index, or a curve object.</summary>
    Edge,

    /// <summary>A vertex by index, or a point object.</summary>
    Vertex,

    /// <summary>The origin of the component's base frame, or of the world.</summary>
    Origin,

    /// <summary>The frame's XY plane, its normal along Z.</summary>
    PlaneXY,

    /// <summary>The frame's YZ plane, its normal along X.</summary>
    PlaneYZ,

    /// <summary>The frame's ZX plane, its normal along Y.</summary>
    PlaneZX,

    /// <summary>The frame's X axis.</summary>
    AxisX,

    /// <summary>The frame's Y axis.</summary>
    AxisY,

    /// <summary>The frame's Z axis.</summary>
    AxisZ,

    /// <summary>
    /// The component as a whole, as a Lock mate takes it. Its entity is a frame fixed
    /// in the component, kept in the reference's signature.
    /// </summary>
    Body,
  }

  public static class RefKindExtensions
  {
    /// <summary>True for the origin, the three planes and the three axes of a frame.</summary>
    public static bool IsFrame(this RefKind kind) => kind >= RefKind.Origin && kind <= RefKind.AxisZ;

    /// <summary>True for a face, an edge or a vertex: kinds that name an object inside the component.</summary>
    public static bool NeedsObject(this RefKind kind)
      => kind == RefKind.Face || kind == RefKind.Edge || kind == RefKind.Vertex;
  }
}
