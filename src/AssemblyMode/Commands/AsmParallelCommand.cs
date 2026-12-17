using AssemblyMode.Core.Model;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Keeps two directions parallel: two faces, two edges, or an edge and a face.
  /// Scripted: <c>_-AsmParallel 0,40,5 5,32,20</c>.
  /// </summary>
  public class AsmParallelCommand : MateCommandBase
  {
    public override string EnglishName => "AsmParallel";

    protected override MateType? FixedType => MateType.Parallel;
  }
}
