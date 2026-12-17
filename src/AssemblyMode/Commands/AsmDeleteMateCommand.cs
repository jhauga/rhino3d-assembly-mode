using System.Collections.Generic;
using AssemblyMode.Core.Runtime;
using Rhino;
using Rhino.Commands;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Deletes mates. They are named one after another and Enter ends the list:
  /// <c>_-AsmDeleteMate "Distance1" _Enter</c>.
  /// </summary>
  public class AsmDeleteMateCommand : AsmCommand
  {
    public override string EnglishName => "AsmDeleteMate";

    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
      int unused = 0;
      List<string> names;
      Result asked = AskMateNames(doc, "Mate to delete", null, null, ref unused, out names);
      if (asked != Result.Success)
        return asked;

      int done = 0;
      foreach (string name in names)
      {
        string message;
        if (AssemblyService.DeleteMate(doc, name, out message))
          done++;
        Say(message);
      }
      return done > 0 ? Result.Success : Result.Failure;
    }
  }
}
