using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using AssemblyMode.Core.Model;

namespace AssemblyMode.Core.Runtime
{
  /// <summary>One mate in a report.</summary>
  internal sealed class MateReport
  {
    public string Name;
    public MateType Type;
    public MateStatus Status;
    public double Residual;
    public string A;
    public string B;
    public double Value;
    public Align Align;

    /// <summary>The component each reference is on, or an empty id for the world.</summary>
    public Guid ComponentA;
    public Guid ComponentB;

    /// <summary>The name of the component each reference is on, or World.</summary>
    public string OwnerA;
    public string OwnerB;

    /// <summary>True when the alignment changes what the mate asks for.</summary>
    public bool UsesAlign;

    /// <summary>True when the type takes a value the user can edit.</summary>
    public bool HasValue;
  }

  /// <summary>One component in a report.</summary>
  internal sealed class ComponentReport
  {
    public string Name;
    public Guid Id;
    public string Definition;
    public bool Grounded;
    public bool Rigid;

    /// <summary>The movements the component has left, or null when they were not counted.</summary>
    public int? Freedom;

    /// <summary>The words the tree shows: Grounded, Fixed by mates, 2 free, Not rigid.</summary>
    public string Status
    {
      get
      {
        if (!Rigid) return "Not rigid";
        if (Grounded) return "Grounded";
        if (!Freedom.HasValue) return "Unknown";
        return Freedom.Value == 0 ? "Fixed by mates" : Freedom.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + " free";
      }
    }
  }

  /// <summary>What a solve or a check found: a status, each mate and each component.</summary>
  internal sealed class SolveReport
  {
    public string Status = "Solved";
    public int Iterations;
    public double MaxResidual;
    public double Milliseconds;
    public int? Freedom;
    public string Message = string.Empty;
    public readonly List<MateReport> Mates = new List<MateReport>();
    public readonly List<ComponentReport> Components = new List<ComponentReport>();

    /// <summary>The names of the components the solve moved.</summary>
    public readonly List<string> Moved = new List<string>();

    public bool Solved => Status == "Solved";

    public MateReport Mate(string name)
    {
      foreach (MateReport mate in Mates)
      {
        if (MateNames.Comparer.Equals(mate.Name, name))
          return mate;
      }
      return null;
    }

    /// <summary>The names of the mates with a status.</summary>
    public List<string> NamesWith(MateStatus status)
    {
      var names = new List<string>();
      foreach (MateReport mate in Mates)
      {
        if (mate.Status == status)
          names.Add(mate.Name);
      }
      return names;
    }

    public string ToJson()
    {
      using (var stream = new MemoryStream())
      {
        using (var writer = new Utf8JsonWriter(stream))
        {
          writer.WriteStartObject();
          writer.WriteString("status", Status);
          writer.WriteNumber("iterations", Iterations);
          writer.WriteNumber("maxResidual", Finite(MaxResidual));
          writer.WriteNumber("milliseconds", Finite(Milliseconds));
          if (Freedom.HasValue)
            writer.WriteNumber("freedom", Freedom.Value);
          else
            writer.WriteNull("freedom");

          writer.WriteStartArray("mates");
          foreach (MateReport mate in Mates)
          {
            writer.WriteStartObject();
            writer.WriteString("name", mate.Name);
            writer.WriteString("type", mate.Type.ToString());
            writer.WriteString("status", mate.Status.ToString());
            writer.WriteNumber("residual", Finite(mate.Residual));
            writer.WriteString("a", mate.A ?? string.Empty);
            writer.WriteString("b", mate.B ?? string.Empty);
            writer.WriteNumber("value", Finite(mate.Value));
            writer.WriteString("align", mate.Align.ToString());
            writer.WriteEndObject();
          }
          writer.WriteEndArray();

          writer.WriteStartArray("components");
          foreach (ComponentReport component in Components)
          {
            writer.WriteStartObject();
            writer.WriteString("name", component.Name);
            writer.WriteString("id", component.Id.ToString("D"));
            writer.WriteString("definition", component.Definition ?? string.Empty);
            writer.WriteBoolean("grounded", component.Grounded);
            writer.WriteBoolean("rigid", component.Rigid);
            if (component.Freedom.HasValue)
              writer.WriteNumber("freedom", component.Freedom.Value);
            else
              writer.WriteNull("freedom");
            writer.WriteString("status", component.Status);
            writer.WriteEndObject();
          }
          writer.WriteEndArray();

          writer.WriteStartArray("moved");
          foreach (string name in Moved)
            writer.WriteStringValue(name);
          writer.WriteEndArray();

          writer.WriteString("message", Message ?? string.Empty);
          writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
      }
    }

    /// <summary>
    /// The freedom alone, as JSON: total, and components with name, id, grounded,
    /// rigid, freedom and status.
    /// </summary>
    public string FreedomJson(bool exploded)
    {
      using (var stream = new MemoryStream())
      {
        using (var writer = new Utf8JsonWriter(stream))
        {
          writer.WriteStartObject();
          if (Freedom.HasValue)
            writer.WriteNumber("total", Freedom.Value);
          else
            writer.WriteNull("total");
          writer.WriteBoolean("exploded", exploded);
          writer.WriteStartArray("components");
          foreach (ComponentReport component in Components)
          {
            writer.WriteStartObject();
            writer.WriteString("name", component.Name);
            writer.WriteString("id", component.Id.ToString("D"));
            writer.WriteBoolean("grounded", component.Grounded);
            writer.WriteBoolean("rigid", component.Rigid);
            if (component.Freedom.HasValue)
              writer.WriteNumber("freedom", component.Freedom.Value);
            else
              writer.WriteNull("freedom");
            writer.WriteString("status", component.Status);
            writer.WriteEndObject();
          }
          writer.WriteEndArray();
          writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
      }
    }

    static double Finite(double value) => double.IsNaN(value) || double.IsInfinity(value) ? 0.0 : value;
  }
}
