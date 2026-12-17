using Rhino;
using Rhino.Commands;
using Rhino.UI;

namespace AssemblyMode.Commands
{
  /// <summary>Opens the Assembly Mode panel. No prompts, so it is safe in scripted mode.</summary>
  public class AssemblyModeCommand : Command
  {
    public AssemblyModeCommand() { Instance = this; }

    public static AssemblyModeCommand Instance { get; private set; }

    public override string EnglishName => "AssemblyMode";

    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
      // Opening a panel that is already open brings its tab to the front.
      Panels.OpenPanel(Views.AssemblyModePanel.PanelId, true);
      return Result.Success;
    }
  }
}
