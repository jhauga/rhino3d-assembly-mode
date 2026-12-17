using System;
using System.IO;
using System.Reflection;
using Rhino.PlugIns;
using Rhino.UI;

namespace AssemblyMode
{
  /// <summary>
  /// The Assembly Mode plug-in. Registers the Assembly Mode panel when Rhino loads it
  /// and exposes the scripting object other plug-ins and scripts call.
  /// </summary>
  public class AssemblyModePlugin : PlugIn
  {
    const string IconResource = "AssemblyMode.Resources.AssemblyMode.ico";

    public AssemblyModePlugin() { Instance = this; }

    public static AssemblyModePlugin Instance { get; private set; }

    // Load at startup so the panel is in the Panels menu before any command has run.
    public override PlugInLoadTime LoadTime => PlugInLoadTime.AtStartup;

    /// <summary>
    /// The plug-in's version as the project file states it, for example
    /// 1.0.0-alpha.0.0.0. The panel footer shows it.
    /// </summary>
    public static string VersionText
    {
      get
      {
        var assembly = typeof(AssemblyModePlugin).Assembly;
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
        if (informational != null && !string.IsNullOrEmpty(informational.InformationalVersion))
          return informational.InformationalVersion;
        var version = assembly.GetName().Version;
        return version == null ? string.Empty : version.ToString();
      }
    }

    protected override LoadReturnCode OnLoad(ref string errorMessage)
    {
      try
      {
        Panels.RegisterPanel(this, typeof(Views.AssemblyModePanel), Views.AssemblyModePanel.Caption,
                             LoadPanelIcon(), PanelType.PerDoc);
        return LoadReturnCode.Success;
      }
      catch (Exception ex)
      {
        errorMessage = ex.Message;
        return LoadReturnCode.ErrorShowDialog;
      }
    }

    /// <summary>
    /// The object scripts get from RhinoApp.GetPlugInObject("AssemblyMode") and other
    /// plug-ins get from PlugIn.GetPlugInObject.
    /// </summary>
    public override object GetPlugInObject() => new AssemblyModeScriptObject();

    static System.Drawing.Icon LoadPanelIcon()
    {
      var assembly = typeof(AssemblyModePlugin).Assembly;
      using (Stream stream = assembly.GetManifestResourceStream(IconResource))
      {
        return stream == null ? null : new System.Drawing.Icon(stream);
      }
    }
  }
}
