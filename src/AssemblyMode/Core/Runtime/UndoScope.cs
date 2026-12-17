using System;
using Rhino;

namespace AssemblyMode.Core.Runtime
{
  /// <summary>
  /// Puts every change of one action into one undo step.
  /// <code>
  /// using (UndoScope.Begin(doc, "Assembly Mode solve"))
  /// {
  ///   // every change of one action
  /// }
  /// </code>
  /// Inside a running command Rhino already records one undo step for the whole command,
  /// so the scope adds nothing. Anywhere else (an Idle handler, a call from a script) it
  /// opens a record and closes it on Dispose.
  /// </summary>
  public sealed class UndoScope : IDisposable
  {
    RhinoDoc _doc;
    uint _serial;

    UndoScope(RhinoDoc doc, uint serial)
    {
      _doc = doc;
      _serial = serial;
    }

    /// <summary>True when the changes join a record that was already open (a command, or an outer scope).</summary>
    public bool Nested => _serial == 0;

    public static UndoScope Begin(RhinoDoc doc, string name)
    {
      if (doc == null)
        return new UndoScope(null, 0);

      // A command (or an outer scope) is recording: its record takes these changes too.
      // Undo switched off: there is nothing to record into.
      if (doc.UndoRecordingIsActive || !doc.UndoRecordingEnabled)
        return new UndoScope(doc, 0);

      uint opened = doc.BeginUndoRecord(name ?? "Assembly Mode");
      // Rhino has been seen returning 0 while opening a record anyway; the record then
      // shows as the current one and must still be closed.
      if (opened == 0 && doc.UndoRecordingIsActive)
        opened = doc.CurrentUndoRecordSerialNumber;
      return new UndoScope(doc, opened);
    }

    public void Dispose()
    {
      if (_doc != null && _serial != 0)
        _doc.EndUndoRecord(_serial);
      _serial = 0;
      _doc = null;
    }
  }
}
