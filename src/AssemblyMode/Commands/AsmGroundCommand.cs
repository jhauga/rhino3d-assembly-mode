using System;
using System.Collections.Generic;
using AssemblyMode.Core.Runtime;
using Rhino;
using Rhino.Commands;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Grounds or frees the selected components. The solver never moves a grounded
  /// component. Typed, it toggles each one. With a dash it asks for State after the
  /// components: <c>_-AsmGround _SelID id _Enter _State=_On _Enter</c>.
  /// </summary>
  public class AsmGroundCommand : AsmCommand
  {
    static readonly string[] States = { "Toggle", "On", "Off" };

    public override string EnglishName => "AsmGround";

    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
      List<Guid> ids;
      Result picked = PickComponents("Select components to ground or free", out ids);
      if (picked != Result.Success)
        return picked;

      int state = 0;
      if (mode == RunMode.Scripted)
      {
        Result asked = PickFromList("Ground state", "State", States, ref state);
        if (asked != Result.Success)
          return asked;
      }

      int changed = 0;
      foreach (Guid id in ids)
      {
        ComponentInfo component = ComponentTable.Find(doc, id);
        if (component == null)
          continue;
        bool grounded = state == 0 ? !component.Grounded : state == 1;
        string message;
        if (AssemblyService.Ground(doc, id, grounded, out message))
          changed++;
        Say(message);
      }
      return changed > 0 ? Result.Success : Result.Nothing;
    }
  }
}
