using AssemblyMode.Core.Model;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Makes two entities lie on each other: face on face, a point on a line, a line
  /// in a plane. Two faces meet anti-aligned unless Align says otherwise. Scripted:
  /// <c>_-AsmCoincident 40,40,10 27,18,10</c>.
  /// </summary>
  public class AsmCoincidentCommand : MateCommandBase
  {
    public override string EnglishName => "AsmCoincident";

    protected override MateType? FixedType => MateType.Coincident;
  }
}
