using System;

namespace AssemblyMode.Core.Model
{
  /// <summary>
  /// A mate: a relation between two geometry references that the solver keeps true.
  /// </summary>
  public sealed class Mate
  {
    public Mate(Guid id, string name, MateType type, GeomRef a, GeomRef b)
    {
      if (string.IsNullOrWhiteSpace(name))
        throw new ArgumentException("A mate needs a name.", nameof(name));
      Id = id;
      Name = name;
      Type = type;
      A = a ?? throw new ArgumentNullException(nameof(a));
      B = b ?? throw new ArgumentNullException(nameof(b));
      Align = Align.Aligned;
    }

    public Guid Id { get; }

    /// <summary>Unique in the document, such as Coincident1. Macros name a mate by it.</summary>
    public string Name { get; set; }

    public MateType Type { get; }

    public GeomRef A { get; set; }

    public GeomRef B { get; set; }

    /// <summary>A length in model units for Distance and Insert, an angle in degrees for Angle. Zero otherwise.</summary>
    public double Value { get; set; }

    public Align Align { get; set; }

    /// <summary>A suppressed mate stays in the model and takes no part in solving.</summary>
    public bool Suppressed { get; set; }

    /// <summary>True when either reference is on the component.</summary>
    public bool Involves(Guid component) => A.Component == component || B.Component == component;

    /// <summary>True when the type takes a value the user can edit.</summary>
    public bool HasValue => Type == MateType.Distance || Type == MateType.Angle || Type == MateType.Insert;

    public Mate Clone()
      => new Mate(Id, Name, Type, A, B) { Value = Value, Align = Align, Suppressed = Suppressed };

    public override string ToString() => Name + " (" + Type + ")";
  }
}
