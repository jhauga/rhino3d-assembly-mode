using System;
using AssemblyMode.Core.Runtime;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Adds a part file as a component at each picked point, until Enter. The file's
  /// geometry becomes a block that is embedded in the model and, with Link=Yes,
  /// linked to the file as well. The path is typed or pasted on the command line:
  /// <c>_-AsmPlace "C:\Parts\Bracket.3dm" _Link=_No 0,0,0 _Enter</c>.
  /// </summary>
  public class AsmPlaceCommand : AsmCommand
  {
    public override string EnglishName => "AsmPlace";

    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
      var getPath = new GetString();
      getPath.SetCommandPrompt("Part file to place");
      if (getPath.GetLiteralString() != GetResult.String)
        return Result.Cancel;
      string path = (getPath.StringResult() ?? string.Empty).Trim().Trim('"');
      if (path.Length == 0)
        return Result.Cancel;

      var link = new OptionToggle(true, "No", "Yes");
      string name = string.Empty;
      int placed = 0;

      for (;;)
      {
        var getPoint = new GetPoint();
        getPoint.SetCommandPrompt(placed == 0 ? "Point to place the part at" : "Next point, or Enter when done");
        getPoint.AcceptNothing(true);
        getPoint.AddOptionToggle("Link", ref link);
        int nameOption = getPoint.AddOption("Name");

        GetResult got = getPoint.Get();
        if (got == GetResult.Nothing)
          break;
        if (got == GetResult.Option)
        {
          if (getPoint.OptionIndex() == nameOption)
          {
            var getName = new GetString();
            getName.SetCommandPrompt("Block name");
            getName.AcceptNothing(true);
            if (getName.Get() == GetResult.String)
              name = (getName.StringResult() ?? string.Empty).Trim();
          }
          continue;
        }
        if (got != GetResult.Point)
          return placed > 0 ? Result.Success : Result.Cancel;

        Guid id;
        string message;
        Transform at = Transform.Translation(getPoint.Point() - Point3d.Origin);
        bool ok = AssemblyService.Place(doc, path, link.CurrentValue, name, at, out id, out message);
        Say(message);
        if (!ok)
          return placed > 0 ? Result.Success : Result.Failure;
        placed++;
      }

      return placed > 0 ? Result.Success : Result.Nothing;
    }
  }
}
