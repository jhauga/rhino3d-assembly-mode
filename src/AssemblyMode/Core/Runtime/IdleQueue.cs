using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Commands;

namespace AssemblyMode.Core.Runtime
{
  /// <summary>
  /// Work to do once Rhino is idle and no command is running. Posting under a key
  /// that is already waiting replaces the earlier work, so a burst of events leads to
  /// one run.
  /// </summary>
  internal static class IdleQueue
  {
    static readonly Dictionary<string, Action> Waiting = new Dictionary<string, Action>();
    static readonly List<string> Order = new List<string>();
    static bool _listening;

    public static void Post(string key, Action work)
    {
      if (key == null || work == null)
        return;
      if (!Waiting.ContainsKey(key))
        Order.Add(key);
      Waiting[key] = work;
      if (!_listening)
      {
        RhinoApp.Idle += OnIdle;
        _listening = true;
      }
    }

    /// <summary>Drops work that has not run yet.</summary>
    public static void Cancel(string key)
    {
      if (key != null && Waiting.Remove(key))
        Order.Remove(key);
    }

    /// <summary>Runs the work waiting under a key now, when there is any. Returns whether there was.</summary>
    public static bool RunNow(string key)
    {
      Action work;
      if (key == null || !Waiting.TryGetValue(key, out work))
        return false;
      Cancel(key);
      work();
      return true;
    }

    static void OnIdle(object sender, EventArgs e)
    {
      // Work that changes the document must not start inside someone else's command.
      if (Command.InCommand())
        return;

      var keys = new List<string>(Order);
      foreach (string key in keys)
      {
        Action work;
        if (!Waiting.TryGetValue(key, out work))
          continue;
        Cancel(key);
        try
        {
          work();
        }
        catch (Exception ex)
        {
          RhinoApp.WriteLine("Assembly Mode: " + ex.Message);
        }
      }

      if (Waiting.Count == 0)
      {
        RhinoApp.Idle -= OnIdle;
        _listening = false;
      }
    }
  }
}
