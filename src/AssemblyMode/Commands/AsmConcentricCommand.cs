using AssemblyMode.Core.Model;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Puts two axes on one line: a pin in a hole, two holes in line. A round face or
  /// a round edge is picked, or a point on its axis is typed. Scripted:
  /// <c>_-AsmConcentric 20,25,5 20,25,25</c>.
  /// </summary>
  public class AsmConcentricCommand : MateCommandBase
  {
    public override string EnglishName => "AsmConcentric";

    protected override MateType? FixedType => MateType.Concentric;
  }
}
