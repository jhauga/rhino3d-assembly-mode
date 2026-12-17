namespace AssemblyMode.Core.Model
{
  /// <summary>The kinds of mate. The name of a value is the word shown to the user.</summary>
  public enum MateType
  {
    /// <summary>Two entities lie on each other: face on face, point on line, line in plane.</summary>
    Coincident,

    /// <summary>Two axes share one line, or two centers one point.</summary>
    Concentric,

    /// <summary>Two entities keep a set distance.</summary>
    Distance,

    /// <summary>Two directions keep a set angle.</summary>
    Angle,

    /// <summary>Two directions stay parallel.</summary>
    Parallel,

    /// <summary>Two directions stay at a right angle.</summary>
    Perpendicular,

    /// <summary>A plane touches a cylinder or a sphere, or two cylinders touch.</summary>
    Tangent,

    /// <summary>Two circles share an axis and their planes meet: a pin in a hole.</summary>
    Insert,

    /// <summary>Two components keep the placement they have to each other.</summary>
    Lock,
  }
}
