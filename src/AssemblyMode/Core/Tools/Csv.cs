using System.Collections.Generic;
using System.Text;

namespace AssemblyMode.Core.Tools
{
  /// <summary>
  /// Comma separated text as spreadsheets read it: fields joined by commas, lines
  /// ended by a carriage return and a line feed, and a field that holds a comma, a
  /// quote, a line break or a space at either end put in quotes with its own quotes
  /// doubled.
  /// </summary>
  public static class Csv
  {
    public const string NewLine = "\r\n";

    /// <summary>One field, quoted when it has to be.</summary>
    public static string Field(string value)
    {
      string text = value ?? string.Empty;
      bool quote = text.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0
                || (text.Length > 0 && (text[0] == ' ' || text[text.Length - 1] == ' '));
      return quote ? "\"" + text.Replace("\"", "\"\"") + "\"" : text;
    }

    /// <summary>One line, without its line ending.</summary>
    public static string Line(IEnumerable<string> fields)
    {
      var line = new StringBuilder();
      bool first = true;
      foreach (string field in fields)
      {
        if (!first)
          line.Append(',');
        line.Append(Field(field));
        first = false;
      }
      return line.ToString();
    }

    /// <summary>Every row as a line, each with its line ending.</summary>
    public static string Document(IEnumerable<IEnumerable<string>> rows)
    {
      var text = new StringBuilder();
      foreach (IEnumerable<string> row in rows)
        text.Append(Line(row)).Append(NewLine);
      return text.ToString();
    }
  }
}
