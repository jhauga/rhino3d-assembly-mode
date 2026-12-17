using System.Runtime.InteropServices;

namespace AssemblyMode
{
  /// <summary>
  /// The scripting surface returned by PlugIn.GetPlugInObject. Reachable from a script
  /// as RhinoApp.GetPlugInObject("AssemblyMode") and from other plug-ins through
  /// Rhino.PlugIns.PlugIn.Find(id).GetPlugInObject(). It never prompts and never opens
  /// a window.
  /// </summary>
  [ComVisible(true)]
  public class AssemblyModeScriptObject
  {
    /// <summary>The plug-in's version, for example 1.0.0-alpha.0.0.0.</summary>
    public string Version => AssemblyModePlugin.VersionText;
  }
}
