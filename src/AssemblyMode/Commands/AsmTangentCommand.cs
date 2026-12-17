using AssemblyMode.Core.Model;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Makes a plane touch a cylinder or a sphere, or two cylinders touch each other.
  /// Flip takes the other side. Scripted: <c>_-AsmTangent 40,40,10 60,25,40</c>.
  /// </summary>
  public class AsmTangentCommand : MateCommandBase
  {
    public override string EnglishName => "AsmTangent";

    protected override MateType? FixedType => MateType.Tangent;
  }
}
