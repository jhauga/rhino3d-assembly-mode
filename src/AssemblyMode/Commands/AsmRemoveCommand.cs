using System;
using System.Collections.Generic;
using AssemblyMode.Core.Runtime;
using Rhino;
using Rhino.Commands;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Takes the selected components out of the assembly: they stop being components
  /// and their mates are deleted. The blocks themselves stay in the model.
  /// </summary>
  public class AsmRemoveCommand : AsmCommand
  {
    public override string EnglishName => "AsmRemove";

    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
      List<Guid> ids;
      Result picked = PickComponents("Select components to remove from the assembly", out ids);
      if (picked != Result.Success)
        return picked;

      string message;
      int removed = AssemblyService.Remove(doc, ids, out message);
      Say(message);
      return removed > 0 ? Result.Success : Result.Nothing;
    }
  }
}
