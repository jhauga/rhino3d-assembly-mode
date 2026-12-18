using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Eto.Forms;
using Rhino;

namespace AssemblyMode.Views
{
  /// <summary>
  /// Every command the panel starts goes through here as a macro: the same text a
  /// person could type on the command line or put on a toolbar button. The panel
  /// never changes the assembly itself, so everything it does is a command with its
  /// own undo step.
  ///
  /// A macro is run with a leading "!", which cancels a command that is waiting for
  /// input before the macro starts. RunScript does not return while the command it
  /// started waits for a pick, so a control posts its macro and returns first.
  /// </summary>
  internal static class PanelMacro
  {
    /// <summary>What stands for a mate's name where a macro is shown as a pattern.</summary>
    public const string AnyMate = "<mate>";

    /// <summary>What stands for a component's id where a macro is shown as a pattern.</summary>
    public const string AnyComponent = "<id>";

    /// <summary>The last macro the panel ran, without the leading "!".</summary>
    public static string Last { get; private set; } = string.Empty;

    /// <summary>How many macros the panel has run in this session.</summary>
    public static int Count { get; private set; }

    /// <summary>Runs a macro now. Returns when its command has ended.</summary>
    public static void Run(string macro)
    {
      if (string.IsNullOrWhiteSpace(macro))
        return;
      Last = macro;
      Count++;
      RhinoApp.RunScript("! " + macro, true);
    }

    /// <summary>
    /// Runs a macro once the handler that calls this has returned, then calls
    /// <paramref name="after"/>.
    /// </summary>
    public static void Post(string macro, Action after = null)
    {
      if (string.IsNullOrWhiteSpace(macro))
        return;
      Application.Instance.AsyncInvoke(() =>
      {
        // This runs from Rhino's own message loop, where nothing may be thrown.
        try
        {
          Run(macro);
          if (after != null)
            after();
        }
        catch (Exception ex)
        {
          RhinoApp.WriteLine("Assembly Mode: " + ex.Message);
        }
      });
    }

    // ---- The macros ---------------------------------------------------------------

    /// <summary>A command as it is typed: the toolbar buttons use this.</summary>
    public static string Typed(string command) => "_" + command;

    public static string Mode(bool on)
      => "_-AssemblyMode _Mode=" + (on ? "_On" : "_Off") + " _Panel=_Keep _Enter";

    public static string AutoSolve(bool on)
      => "_-AsmOptions _AutoSolve=" + (on ? "_On" : "_Off") + " _Enter";

    /// <summary>Changes a mate. A null value or alignment is left as it is.</summary>
    public static string EditMate(string name, double? value, string align)
    {
      var macro = new StringBuilder("_-AsmEditMate " + Quote(name));
      if (value.HasValue)
        macro.Append(" _Value=" + Number(value.Value));
      if (!string.IsNullOrEmpty(align))
        macro.Append(" _Align=_" + align);
      macro.Append(" _Enter");
      return macro.ToString();
    }

    /// <summary>Starts changing a mate and leaves its options on the command line.</summary>
    public static string EditMatePrompt(string name) => "_-AsmEditMate " + Quote(name);

    public static string Flip(string name) => "_-AsmEditMate " + Quote(name) + " _Flip=_Yes _Enter";

    /// <summary>Suppresses mates or brings them back. The state is On, Off or Toggle.</summary>
    public static string Suppress(IEnumerable<string> names, string state)
      => "_-AsmSuppress " + Quoted(names) + " _State=_" + state + " _Enter";

    public static string DeleteMates(IEnumerable<string> names)
      => "_-AsmDeleteMate " + Quoted(names) + " _Enter";

    public static string Ground(IEnumerable<string> componentIds, bool grounded)
      => Select(componentIds) + " _-AsmGround _State=" + (grounded ? "_On" : "_Off") + " _Enter";

    public static string Remove(IEnumerable<string> componentIds)
      => Select(componentIds) + " _AsmRemove";

    public static string ZoomTo(IEnumerable<string> componentIds)
      => Select(componentIds) + " _Zoom _Selected";

    /// <summary>Selects exactly these objects, which the command after it then takes.</summary>
    static string Select(IEnumerable<string> ids)
      => "_SelNone _SelID " + string.Join(" ", ids) + " _Enter";

    static string Quoted(IEnumerable<string> names)
    {
      var quoted = new List<string>();
      foreach (string name in names)
        quoted.Add(Quote(name));
      return string.Join(" ", quoted);
    }

    static string Quote(string name) => "\"" + name + "\"";

    /// <summary>A number as the command line reads it, whatever the system's decimal sign is.</summary>
    public static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
  }
}
