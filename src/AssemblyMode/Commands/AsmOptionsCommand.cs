using AssemblyMode.Core.Runtime;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Sets the assembly's options, which are saved with the model. AutoSolve says
  /// whether the mates are solved again after Move, Rotate or the gumball moves a
  /// component. Highlight is the colour of the entity under the cursor while
  /// picking, written as #rrggbb. Enter applies them:
  /// <c>_-AsmOptions _AutoSolve=_Off _Enter</c>.
  /// </summary>
  public class AsmOptionsCommand : AsmCommand
  {
    public override string EnglishName => "AsmOptions";

    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
      AssemblyDoc state = AssemblyDoc.For(doc);
      bool autoSolve = state.Model.Settings.AutoSolve;
      string highlight = null;

      for (;;)
      {
        var get = new GetOption();
        get.SetCommandPrompt("Assembly options");
        get.AcceptNothing(true);
        var solve = new OptionToggle(autoSolve, "Off", "On");
        get.AddOptionToggle("AutoSolve", ref solve);
        int colourOption = get.AddOption("Highlight", highlight ?? state.Model.Settings.Highlight);

        GetResult got = get.Get();
        autoSolve = solve.CurrentValue;
        if (got == GetResult.Nothing)
          break;
        if (got != GetResult.Option)
          return Result.Cancel;

        if (get.OptionIndex() == colourOption)
        {
          var getColour = new GetString();
          getColour.SetCommandPrompt("Highlight colour as #rrggbb");
          getColour.AcceptNothing(true);
          if (getColour.Get() == GetResult.String)
            highlight = (getColour.StringResult() ?? string.Empty).Trim();
        }
      }

      string message;
      bool set = AssemblyService.SetOptions(doc, autoSolve, highlight, out message);
      Say(message);
      return set ? Result.Success : Result.Failure;
    }
  }
}
