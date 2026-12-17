using System;
using System.Collections.Generic;
using System.Globalization;

namespace AssemblyMode.Core.Model
{
  /// <summary>
  /// Names for new mates: the type's word and a number, counting up per type
  /// (Coincident1, Coincident2, Distance1). Names are compared without regard to case.
  /// </summary>
  public static class MateNames
  {
    public static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;

    /// <summary>
    /// The next name for a mate of <paramref name="type"/>: one more than the highest
    /// number that type already uses among <paramref name="existing"/>, so a new mate
    /// never takes the name of one that is still there.
    /// </summary>
    public static string Next(MateType type, IEnumerable<string> existing)
    {
      string prefix = type.ToString();
      int highest = 0;
      if (existing != null)
      {
        foreach (string name in existing)
        {
          int number;
          if (TryNumber(name, prefix, out number) && number > highest)
            highest = number;
        }
      }
      return prefix + (highest + 1).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>True when <paramref name="name"/> is free among <paramref name="existing"/>.</summary>
    public static bool IsFree(string name, IEnumerable<string> existing)
    {
      if (string.IsNullOrWhiteSpace(name))
        return false;
      if (existing == null)
        return true;
      foreach (string other in existing)
      {
        if (Comparer.Equals(other, name))
          return false;
      }
      return true;
    }

    /// <summary>
    /// True when a name can be typed in a macro as one word between quotes: letters,
    /// digits, spaces, dashes, dots and underscores, and not blank.
    /// </summary>
    public static bool IsValid(string name)
    {
      if (string.IsNullOrWhiteSpace(name) || name != name.Trim())
        return false;
      foreach (char c in name)
      {
        bool allowed = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')
                    || c == ' ' || c == '-' || c == '.' || c == '_';
        if (!allowed)
          return false;
      }
      return true;
    }

    static bool TryNumber(string name, string prefix, out int number)
    {
      number = 0;
      if (name == null || name.Length <= prefix.Length)
        return false;
      if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        return false;

      string digits = name.Substring(prefix.Length);
      foreach (char c in digits)
      {
        if (c < '0' || c > '9')
          return false;
      }
      return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }
  }
}
