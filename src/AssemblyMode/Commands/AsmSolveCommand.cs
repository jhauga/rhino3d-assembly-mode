using AssemblyMode.Core.Runtime;
using Rhino;
using Rhino.Commands;

namespace AssemblyMode.Commands
{
  /// <summary>Solves the whole assembly and prints the report.</summary>
  public class AsmSolveCommand : AsmCommand
  {
    public override string EnglishName => "AsmSolve";

    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
      SolveReport report = AssemblyService.Solve(doc);
      Print(report);
      return report.Solved ? Result.Success : Result.Failure;
    }
  }
}
