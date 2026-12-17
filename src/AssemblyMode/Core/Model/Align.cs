namespace AssemblyMode.Core.Model
{
  /// <summary>
  /// Whether the two directions of a mate point the same way or oppose each other.
  /// For a Tangent mate the same value records the side: Aligned is the positive
  /// side of the plane or outside tangency, AntiAligned the negative side or inside
  /// tangency.
  /// </summary>
  public enum Align
  {
    Aligned,
    AntiAligned,
  }

  /// <summary>
  /// What a command accepts for the alignment. Closest is settled into one of the two
  /// stored values from where the components are when the mate is made.
  /// </summary>
  public enum AlignChoice
  {
    Aligned,
    AntiAligned,
    Closest,
  }

  public static class AlignExtensions
  {
    /// <summary>+1 for Aligned and -1 for AntiAligned: the sign the solver's residuals use.</summary>
    public static double Sign(this Align align) => align == Align.Aligned ? 1.0 : -1.0;

    /// <summary>The other alignment.</summary>
    public static Align Flipped(this Align align) => align == Align.Aligned ? Align.AntiAligned : Align.Aligned;
  }
}
