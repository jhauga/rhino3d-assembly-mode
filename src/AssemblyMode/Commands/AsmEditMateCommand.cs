using AssemblyMode.Core.Model;
using AssemblyMode.Core.Runtime;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Changes a mate and solves again. The mate is named first, then Value (the
  /// distance or the angle), Align (Keep, Aligned, AntiAligned) and Flip are set, and
  /// Enter applies them: <c>_-AsmEditMate "Distance1" _Value=12.5 _Enter</c>. A change
  /// that the other mates do not allow is refused and nothing moves.
  /// </summary>
  public class AsmEditMateCommand : AsmCommand
  {
    static readonly string[] AlignNames = { "Keep", "Aligned", "AntiAligned" };

    public override string EnglishName => "AsmEditMate";

    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
      AssemblyDoc state = AssemblyDoc.For(doc);
      if (state.Model.Mates.Count == 0)
      {
        Say("There are no mates to change.");
        return Result.Nothing;
      }

      var getName = new GetString();
      getName.SetCommandPrompt("Mate to change");
      if (getName.Get() != GetResult.String)
        return Result.Cancel;
      string name = (getName.StringResult() ?? string.Empty).Trim().Trim('"');

      Mate mate = state.Model.FindMate(name);
      if (mate == null)
      {
        Say("There is no mate named " + name + ".");
        return Result.Failure;
      }

      double value = mate.Value;
      int align = 0;
      bool flip = false;
      for (;;)
      {
        var get = new GetOption();
        get.SetCommandPrompt("Change " + mate.Name);
        get.AcceptNothing(true);
        var valueOption = new OptionDouble(value);
        var flipOption = new OptionToggle(flip, "No", "Yes");
        if (mate.HasValue)
          get.AddOptionDouble("Value", ref valueOption);
        int alignIndex = get.AddOptionList("Align", AlignNames, align);
        get.AddOptionToggle("Flip", ref flipOption);

        GetResult got = get.Get();
        value = valueOption.CurrentValue;
        flip = flipOption.CurrentValue;
        if (got == GetResult.Nothing)
          break;
        if (got != GetResult.Option)
          return Result.Cancel;
        if (get.OptionIndex() == alignIndex)
          align = get.Option().CurrentListOptionIndex;
      }

      Align? settled = null;
      if (align == 1) settled = Align.Aligned;
      if (align == 2) settled = Align.AntiAligned;

      string message;
      bool changed = AssemblyService.EditMate(doc, mate.Name, mate.HasValue ? (double?)value : null, settled, flip, out message);
      Say(message);
      return changed ? Result.Success : Result.Failure;
    }
  }
}
