using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AssemblyMode.Core.Model;
using AssemblyMode.Core.Runtime;
using Rhino;

namespace AssemblyMode
{
  /// <summary>
  /// The scripting surface returned by PlugIn.GetPlugInObject. Reachable from a script
  /// as RhinoApp.GetPlugInObject("AssemblyMode") and from other plug-ins through
  /// Rhino.PlugIns.PlugIn.Find(id).GetPlugInObject(). Every member works on the
  /// active document. It never prompts and never opens a window; a call that fails
  /// returns false or an empty string and leaves the reason in LastMessage.
  /// </summary>
  [ComVisible(true)]
  public class AssemblyModeScriptObject
  {
    static string _lastMessage = string.Empty;

    /// <summary>The plug-in's version, for example 1.0.0-alpha.0.0.0.</summary>
    public string Version => AssemblyModePlugin.VersionText;

    /// <summary>What the last call had to say: the reason it failed, or what it did.</summary>
    public string LastMessage => _lastMessage;

    static RhinoDoc Doc => RhinoDoc.ActiveDoc;

    static bool Fail(string message)
    {
      _lastMessage = message ?? string.Empty;
      return false;
    }

    /// <summary>Turns assembly mode on or off for the document. Returns true when the mode is then as asked.</summary>
    public bool Mode(bool on)
    {
      RhinoDoc doc = Doc;
      if (doc == null)
        return Fail("There is no document.");
      AssemblyService.SetMode(doc, on);
      _lastMessage = on ? "Assembly mode is on." : "Assembly mode is off.";
      return AssemblyDoc.For(doc).Model.ModeOn == on;
    }

    /// <summary>True when assembly mode is on for the document.</summary>
    public bool IsModeOn => Doc != null && AssemblyDoc.For(Doc).Model.ModeOn;

    /// <summary>
    /// Makes a component from objects given by their ids, separated by commas. Loose
    /// objects become one new block named <paramref name="name"/>; block instances
    /// given with an empty name are marked as components as they are. Returns the new
    /// component's id, or an empty string.
    /// </summary>
    public string MakeComponent(string objectIdsCsv, string name)
    {
      RhinoDoc doc = Doc;
      if (doc == null)
      {
        Fail("There is no document.");
        return string.Empty;
      }

      var ids = new List<Guid>();
      foreach (string part in (objectIdsCsv ?? string.Empty).Split(','))
      {
        Guid id;
        if (Guid.TryParse(part.Trim(), out id))
          ids.Add(id);
      }

      AssemblyService.SetMode(doc, true);
      List<Guid> made;
      string message;
      bool ok = AssemblyService.MakeComponent(doc, ids, name, out made, out message);
      _lastMessage = message ?? string.Empty;
      return ok && made.Count > 0 ? made[0].ToString("D") : string.Empty;
    }

    /// <summary>Grounds or frees a component, given by its id or its name.</summary>
    public bool Ground(string componentId, bool grounded)
    {
      RhinoDoc doc = Doc;
      if (doc == null)
        return Fail("There is no document.");
      ComponentInfo component = ComponentTable.FindByIdOrName(doc, componentId);
      if (component == null)
        return Fail("There is no component " + componentId + ".");
      string message;
      bool ok = AssemblyService.Ground(doc, component.Id, grounded, out message);
      _lastMessage = message ?? string.Empty;
      return ok;
    }

    /// <summary>
    /// Adds a mate and solves. <paramref name="type"/> is a mate type, or Auto to take
    /// the mate the pair suggests. <paramref name="a"/> and <paramref name="b"/> are
    /// component ids or names, or world. A reference is face:N, edge:N, vertex:N,
    /// origin, xy, yz, zx, x, y, z, or point:X,Y,Z for the nearest entity to that
    /// point of the world (face:X,Y,Z, edge:X,Y,Z and vertex:X,Y,Z for the nearest of
    /// one kind). <paramref name="align"/> is Aligned, AntiAligned, Closest, or empty
    /// for the type's default. Returns the mate's name, or an empty string.
    /// </summary>
    public string AddMate(string type, string a, string refA, string b, string refB, double value, string align)
    {
      RhinoDoc doc = Doc;
      if (doc == null)
      {
        Fail("There is no document.");
        return string.Empty;
      }
      AssemblyDoc state = AssemblyDoc.For(doc);

      MateType? mateType = null;
      if (!string.IsNullOrWhiteSpace(type) && !string.Equals(type.Trim(), "Auto", StringComparison.OrdinalIgnoreCase))
      {
        MateType parsed;
        if (!Enum.TryParse(type.Trim(), true, out parsed) || !Enum.IsDefined(typeof(MateType), parsed))
        {
          Fail("There is no mate type " + type + ".");
          return string.Empty;
        }
        mateType = parsed;
      }

      AlignChoice? choice = null;
      if (!string.IsNullOrWhiteSpace(align))
      {
        AlignChoice parsed;
        if (!Enum.TryParse(align.Trim(), true, out parsed) || !Enum.IsDefined(typeof(AlignChoice), parsed))
        {
          Fail("The alignment is Aligned, AntiAligned or Closest, not " + align + ".");
          return string.Empty;
        }
        choice = parsed;
      }

      AssemblyService.SetMode(doc, true);

      GeomRef first, second;
      string message;
      if (!Reference(doc, state, a, refA, mateType, out first, out message)
          || !Reference(doc, state, b, refB, mateType, out second, out message))
      {
        Fail(message);
        return string.Empty;
      }

      string name;
      bool ok = AssemblyService.AddMate(doc, mateType, first, second, value, choice, out name, out message);
      _lastMessage = message ?? string.Empty;
      return ok ? name : string.Empty;
    }

    static bool Reference(RhinoDoc doc, AssemblyDoc state, string owner, string text, MateType? type, out GeomRef reference, out string message)
    {
      reference = null;
      ComponentInfo component = null;
      if (!string.Equals((owner ?? string.Empty).Trim(), "world", StringComparison.OrdinalIgnoreCase))
      {
        component = ComponentTable.FindByIdOrName(doc, owner);
        if (component == null)
        {
          message = "There is no component " + owner + ".";
          return false;
        }
      }
      // A lock takes the components whole, whatever was written for the reference.
      string spec = type == MateType.Lock ? "body" : text;
      return ReferenceResolver.TryParse(doc, state, component, spec, out reference, out message);
    }

    /// <summary>
    /// Changes a mate's value, and its alignment when <paramref name="align"/> is
    /// Aligned or AntiAligned (empty leaves it). Returns false when the other mates
    /// do not allow the change; nothing moves then.
    /// </summary>
    public bool EditMate(string name, double value, string align)
    {
      RhinoDoc doc = Doc;
      if (doc == null)
        return Fail("There is no document.");

      Align? settled = null;
      if (!string.IsNullOrWhiteSpace(align))
      {
        Align parsed;
        if (!Enum.TryParse(align.Trim(), true, out parsed) || !Enum.IsDefined(typeof(Align), parsed))
          return Fail("The alignment is Aligned or AntiAligned, not " + align + ".");
        settled = parsed;
      }

      string message;
      bool ok = AssemblyService.EditMate(doc, name, value, settled, false, out message);
      _lastMessage = message ?? string.Empty;
      return ok;
    }

    /// <summary>Suppresses a mate or brings it back.</summary>
    public bool Suppress(string name, bool suppressed)
    {
      RhinoDoc doc = Doc;
      if (doc == null)
        return Fail("There is no document.");
      string message;
      bool ok = AssemblyService.Suppress(doc, name, suppressed, out message);
      _lastMessage = message ?? string.Empty;
      return ok;
    }

    /// <summary>Deletes a mate.</summary>
    public bool DeleteMate(string name)
    {
      RhinoDoc doc = Doc;
      if (doc == null)
        return Fail("There is no document.");
      string message;
      bool ok = AssemblyService.DeleteMate(doc, name, out message);
      _lastMessage = message ?? string.Empty;
      return ok;
    }

    /// <summary>Solves the whole assembly. Returns true when every mate holds.</summary>
    public bool Solve()
    {
      RhinoDoc doc = Doc;
      if (doc == null)
        return Fail("There is no document.");
      SolveReport report = AssemblyService.Solve(doc);
      _lastMessage = report.Status;
      return report.Solved;
    }

    /// <summary>
    /// Solves at once for the components that Rhino's own tools moved, instead of
    /// waiting for Rhino to be idle. Returns true when every mate then holds.
    /// </summary>
    public bool Settle()
    {
      RhinoDoc doc = Doc;
      if (doc == null)
        return Fail("There is no document.");
      SolveReport report = AssemblyService.Settle(doc);
      _lastMessage = report.Status;
      return report.Solved;
    }

    /// <summary>
    /// The state of the assembly as JSON: status, iterations, maxResidual,
    /// milliseconds, freedom, mates (name, type, status, residual, a, b, value,
    /// align), components (name, id, definition, grounded, rigid, freedom, status),
    /// moved and message. It is the report of the last solve, or a fresh look at the
    /// assembly when something changed since.
    /// </summary>
    public string LastReport
    {
      get
      {
        RhinoDoc doc = Doc;
        return doc == null ? "{}" : AssemblyService.CurrentReport(doc).ToJson();
      }
    }

    // ---- Tools --------------------------------------------------------------------

    /// <summary>
    /// How each component can still move, as JSON: total (the free movements of the
    /// whole assembly), exploded, and components with name, id, grounded, rigid,
    /// freedom and status. While the assembly is exploded its mates are paused, so
    /// every free component counts all six of its movements.
    /// </summary>
    public string Dof()
    {
      RhinoDoc doc = Doc;
      if (doc == null)
        return "{}";
      SolveReport report = AssemblyService.Check(doc);
      return report.FreedomJson(AssemblyDoc.For(doc).Model.IsExploded);
    }

    /// <summary>
    /// The components that share space, as JSON: components, checked (the pairs
    /// close enough to compare), skipped (objects that are not closed solids), pairs
    /// (a, b, idA, idB, volume) and touching (a, b, idA, idB: surfaces that meet with
    /// no overlap measured). Every component is compared; nothing is added to the model.
    /// </summary>
    public string Interference()
    {
      RhinoDoc doc = Doc;
      if (doc == null)
        return "{}";
      return Core.Runtime.Interference.Check(doc, AssemblyDoc.For(doc), null).ToJson();
    }

    /// <summary>
    /// The bill of materials as JSON: total (the number of components), and lines
    /// with item, part, quantity, description and source.
    /// </summary>
    public string Bom()
    {
      RhinoDoc doc = Doc;
      return doc == null ? "{}" : Core.Tools.BomBuilder.ToJson(AssemblyService.Bom(doc));
    }

    /// <summary>
    /// Spreads the components apart by a factor above 1; 2 doubles every component's
    /// distance from the assembly's center. The mates are paused until Collapse.
    /// </summary>
    public bool Explode(double factor)
    {
      RhinoDoc doc = Doc;
      if (doc == null)
        return Fail("There is no document.");
      AssemblyService.SetMode(doc, true);
      string message;
      bool ok = AssemblyService.Explode(doc, factor, out message);
      _lastMessage = message ?? string.Empty;
      return ok;
    }

    /// <summary>Brings an exploded assembly back together and solves its mates.</summary>
    public bool Collapse()
    {
      RhinoDoc doc = Doc;
      if (doc == null)
        return Fail("There is no document.");
      string message;
      bool ok = AssemblyService.Collapse(doc, out message);
      _lastMessage = message ?? string.Empty;
      return ok;
    }

    /// <summary>True while the assembly is exploded.</summary>
    public bool IsExploded => Doc != null && AssemblyDoc.For(Doc).Model.IsExploded;

    /// <summary>
    /// The panel as JSON, whether it is open or not: modeOn, summary, status,
    /// autoSolve, version, tree (the rows as the panel lists them, each with id,
    /// kind, text, name, status and children), toolbar (each button's id, group,
    /// label, command, tooltip and macro), controls (the other controls, each with
    /// the command it runs and its macro), icons (the pictures' colours and their
    /// contrast on a light and a dark panel), and panel: what the open panel's own
    /// controls show, or null while it is closed.
    /// </summary>
    public string PanelSnapshot()
    {
      RhinoDoc doc = Doc;
      return doc == null ? "{}" : Views.AssemblyModePanel.SnapshotJson(doc);
    }

    /// <summary>The model as it is stored with the document, as JSON.</summary>
    public string ModelJson
    {
      get
      {
        RhinoDoc doc = Doc;
        return doc == null ? "{}" : AssemblyDoc.For(doc).ToStoredText();
      }
    }
  }
}
