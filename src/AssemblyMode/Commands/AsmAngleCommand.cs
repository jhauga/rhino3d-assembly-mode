using AssemblyMode.Core.Model;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Holds two directions at a set angle, and asks for the angle in degrees. Planes
  /// are taken by their normals and lines by their directions. Scripted:
  /// <c>_-AsmAngle 40,40,10 27,18,10 30</c>.
  /// </summary>
  public class AsmAngleCommand : MateCommandBase
  {
    public override string EnglishName => "AsmAngle";

    protected override MateType? FixedType => MateType.Angle;
  }
}
