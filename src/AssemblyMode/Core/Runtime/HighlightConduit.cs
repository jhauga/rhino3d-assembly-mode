using System;
using System.Collections.Generic;
using System.Drawing;
using AssemblyMode.Core.Model;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;

namespace AssemblyMode.Core.Runtime
{
  /// <summary>
  /// Draws the two references of a mate in the viewport, each in its own colour, for
  /// as long as the mate is the one being looked at. One conduit serves the whole
  /// session; showing another mate replaces what it draws.
  /// </summary>
  internal sealed class HighlightConduit : DisplayConduit
  {
    static readonly HighlightConduit Instance = new HighlightConduit();
    static readonly Color SecondColour = Color.FromArgb(0, 140, 160);

    readonly List<KeyValuePair<PickHit, Color>> _hits = new List<KeyValuePair<PickHit, Color>>();
    BoundingBox _box = BoundingBox.Empty;

    /// <summary>The name of the mate being shown, or an empty string.</summary>
    public static string Showing { get; private set; } = string.Empty;

    /// <summary>
    /// Shows the references of a mate: the first in the highlight colour, the second
    /// in another. A reference to a frame or to a whole component has no single piece
    /// of geometry and is not drawn. Returns how many references are drawn.
    /// </summary>
    public static int ShowMate(RhinoDoc doc, string mateName)
    {
      Instance._hits.Clear();
      Instance._box = BoundingBox.Empty;
      Showing = string.Empty;

      AssemblyDoc state = AssemblyDoc.For(doc);
      Mate mate = state.Model.FindMate(mateName);
      if (mate != null)
      {
        Showing = mate.Name;
        Instance.Add(doc, state, mate.A, ReferencePicker.HighlightColour(state));
        Instance.Add(doc, state, mate.B, SecondColour);
      }

      Instance.Enabled = Instance._hits.Count > 0;
      doc.Views.Redraw();
      return Instance._hits.Count;
    }

    public static void Clear(RhinoDoc doc)
    {
      Instance._hits.Clear();
      Instance.Enabled = false;
      Showing = string.Empty;
      if (doc != null)
        doc.Views.Redraw();
    }

    void Add(RhinoDoc doc, AssemblyDoc state, GeomRef reference, Color colour)
    {
      if (reference.IsWorld || !reference.Kind.NeedsObject())
        return;
      ComponentInfo component = ComponentTable.Find(doc, reference.Component);
      if (component == null)
        return;

      Entity entity;
      GeomRef bound;
      if (!ReferenceResolver.TryResolve(doc, state, component, reference, out entity, out bound))
        return;

      foreach (FlatObject flat in state.Cache.Flatten(component.Definition))
      {
        if (flat.ObjectId != bound.Object || !flat.SamePath(bound.Path))
          continue;
        Point3d anchor = PoseBridge.ToPoint(entity.Origin);
        anchor.Transform(component.Xform);
        _hits.Add(new KeyValuePair<PickHit, Color>(new PickHit
        {
          Component = component,
          Flat = flat,
          Kind = bound.Kind,
          Index = bound.Index,
          Entity = entity,
          WorldPoint = anchor,
        }, colour));
        _box.Union(component.Object.Geometry.GetBoundingBox(true));
        return;
      }
    }

    protected override void CalculateBoundingBox(CalculateBoundingBoxEventArgs e)
    {
      if (_box.IsValid)
        e.IncludeBoundingBox(_box);
    }

    protected override void DrawOverlay(DrawEventArgs e)
    {
      foreach (KeyValuePair<PickHit, Color> hit in _hits)
        ReferencePicker.Draw(e.Display, hit.Key, hit.Value, true);
    }
  }
}
