using AssemblyMode.Core.Runtime;
using AssemblyMode.Core.Tools;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Spreads the components apart to show how the assembly goes together, or brings
  /// them back. Typed, it explodes a collapsed assembly by a factor of 2 and
  /// collapses an exploded one. With a dash it asks for State (Explode, Collapse,
  /// Toggle) and Factor first: <c>_-AsmExplode _State=_Explode _Factor=3 _Enter</c>.
  /// A factor of 2 doubles every component's distance from the assembly's center.
  /// While the assembly is exploded its mates are paused; collapsing puts every
  /// component back where it stood and solves the mates.
  /// </summary>
  public class AsmExplodeCommand : AsmCommand
  {
    static readonly string[] States = { "Explode", "Collapse", "Toggle" };

    public override string EnglishName => "AsmExplode";

    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
      int state = 2;
      double factor = ExplodePlanner.DefaultFactor;

      if (mode == RunMode.Scripted)
      {
        for (;;)
        {
          var get = new GetOption();
          get.SetCommandPrompt("Explode or collapse the assembly");
          get.AcceptNothing(true);
          int stateOption = get.AddOptionList("State", States, state);
          var factorOption = new OptionDouble(factor);
          get.AddOptionDouble("Factor", ref factorOption);

          GetResult got = get.Get();
          factor = factorOption.CurrentValue;
          if (got == GetResult.Nothing)
            break;
          if (got != GetResult.Option)
            return Result.Cancel;
          if (get.OptionIndex() == stateOption)
            state = get.Option().CurrentListOptionIndex;
        }
      }

      bool exploded = AssemblyDoc.For(doc).Model.IsExploded;
      bool explode = state == 0 || (state == 2 && !exploded);

      string message;
      bool done = explode
        ? AssemblyService.Explode(doc, factor, out message)
        : AssemblyService.Collapse(doc, out message);
      Say(message);
      return done ? Result.Success : Result.Nothing;
    }
  }
}
