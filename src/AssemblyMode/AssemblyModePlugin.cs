using System;
using System.IO;
using System.Reflection;
using AssemblyMode.Core.Model;
using AssemblyMode.Core.Runtime;
using Rhino;
using Rhino.Collections;
using Rhino.DocObjects;
using Rhino.DocObjects.Tables;
using Rhino.FileIO;
using Rhino.PlugIns;
using Rhino.UI;

namespace AssemblyMode
{
  /// <summary>
  /// The Assembly Mode plug-in. Registers the Assembly Mode panel when Rhino loads it,
  /// exposes the scripting object other plug-ins and scripts call, and saves each
  /// document's assembly inside the .3dm.
  /// </summary>
  public class AssemblyModePlugin : PlugIn
  {
    const string IconResource = "AssemblyMode.Resources.AssemblyMode.ico";
    const int ArchiveVersion = 1;
    const string ArchiveName = "AssemblyMode";
    const string ModelEntry = "Model";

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

        RhinoDoc.CloseDocument += OnCloseDocument;
        RhinoDoc.InstanceDefinitionTableEvent += OnDefinitionChanged;
        RhinoDoc.AddRhinoObject += OnObjectChanged;
        RhinoDoc.DeleteRhinoObject += OnObjectChanged;
        RhinoDoc.UndeleteRhinoObject += OnObjectChanged;
        RhinoDoc.ReplaceRhinoObject += OnObjectReplaced;
        RhinoDoc.ModifyObjectAttributes += OnAttributesChanged;
        AutoSolveWatcher.Start();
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

    // ---- Document events --------------------------------------------------------
    //
    // Each handler does nothing for a document that has no assembly state, or whose
    // mode is off, and nothing while the plug-in itself is moving components.

    static void OnCloseDocument(object sender, DocumentEventArgs e)
      => AssemblyDoc.Remove(e.DocumentSerialNumber);

    static void OnDefinitionChanged(object sender, InstanceDefinitionTableEventArgs e)
    {
      AssemblyDoc state = Watched(e.Document);
      if (state == null)
        return;
      // A block changed: its flattened geometry is stale, and so is anything read from it.
      state.Cache.Clear();
      Stale(state);
    }

    static void OnObjectChanged(object sender, RhinoObjectEventArgs e)
    {
      if (e.TheObject is InstanceObject)
        Stale(Watched(e.TheObject.Document));
    }

    static void OnObjectReplaced(object sender, RhinoReplaceObjectEventArgs e)
    {
      if (e.NewRhinoObject is InstanceObject || e.OldRhinoObject is InstanceObject)
        Stale(Watched(e.Document));
    }

    static void OnAttributesChanged(object sender, RhinoModifyObjectAttributesEventArgs e)
    {
      if (e.RhinoObject is InstanceObject)
        Stale(Watched(e.Document));
    }

    static AssemblyDoc Watched(RhinoDoc doc)
    {
      if (doc == null)
        return null;
      AssemblyDoc state = AssemblyDoc.Peek(doc.RuntimeSerialNumber);
      return state == null || !state.Model.ModeOn || state.Writing ? null : state;
    }

    /// <summary>The last report no longer describes the document; whoever shows it should look again.</summary>
    static void Stale(AssemblyDoc state)
    {
      if (state == null)
        return;
      state.LastReport = null;
      state.RaiseChanged();
    }

    // ---- Document persistence ---------------------------------------------------

    protected override bool ShouldCallWriteDocument(FileWriteOptions options)
      => !options.WriteGeometryOnly && !options.WriteSelectedObjectsOnly && AssemblyDoc.AnyContent();

    protected override void WriteDocument(RhinoDoc doc, BinaryArchiveWriter archive, FileWriteOptions options)
    {
      AssemblyDoc state = AssemblyDoc.Peek(doc.RuntimeSerialNumber);
      var dictionary = new ArchivableDictionary(ArchiveVersion, ArchiveName);
      dictionary.Set(ModelEntry, state != null && state.HasContent ? state.ToStoredText() : string.Empty);
      archive.WriteDictionary(dictionary);
    }

    protected override void ReadDocument(RhinoDoc doc, BinaryArchiveReader archive, FileReadOptions options)
    {
      ArchivableDictionary dictionary = archive.ReadDictionary();
      if (dictionary == null)
        return;

      // Importing a file into an open model must not replace that model's assembly.
      if (options.ImportMode || options.ImportReferenceMode)
        return;

      string text;
      if (!dictionary.TryGetString(ModelEntry, out text) || string.IsNullOrWhiteSpace(text))
        return;

      AssemblyDoc state = AssemblyDoc.For(doc);
      ModelReadResult read = ModelJson.Read(text);
      if (read.Ok)
      {
        state.Model = read.Model;
        state.UnreadText = null;
      }
      else
      {
        // Kept as it is and written back untouched, with the mode off.
        state.Model = new AssemblyModel();
        state.UnreadText = text;
        RhinoApp.WriteLine("Assembly Mode: the assembly saved in this model could not be read by this version. " + read.Message + " It is kept as it is, and assembly mode stays off.");
      }
      state.LastReport = null;
      state.RaiseChanged();
    }
  }
}
