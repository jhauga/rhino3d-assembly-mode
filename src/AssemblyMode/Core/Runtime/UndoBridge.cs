using AssemblyMode.Core.Model;
using Rhino;
using Rhino.Commands;

namespace AssemblyMode.Core.Runtime
{
  /// <summary>
  /// Makes changes to the assembly model part of Rhino's undo. The model is not a
  /// document object, so Rhino cannot undo it by itself: before a change, the model's
  /// text goes into the current undo record as a custom event. On undo the handler
  /// puts that text back, and first registers the text it is about to replace, which
  /// is what makes redo work.
  /// </summary>
  internal static class UndoBridge
  {
    const string Description = "Assembly Mode";

    /// <summary>
    /// Call before changing the model, inside a command or an <see cref="UndoScope"/>.
    /// Outside of any undo record there is nothing to record into and nothing happens.
    /// </summary>
    public static void Record(RhinoDoc doc, AssemblyDoc state)
    {
      if (doc == null || state == null || !doc.UndoRecordingIsActive)
        return;
      doc.AddCustomUndoEvent(Description, OnUndoOrRedo, ModelJson.Write(state.Model));
    }

    static void OnUndoOrRedo(object sender, CustomUndoEventArgs e)
    {
      var text = e.Tag as string;
      if (e.Document == null || text == null)
        return;

      AssemblyDoc state = AssemblyDoc.For(e.Document);
      e.Document.AddCustomUndoEvent(Description, OnUndoOrRedo, ModelJson.Write(state.Model));

      ModelReadResult read = ModelJson.Read(text);
      if (read.Ok)
        state.Model = read.Model;

      // The objects of the same record may not be back yet, so nothing here reads
      // them: whoever listens looks at the document when Rhino is idle again.
      state.LastReport = null;
      state.RaiseChanged();
    }
  }
}
