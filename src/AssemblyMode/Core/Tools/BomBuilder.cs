using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace AssemblyMode.Core.Tools
{
  /// <summary>One component as the bill of materials sees it.</summary>
  public sealed class BomPart
  {
    public BomPart(string key, string part, string description = null, string source = null)
    {
      Key = key ?? string.Empty;
      Part = part ?? string.Empty;
      Description = description ?? string.Empty;
      Source = source ?? string.Empty;
    }

    /// <summary>What makes two components the same part: the block they are instances of.</summary>
    public string Key { get; }

    /// <summary>The block's name.</summary>
    public string Part { get; }

    public string Description { get; }

    /// <summary>The name of the file the block is linked to, or an empty string.</summary>
    public string Source { get; }
  }

  /// <summary>One line of a bill of materials.</summary>
  public sealed class BomLine
  {
    public int Item;
    public string Part = string.Empty;
    public int Quantity;
    public string Description = string.Empty;
    public string Source = string.Empty;
  }

  /// <summary>
  /// Makes a bill of materials from the components of an assembly: one line per
  /// part with how many there are of it, in the order the parts first appear. The
  /// same lines go out as an aligned table, as tab separated text for the clipboard,
  /// as a CSV file and as JSON.
  /// </summary>
  public static class BomBuilder
  {
    public static readonly string[] Headings = { "Item", "Part", "Quantity", "Description", "Source" };

    /// <summary>Groups the components by part and numbers the lines from 1.</summary>
    public static List<BomLine> Build(IEnumerable<BomPart> components)
    {
      var lines = new List<BomLine>();
      var byKey = new Dictionary<string, BomLine>(StringComparer.Ordinal);
      if (components == null)
        return lines;

      foreach (BomPart component in components)
      {
        if (component == null)
          continue;
        BomLine line;
        if (!byKey.TryGetValue(component.Key, out line))
        {
          line = new BomLine
          {
            Item = lines.Count + 1,
            Part = component.Part,
            Description = component.Description,
            Source = component.Source,
          };
          byKey[component.Key] = line;
          lines.Add(line);
        }
        line.Quantity++;
      }
      return lines;
    }

    /// <summary>How many components the lines count together.</summary>
    public static int Total(IReadOnlyList<BomLine> lines)
    {
      int total = 0;
      foreach (BomLine line in lines)
        total += line.Quantity;
      return total;
    }

    static string[] Cells(BomLine line)
    {
      return new[]
      {
        line.Item.ToString(CultureInfo.InvariantCulture),
        line.Part,
        line.Quantity.ToString(CultureInfo.InvariantCulture),
        line.Description,
        line.Source,
      };
    }

    /// <summary>
    /// The lines as a table for the command line: a heading, then one row per part,
    /// the columns padded to line up and the numbers set to the right. A column with
    /// nothing in it for any part is left out.
    /// </summary>
    public static List<string> TableLines(IReadOnlyList<BomLine> lines)
    {
      var rows = new List<string[]> { Headings };
      foreach (BomLine line in lines)
        rows.Add(Cells(line));

      var shown = new List<int>();
      for (int column = 0; column < Headings.Length; column++)
      {
        bool any = column < 3;
        for (int row = 1; row < rows.Count && !any; row++)
          any = rows[row][column].Length > 0;
        if (any)
          shown.Add(column);
      }

      var widths = new int[Headings.Length];
      foreach (string[] row in rows)
      {
        foreach (int column in shown)
          widths[column] = System.Math.Max(widths[column], row[column].Length);
      }

      var table = new List<string>();
      foreach (string[] row in rows)
      {
        var text = new StringBuilder();
        foreach (int column in shown)
        {
          if (text.Length > 0)
            text.Append("  ");
          bool number = column == 0 || column == 2;
          text.Append(number ? row[column].PadLeft(widths[column]) : row[column].PadRight(widths[column]));
        }
        table.Add(text.ToString().TrimEnd());
      }
      return table;
    }

    /// <summary>The lines as tab separated text with a heading, for pasting into a spreadsheet.</summary>
    public static string ToTabbed(IReadOnlyList<BomLine> lines)
    {
      var text = new StringBuilder();
      text.Append(string.Join("\t", Headings)).Append(Csv.NewLine);
      foreach (BomLine line in lines)
      {
        string[] cells = Cells(line);
        for (int i = 0; i < cells.Length; i++)
          cells[i] = cells[i].Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        text.Append(string.Join("\t", cells)).Append(Csv.NewLine);
      }
      return text.ToString();
    }

    /// <summary>The lines as CSV text: a heading line, then one line per part.</summary>
    public static string ToCsv(IReadOnlyList<BomLine> lines)
    {
      var rows = new List<IEnumerable<string>> { Headings };
      foreach (BomLine line in lines)
        rows.Add(Cells(line));
      return Csv.Document(rows);
    }

    /// <summary>The lines as JSON: total, and lines with item, part, quantity, description and source.</summary>
    public static string ToJson(IReadOnlyList<BomLine> lines)
    {
      using (var stream = new MemoryStream())
      {
        using (var writer = new Utf8JsonWriter(stream))
        {
          writer.WriteStartObject();
          writer.WriteNumber("total", Total(lines));
          writer.WriteStartArray("lines");
          foreach (BomLine line in lines)
          {
            writer.WriteStartObject();
            writer.WriteNumber("item", line.Item);
            writer.WriteString("part", line.Part);
            writer.WriteNumber("quantity", line.Quantity);
            writer.WriteString("description", line.Description);
            writer.WriteString("source", line.Source);
            writer.WriteEndObject();
          }
          writer.WriteEndArray();
          writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
      }
    }
  }
}
