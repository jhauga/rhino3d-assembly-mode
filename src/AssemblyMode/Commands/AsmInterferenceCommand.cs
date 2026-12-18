using System;
using System.Collections.Generic;
using AssemblyMode.Core.Runtime;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Reports the components that share space. With two or more components selected
  /// it compares those; otherwise it compares them all. Typed, it prints the pairs
  /// and changes nothing. With a dash it asks for Mark and Clear first: Mark=Yes
  /// adds the overlaps to the model as solids on the layer Assembly
  /// Mode::Interference, and Clear deletes them again:
  /// <c>_-AsmInterference _Mark=_Yes _Enter</c>, <c>_-AsmInterference _Clear</c>.
  /// </summary>
  public class AsmInterferenceCommand : AsmCommand
  {
    public override string EnglishName => "AsmInterference";

    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
      bool mark = false;
      if (mode == RunMode.Scripted)
      {
        for (;;)
        {
          var get = new GetOption();
          get.SetCommandPrompt("Check interference");
          get.AcceptNothing(true);
          var markOption = new OptionToggle(mark, "No", "Yes");
          get.AddOptionToggle("Mark", ref markOption);
          int clear = get.AddOption("Clear");

          GetResult got = get.Get();
          mark = markOption.CurrentValue;
          if (got == GetResult.Nothing)
            break;
          if (got != GetResult.Option)
            return Result.Cancel;
          if (get.OptionIndex() == clear)
          {
            int removed = Interference.Clear(doc);
            Say(removed == 0
              ? "There are no marked overlaps to delete."
              : "Deleted " + removed + (removed == 1 ? " marked overlap." : " marked overlaps."));
            return Result.Success;
          }
        }
      }

      var selected = new List<Guid>();
      foreach (RhinoObject obj in doc.Objects.GetSelectedObjects(false, false))
      {
        if (ComponentTable.IsComponent(obj))
          selected.Add(obj.Id);
      }

      InterferenceReport report = Interference.Check(doc, AssemblyDoc.For(doc), selected);
      foreach (string line in Interference.Lines(doc, report))
        RhinoApp.WriteLine(line);
      if (report.Components < 2)
        return Result.Nothing;

      if (mark)
      {
        int added = Interference.Mark(doc, report);
        if (added > 0)
          Say("Added " + added + (added == 1 ? " overlap" : " overlaps") + " to the layer " + Interference.LayerPath + ".");
      }
      else if (report.Pairs.Count > 0)
      {
        Say("-AsmInterference with Mark=Yes adds the overlaps to the model.");
      }
      return Result.Success;
    }
  }
}
