using AssemblyMode.Core.Model;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Holds two entities a set distance apart, and asks for the distance. Between
  /// two faces it is measured along the first face's normal; Flip puts it on the
  /// other side. Scripted: <c>_-AsmDistance 80,40,5 120,27,10 5</c>.
  /// </summary>
  public class AsmDistanceCommand : MateCommandBase
  {
    public override string EnglishName => "AsmDistance";

    protected override MateType? FixedType => MateType.Distance;
  }
}
