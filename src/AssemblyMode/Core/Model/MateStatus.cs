namespace AssemblyMode.Core.Model
{
  /// <summary>The state of a mate. Worked out from the assembly each time, never stored.</summary>
  public enum MateStatus
  {
    /// <summary>The mate holds.</summary>
    Solved,

    /// <summary>The mate cannot hold together with the others.</summary>
    Conflict,

    /// <summary>The mate is switched off and takes no part in solving.</summary>
    Suppressed,

    /// <summary>One of the mate's components is gone.</summary>
    Missing,

    /// <summary>One of the mate's references no longer resolves to geometry.</summary>
    Broken,

    /// <summary>The assembly is exploded, so no mate is being solved.</summary>
    Paused,
  }
}
