using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using AssemblyMode.Core.Runtime;
using AssemblyMode.Core.Tools;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Lists the parts of the assembly and how many there are of each: one line per
  /// block that has components. Typed, it prints the list as a table. With a dash it
  /// asks for Output first: CommandLine prints the table, Clipboard copies the list
  /// as tab separated text for a spreadsheet, and File writes a CSV file, whose path
  /// the File option takes: <c>_-AsmBom _File "C:\Parts\bom.csv" _Enter</c>.
  /// </summary>
  public class AsmBomCommand : AsmCommand
  {
    static readonly string[] Outputs = { "CommandLine", "Clipboard", "File" };

    public override string EnglishName => "AsmBom";

    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
      int output = 0;
      string path = null;

      if (mode == RunMode.Scripted)
      {
        for (;;)
        {
          var get = new GetOption();
          get.SetCommandPrompt("Bill of materials");
          get.AcceptNothing(true);
          int outputOption = get.AddOptionList("Output", Outputs, output);
          int fileOption = get.AddOption("File");

          GetResult got = get.Get();
          if (got == GetResult.Nothing)
            break;
          if (got != GetResult.Option)
            return Result.Cancel;
          if (get.OptionIndex() == outputOption)
          {
            output = get.Option().CurrentListOptionIndex;
          }
          else if (get.OptionIndex() == fileOption)
          {
            // Naming a file says where the list goes.
            Result asked = AskPath(out path);
            if (asked != Result.Success)
              return asked;
            output = 2;
          }
        }

        if (output == 2 && string.IsNullOrWhiteSpace(path))
        {
          Result asked = AskPath(out path);
          if (asked != Result.Success)
            return asked;
        }
      }

      List<BomLine> lines = AssemblyService.Bom(doc);
      if (lines.Count == 0)
      {
        Say("There are no components yet.");
        return Result.Nothing;
      }
      string summary = lines.Count.ToString(CultureInfo.InvariantCulture) + (lines.Count == 1 ? " part, " : " parts, ")
                     + BomBuilder.Total(lines).ToString(CultureInfo.InvariantCulture) + " components";

      if (output == 1)
      {
        new Eto.Forms.Clipboard { Text = BomBuilder.ToTabbed(lines) };
        Say("Bill of materials copied: " + summary + ".");
        return Result.Success;
      }

      if (output == 2)
      {
        try
        {
          // The mark at the start lets a spreadsheet read names with accents as they are.
          File.WriteAllText(path, BomBuilder.ToCsv(lines), new UTF8Encoding(true));
        }
        catch (Exception ex)
        {
          Say("The bill of materials was not written: " + ex.Message);
          return Result.Failure;
        }
        Say("Bill of materials written to " + path + ": " + summary + ".");
        return Result.Success;
      }

      RhinoApp.WriteLine("Bill of materials: " + summary + ".");
      foreach (string line in BomBuilder.TableLines(lines))
        RhinoApp.WriteLine("  " + line);
      return Result.Success;
    }

    static Result AskPath(out string path)
    {
      path = null;
      var get = new GetString();
      get.SetCommandPrompt("CSV file to write");
      if (get.Get() != GetResult.String)
        return Result.Cancel;
      path = (get.StringResult() ?? string.Empty).Trim().Trim('"');
      if (path.Length == 0)
        return Result.Cancel;
      return Result.Success;
    }
  }
}
