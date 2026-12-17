using System;
using System.Collections.Generic;
using AssemblyMode.Core.Model;
using Rhino;

namespace AssemblyMode.Core.Runtime
{
  /// <summary>
  /// What the plug-in keeps for one open document: the assembly model, the flattened
  /// block geometry and the report of the last solve. Kept per document by the
  /// document's runtime serial number.
  /// </summary>
  internal sealed class AssemblyDoc
  {
    static readonly Dictionary<uint, AssemblyDoc> Open = new Dictionary<uint, AssemblyDoc>();

    AssemblyDoc(uint serial)
    {
      Serial = serial;
      Model = new AssemblyModel();
      Cache = new DefinitionCache();
    }

    /// <summary>The state of a document, made on first use.</summary>
    public static AssemblyDoc For(RhinoDoc doc)
    {
      if (doc == null) throw new ArgumentNullException(nameof(doc));
      return For(doc.RuntimeSerialNumber);
    }

    public static AssemblyDoc For(uint serial)
    {
      AssemblyDoc state;
      if (!Open.TryGetValue(serial, out state))
      {
        state = new AssemblyDoc(serial);
        Open[serial] = state;
      }
      return state;
    }

    /// <summary>The state of a document when there is one already, or null.</summary>
    public static AssemblyDoc Peek(uint serial)
    {
      AssemblyDoc state;
      return Open.TryGetValue(serial, out state) ? state : null;
    }

    public static void Remove(uint serial) => Open.Remove(serial);

    /// <summary>True when any open document has something to save.</summary>
    public static bool AnyContent()
    {
      foreach (AssemblyDoc state in Open.Values)
      {
        if (state.HasContent)
          return true;
      }
      return false;
    }

    public uint Serial { get; }

    public AssemblyModel Model { get; set; }

    /// <summary>
    /// Stored model text this version could not read, such as a newer schema. It is
    /// kept exactly as it was read and written back untouched, so a file saved here is
    /// not robbed of what a newer version put in it.
    /// </summary>
    public string UnreadText { get; set; }

    public DefinitionCache Cache { get; }

    /// <summary>The report of the last solve or check, or null when the model changed since.</summary>
    public SolveReport LastReport { get; set; }

    /// <summary>The components Rhino's own tools moved since the last solve. They lead the next one.</summary>
    public HashSet<Guid> Dirty { get; } = new HashSet<Guid>();

    /// <summary>True while the plug-in itself is moving components, so that its own moves are not mistaken for the user's.</summary>
    public bool Writing { get; set; }

    public bool HasContent => UnreadText != null || Model.HasContent;

    /// <summary>The text to store with the document.</summary>
    public string ToStoredText() => UnreadText ?? ModelJson.Write(Model);

    /// <summary>Raised whenever the assembly would look different in the panel's tree.</summary>
    public event Action<AssemblyDoc> Changed;

    public void RaiseChanged()
    {
      Action<AssemblyDoc> handler = Changed;
      if (handler != null)
        handler(this);
    }
  }
}
