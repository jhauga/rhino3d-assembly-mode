using AssemblyMode.Core.Model;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Keeps two directions at a right angle: two faces, two edges, or an edge
  /// standing on a face. Scripted: <c>_-AsmPerpendicular 0,40,5 27,18,10</c>.
  /// </summary>
  public class AsmPerpendicularCommand : MateCommandBase
  {
    public override string EnglishName => "AsmPerpendicular";

    protected override MateType? FixedType => MateType.Perpendicular;
  }
}
