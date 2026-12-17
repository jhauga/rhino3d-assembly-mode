using System;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace AssemblyMode.Core.Runtime
{
  /// <summary>
  /// Keeps the mates solved after Rhino's own tools move a component. A component
  /// moved by Move, Rotate, the gumball or a script is noted; once Rhino is idle
  /// again the assembly is solved with the moved components leading, in an undo step
  /// of its own named "Assembly Mode solve". A move made by an undo or a redo is
  /// never solved again, so the plug-in does not fight the user's undo.
  /// </summary>
  internal static class AutoSolveWatcher
  {
    static bool _started;
    static bool _inUndoRedo;

    public static void Start()
    {
      if (_started)
        return;
      _started = true;
      RhinoDoc.BeforeTransformObjects += OnBeforeTransform;
      RhinoDoc.ReplaceRhinoObject += OnReplace;
      Command.UndoRedo += OnUndoRedo;
      Command.EndCommand += OnEndCommand;
    }

    static string Key(uint serial) => "solve:" + serial.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The state of a document that is watched right now, or null.</summary>
    static AssemblyDoc Watched(RhinoDoc doc)
    {
      if (doc == null || _inUndoRedo)
        return null;
      AssemblyDoc state = AssemblyDoc.Peek(doc.RuntimeSerialNumber);
      if (state == null || !state.Model.ModeOn || state.Writing)
        return null;
      return state;
    }

    static void OnBeforeTransform(object sender, RhinoTransformObjectsEventArgs e)
    {
      if (e.ObjectsWillBeCopied || e.Objects == null)
        return;
      foreach (RhinoObject obj in e.Objects)
        Note(obj);
    }

    static void OnReplace(object sender, RhinoReplaceObjectEventArgs e)
      => Note(e.NewRhinoObject ?? e.OldRhinoObject);

    static void Note(RhinoObject obj)
    {
      if (obj == null || !ComponentTable.IsComponent(obj))
        return;
      RhinoDoc doc = obj.Document;
      AssemblyDoc state = Watched(doc);
      if (state == null)
        return;

      state.Dirty.Add(obj.Id);
      uint serial = doc.RuntimeSerialNumber;
      IdleQueue.Post(Key(serial), () => Run(serial));
    }

    static void OnUndoRedo(object sender, UndoRedoEventArgs e)
    {
      if (e.IsBeginUndo || e.IsBeginRedo)
      {
        _inUndoRedo = true;
      }
      else if (e.IsEndUndo || e.IsEndRedo)
      {
        _inUndoRedo = false;
        // Whatever the undo or the redo moved is where the user wants it.
        RhinoDoc doc = RhinoDoc.ActiveDoc;
        if (doc != null)
          Forget(doc.RuntimeSerialNumber);
      }
    }

    static void OnEndCommand(object sender, CommandEventArgs e)
    {
      // A command of this plug-in has solved what it changed already.
      AssemblyModePlugin plugin = AssemblyModePlugin.Instance;
      if (plugin != null && string.Equals(e.CommandPluginName, plugin.Name, StringComparison.OrdinalIgnoreCase))
        Forget(e.DocumentRuntimeSerialNumber);
    }

    static void Forget(uint serial)
    {
      AssemblyDoc state = AssemblyDoc.Peek(serial);
      if (state != null)
        state.Dirty.Clear();
      IdleQueue.Cancel(Key(serial));
    }

    static void Run(uint serial)
    {
      RhinoDoc doc = RhinoDoc.FromRuntimeSerialNumber(serial);
      if (doc != null)
        AssemblyService.Settle(doc);
    }

    /// <summary>True when a solve is waiting for the document.</summary>
    public static bool Pending(RhinoDoc doc)
    {
      AssemblyDoc state = doc == null ? null : AssemblyDoc.Peek(doc.RuntimeSerialNumber);
      return state != null && state.Dirty.Count > 0;
    }

    /// <summary>Takes the waiting solve off the idle queue, for a caller that runs it at once.</summary>
    public static void Claim(RhinoDoc doc)
    {
      if (doc != null)
        IdleQueue.Cancel(Key(doc.RuntimeSerialNumber));
    }
  }
}
