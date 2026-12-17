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
  /// The base of every Asm command. It turns assembly mode on the first time a
  /// command is used in a document, keeps a failure inside the command, and holds
  /// the prompts the commands share. Every command works typed, scripted with a
  /// dash, and from the panel; none opens a dialog.
  /// </summary>
  public abstract class AsmCommand : Command
  {
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
      try
      {
        if (AssemblyService.SetMode(doc, true))
          RhinoApp.WriteLine("Assembly mode is on for this model.");
        return Run(doc, mode);
      }
      catch (Exception ex)
      {
        RhinoApp.WriteLine(EnglishName + " stopped: " + ex.Message);
        return Result.Failure;
      }
    }

    protected abstract Result Run(RhinoDoc doc, RunMode mode);

    protected static void Say(string message)
    {
      if (!string.IsNullOrWhiteSpace(message))
        RhinoApp.WriteLine(message);
    }

    /// <summary>
    /// Asks for components. Components that are selected already are taken without a
    /// prompt. <paramref name="options"/> may add options to the prompt and is called
    /// again after each one is used.
    /// </summary>
    protected static Result PickComponents(string prompt, out List<Guid> ids, Action<GetObject> options = null,
                                           Action<GetObject> onOption = null)
    {
      ids = new List<Guid>();
      var go = new GetObject();
      go.SetCommandPrompt(prompt);
      go.GeometryFilter = ObjectType.InstanceReference;
      go.SetCustomGeometryFilter((obj, geometry, index) => ComponentTable.IsComponent(obj));
      go.SubObjectSelect = false;
      go.GroupSelect = true;
      go.EnableClearObjectsOnEntry(false);
      go.EnableUnselectObjectsOnExit(false);
      go.DeselectAllBeforePostSelect = false;
      if (options != null)
        options(go);

      for (;;)
      {
        GetResult got = go.GetMultiple(1, 0);
        if (got == GetResult.Option)
        {
          if (onOption != null)
            onOption(go);
          go.EnablePreSelect(false, true);
          continue;
        }
        if (got != GetResult.Object)
          return go.CommandResult() == Result.Success ? Result.Cancel : go.CommandResult();
        break;
      }

      for (int i = 0; i < go.ObjectCount; i++)
        ids.Add(go.Object(i).ObjectId);
      return Result.Success;
    }

    /// <summary>
    /// Asks which of a few named values to use, on the command line. Enter keeps the
    /// one shown. Used by the scripted form of a command, after its objects.
    /// </summary>
    protected static Result PickFromList(string prompt, string optionName, string[] names, ref int current)
    {
      for (;;)
      {
        var get = new GetOption();
        get.SetCommandPrompt(prompt);
        get.AcceptNothing(true);
        int option = get.AddOptionList(optionName, names, current);
        GetResult got = get.Get();
        if (got == GetResult.Nothing)
          return Result.Success;
        if (got != GetResult.Option)
          return Result.Cancel;
        if (get.OptionIndex() == option)
          current = get.Option().CurrentListOptionIndex;
      }
    }

    /// <summary>Prints a report: the status, then each mate and each component.</summary>
    internal static void Print(SolveReport report)
    {
      if (report == null)
        return;
      RhinoApp.WriteLine("Assembly: " + report.Status + ", " + report.Components.Count + " components, " + report.Mates.Count + " mates.");
      foreach (MateReport mate in report.Mates)
        RhinoApp.WriteLine("  " + mate.Name + "  " + mate.A + ", " + mate.B + "  " + mate.Status);
      foreach (ComponentReport component in report.Components)
        RhinoApp.WriteLine("  " + component.Name + "  " + component.Status);
      Say(report.Message);
    }
  }
}
