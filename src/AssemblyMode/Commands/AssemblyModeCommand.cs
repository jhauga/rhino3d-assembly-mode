using AssemblyMode.Core.Runtime;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Opens the Assembly Mode panel and turns assembly mode on or off for the
  /// document. Typed, it shows the panel and turns the mode on. With a dash it asks
  /// for Mode (On, Off, Toggle) and Panel (Show, Hide, Keep) on the command line:
  /// <c>_-AssemblyMode _Mode=_Off _Panel=_Keep _Enter</c>.
  /// </summary>
  public class AssemblyModeCommand : Command
  {
    static readonly string[] ModeNames = { "On", "Off", "Toggle" };
    static readonly string[] PanelNames = { "Show", "Hide", "Keep" };

    public AssemblyModeCommand() { Instance = this; }

    public static AssemblyModeCommand Instance { get; private set; }

    public override string EnglishName => "AssemblyMode";

    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
      int modeChoice = 0;
      int panelChoice = 0;

      if (mode == RunMode.Scripted)
      {
        for (;;)
        {
          var get = new GetOption();
          get.SetCommandPrompt("Assembly mode");
          get.AcceptNothing(true);
          int modeOption = get.AddOptionList("Mode", ModeNames, modeChoice);
          int panelOption = get.AddOptionList("Panel", PanelNames, panelChoice);
          GetResult got = get.Get();
          if (got == GetResult.Nothing)
            break;
          if (got != GetResult.Option)
            return Result.Cancel;
          if (get.OptionIndex() == modeOption)
            modeChoice = get.Option().CurrentListOptionIndex;
          else if (get.OptionIndex() == panelOption)
            panelChoice = get.Option().CurrentListOptionIndex;
        }
      }

      AssemblyDoc state = AssemblyDoc.For(doc);
      bool wanted = modeChoice == 0 || (modeChoice == 2 && !state.Model.ModeOn);
      if (AssemblyService.SetMode(doc, wanted))
        RhinoApp.WriteLine(wanted ? "Assembly mode is on for this model." : "Assembly mode is off for this model.");

      var panelId = Views.AssemblyModePanel.PanelId;
      if (panelChoice == 0)
        Panels.OpenPanel(panelId, true);   // opening a panel that is open brings its tab to the front
      else if (panelChoice == 1)
        Panels.ClosePanel(panelId);

      return Result.Success;
    }
  }
}
