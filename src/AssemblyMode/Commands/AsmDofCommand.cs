using System.Globalization;
using AssemblyMode.Core.Runtime;
using Rhino;
using Rhino.Commands;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Prints how each component can still move: grounded, fixed by its mates, or the
  /// number of free movements its mates leave it, out of six. Nothing is picked and
  /// nothing moves.
  /// </summary>
  public class AsmDofCommand : AsmCommand
  {
    public override string EnglishName => "AsmDof";

    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
      SolveReport report = AssemblyService.Check(doc);
      if (report.Components.Count == 0)
      {
        Say("There are no components yet.");
        return Result.Nothing;
      }

      string total = report.Freedom.HasValue
        ? report.Freedom.Value.ToString(CultureInfo.InvariantCulture) + (report.Freedom.Value == 1 ? " free movement" : " free movements") + " in all."
        : "the free movements were not counted.";
      RhinoApp.WriteLine("Freedom: " + report.Components.Count.ToString(CultureInfo.InvariantCulture)
                         + (report.Components.Count == 1 ? " component, " : " components, ") + total);
      foreach (ComponentReport component in report.Components)
        RhinoApp.WriteLine("  " + component.Name + "  " + component.Status);
      if (AssemblyDoc.For(doc).Model.IsExploded)
        Say("The assembly is exploded and its mates are paused, so every free component counts all six of its movements.");
      return Result.Success;
    }
  }
}
