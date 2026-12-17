using System.Collections.Generic;
using AssemblyMode.Core.Model;
using AssemblyMode.Core.Runtime;
using Rhino;
using Rhino.Commands;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Suppresses mates or brings them back. A suppressed mate stays in the model and
  /// takes no part in solving. Mates are named one after another, State (Toggle, On,
  /// Off) says what to do, and Enter ends the list:
  /// <c>_-AsmSuppress "Distance1" _State=_On _Enter</c>.
  /// </summary>
  public class AsmSuppressCommand : AsmCommand
  {
    static readonly string[] States = { "Toggle", "On", "Off" };

    public override string EnglishName => "AsmSuppress";

    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
      int state = 0;
      List<string> names;
      Result asked = AskMateNames(doc, "Mate to suppress or restore", "State", States, ref state, out names);
      if (asked != Result.Success)
        return asked;

      AssemblyDoc assembly = AssemblyDoc.For(doc);
      int done = 0;
      foreach (string name in names)
      {
        Mate mate = assembly.Model.FindMate(name);
        if (mate == null)
        {
          Say("There is no mate named " + name + ".");
          continue;
        }
        bool suppressed = state == 0 ? !mate.Suppressed : state == 1;
        string message;
        if (AssemblyService.Suppress(doc, mate.Name, suppressed, out message))
          done++;
        Say(message);
      }
      return done > 0 ? Result.Success : Result.Failure;
    }
  }
}
