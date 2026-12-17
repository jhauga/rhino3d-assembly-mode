using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AssemblyMode.Core.Math;

namespace AssemblyMode.Core.Model
{
  /// <summary>The settings saved with an assembly.</summary>
  public sealed class ModelSettings
  {
    /// <summary>The highlight colour a new assembly starts with.</summary>
    public const string DefaultHighlight = "#e8590c";

    /// <summary>Solve the mates again after one of Rhino's own commands moves a component.</summary>
    public bool AutoSolve { get; set; } = true;

    /// <summary>The colour of the entity under the cursor while picking, as #rrggbb.</summary>
    public string Highlight { get; set; } = DefaultHighlight;

    public bool IsDefault => AutoSolve && string.Equals(Highlight, DefaultHighlight, StringComparison.OrdinalIgnoreCase);

    public ModelSettings Clone() => new ModelSettings { AutoSolve = AutoSolve, Highlight = Highlight };

    /// <summary>Reads a colour written as #rrggbb or rrggbb.</summary>
    public static bool TryParseColor(string text, out int red, out int green, out int blue)
    {
      red = green = blue = 0;
      if (string.IsNullOrWhiteSpace(text))
        return false;
      string hex = text.Trim();
      if (hex.StartsWith("#", StringComparison.Ordinal))
        hex = hex.Substring(1);
      if (hex.Length != 6)
        return false;

      int value;
      if (!int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value))
        return false;
      red = (value >> 16) & 0xff;
      green = (value >> 8) & 0xff;
      blue = value & 0xff;
      return true;
    }

    /// <summary>A colour as #rrggbb, in lower case.</summary>
    public static string FormatColor(int red, int green, int blue)
      => "#" + Clamp(red).ToString("x2", CultureInfo.InvariantCulture)
             + Clamp(green).ToString("x2", CultureInfo.InvariantCulture)
             + Clamp(blue).ToString("x2", CultureInfo.InvariantCulture);

    static int Clamp(int channel) => channel < 0 ? 0 : (channel > 255 ? 255 : channel);
  }

  /// <summary>Where one component stood before the assembly was exploded.</summary>
  public sealed class CollapsedPose
  {
    public CollapsedPose(Guid component, Pose pose)
    {
      Component = component;
      Pose = pose;
    }

    public Guid Component { get; }

    public Pose Pose { get; }
  }

  /// <summary>
  /// The exploded state of an assembly: the factor it was exploded by and the
  /// placements to put back when it is collapsed.
  /// </summary>
  public sealed class ExplodedState
  {
    public ExplodedState(double factor, IEnumerable<CollapsedPose> poses)
    {
      Factor = factor;
      Poses = poses == null ? new List<CollapsedPose>() : poses.ToList();
    }

    public double Factor { get; }

    public List<CollapsedPose> Poses { get; }

    public bool TryGetPose(Guid component, out Pose pose)
    {
      foreach (CollapsedPose entry in Poses)
      {
        if (entry.Component == component)
        {
          pose = entry.Pose;
          return true;
        }
      }
      pose = Pose.Identity;
      return false;
    }

    public ExplodedState Clone() => new ExplodedState(Factor, Poses);
  }

  /// <summary>
  /// Everything of an assembly that the document does not already keep on its
  /// objects: the mates, the settings, the exploded state and whether the mode is on.
  /// Components are block instances in the document and are not listed here.
  /// </summary>
  public sealed class AssemblyModel
  {
    /// <summary>The schema number this version reads and writes.</summary>
    public const int CurrentSchema = 1;

    readonly List<Mate> _mates = new List<Mate>();

    /// <summary>Whether assembly mode is on for the document.</summary>
    public bool ModeOn { get; set; }

    public ModelSettings Settings { get; set; } = new ModelSettings();

    /// <summary>The mates, in the order they were made.</summary>
    public IReadOnlyList<Mate> Mates => _mates;

    /// <summary>The exploded state, or null while the assembly is collapsed.</summary>
    public ExplodedState Exploded { get; set; }

    public bool IsExploded => Exploded != null;

    /// <summary>True when there is something worth saving with the document.</summary>
    public bool HasContent => ModeOn || _mates.Count > 0 || Exploded != null || !Settings.IsDefault;

    public IEnumerable<string> MateNamesInUse => _mates.Select(m => m.Name);

    /// <summary>The next free name for a mate of <paramref name="type"/>.</summary>
    public string NextMateName(MateType type) => MateNames.Next(type, MateNamesInUse);

    /// <summary>The mate with this name, compared without regard to case, or null.</summary>
    public Mate FindMate(string name)
    {
      if (string.IsNullOrWhiteSpace(name))
        return null;
      string wanted = name.Trim();
      foreach (Mate mate in _mates)
      {
        if (MateNames.Comparer.Equals(mate.Name, wanted))
          return mate;
      }
      return null;
    }

    public Mate FindMate(Guid id)
    {
      foreach (Mate mate in _mates)
      {
        if (mate.Id == id)
          return mate;
      }
      return null;
    }

    /// <summary>Adds a mate. Its name and its id must not be in use.</summary>
    public void AddMate(Mate mate)
    {
      if (mate == null) throw new ArgumentNullException(nameof(mate));
      if (FindMate(mate.Name) != null)
        throw new ArgumentException("A mate named " + mate.Name + " already exists.", nameof(mate));
      if (FindMate(mate.Id) != null)
        throw new ArgumentException("A mate with this id already exists.", nameof(mate));
      _mates.Add(mate);
    }

    /// <summary>Removes the mate with this name. Returns false when there is none.</summary>
    public bool RemoveMate(string name)
    {
      Mate mate = FindMate(name);
      return mate != null && _mates.Remove(mate);
    }

    /// <summary>The mates that have a reference on the component.</summary>
    public List<Mate> MatesOf(Guid component) => _mates.Where(m => m.Involves(component)).ToList();

    /// <summary>Removes every mate that has a reference on the component and returns how many went.</summary>
    public int RemoveMatesOf(Guid component) => _mates.RemoveAll(m => m.Involves(component));

    /// <summary>A copy that shares nothing with this model.</summary>
    public AssemblyModel Clone()
    {
      var copy = new AssemblyModel
      {
        ModeOn = ModeOn,
        Settings = Settings.Clone(),
        Exploded = Exploded == null ? null : Exploded.Clone(),
      };
      foreach (Mate mate in _mates)
        copy._mates.Add(mate.Clone());
      return copy;
    }
  }
}
