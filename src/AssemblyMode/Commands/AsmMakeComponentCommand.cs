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
  /// Turns the selected objects into a component in place. Loose objects become one
  /// new block and nothing moves; selected block instances are marked as components
  /// as they are. The first component of a model is grounded. The new block's name
  /// is asked for after the objects; Enter takes the object's own name, or Part.
  /// With the objects selected: <c>_-AsmMakeComponent Bracket</c>.
  /// </summary>
  public class AsmMakeComponentCommand : AsmCommand
  {
    public override string EnglishName => "AsmMakeComponent";

    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
      string name = string.Empty;

      var go = new GetObject();
      go.SetCommandPrompt("Select objects to make a component");
      go.GeometryFilter = ObjectType.AnyObject;
      go.SubObjectSelect = false;
      go.GroupSelect = true;
      go.EnableClearObjectsOnEntry(false);
      go.EnableUnselectObjectsOnExit(false);
      go.DeselectAllBeforePostSelect = false;
      int nameOption = mode == RunMode.Interactive ? go.AddOption("Name") : -1;

      for (;;)
      {
        GetResult got = go.GetMultiple(1, 0);
        if (got == GetResult.Option)
        {
          if (go.OptionIndex() == nameOption)
          {
            Result asked = AskName(ref name);
            if (asked != Result.Success)
              return asked;
          }
          go.EnablePreSelect(false, true);
          continue;
        }
        if (got != GetResult.Object)
          return go.CommandResult() == Result.Success ? Result.Cancel : go.CommandResult();
        break;
      }

      var ids = new List<Guid>();
      bool loose = false;
      for (int i = 0; i < go.ObjectCount; i++)
      {
        ids.Add(go.Object(i).ObjectId);
        if (!(go.Object(i).Object() is InstanceObject))
          loose = true;
      }

      // A new block needs a name. Block instances keep the block they have, so typed,
      // the command asks only when there are loose objects and no name was given yet.
      if (mode == RunMode.Scripted || (loose && name.Length == 0))
      {
        Result asked = AskName(ref name);
        if (asked != Result.Success)
          return asked;
      }

      List<Guid> made;
      string message;
      bool ok = AssemblyService.MakeComponent(doc, ids, name, out made, out message);
      Say(message);
      if (!ok)
        return Result.Failure;

      doc.Objects.UnselectAll();
      foreach (Guid id in made)
        doc.Objects.Select(id);
      doc.Views.Redraw();
      return Result.Success;
    }

    /// <summary>Asks for the block's name. Enter keeps what is there, and an empty name lets the command choose one.</summary>
    static Result AskName(ref string name)
    {
      var get = new GetString();
      get.SetCommandPrompt("Component name");
      get.AcceptNothing(true);
      if (!string.IsNullOrEmpty(name))
        get.SetDefaultString(name);
      GetResult got = get.Get();
      if (got == GetResult.Nothing)
        return Result.Success;
      if (got != GetResult.String)
        return Result.Cancel;
      name = (get.StringResult() ?? string.Empty).Trim();
      return Result.Success;
    }
  }
}
