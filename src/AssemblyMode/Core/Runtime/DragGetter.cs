using System.Collections.Generic;
using System.Drawing;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;
using Rhino.Input.Custom;

namespace AssemblyMode.Core.Runtime
{
  /// <summary>
  /// The second half of a drag: while the mouse moves, the grabbed point is asked to
  /// follow the cursor, the assembly is solved from where the last move left it, and
  /// the components are drawn where that puts them. Nothing in the document changes
  /// until the click.
  /// </summary>
  internal sealed class DragGetter : GetPoint
  {
    readonly RhinoDoc _doc;
    readonly AssemblyService.DragSession _session;
    readonly Color _colour;

    public DragGetter(RhinoDoc doc, AssemblyService.DragSession session, Color colour)
    {
      _doc = doc;
      _session = session;
      _colour = colour;
    }

    /// <summary>True once a mouse button went down: the drop came from the mouse and not from the keyboard.</summary>
    public bool Clicked { get; private set; }

    protected override void OnMouseDown(GetPointMouseEventArgs e)
    {
      Clicked = true;
      base.OnMouseDown(e);
    }

    protected override void OnMouseMove(GetPointMouseEventArgs e)
    {
      AssemblyService.DragTo(_doc, _session, e.Point);
      base.OnMouseMove(e);
    }

    protected override void OnDynamicDraw(GetPointDrawEventArgs e)
    {
      foreach (KeyValuePair<ComponentInfo, Transform> move in _session.Moves())
        e.Display.DrawObject(move.Key.Object, move.Value);

      // The grabbed point, and how far the cursor has got ahead of it.
      Point3d grab = _session.GrabNow();
      if (grab.IsValid)
      {
        e.Display.DrawPoint(grab, PointStyle.RoundSimple, 6, _colour);
        if (grab.DistanceTo(e.CurrentPoint) > _doc.ModelAbsoluteTolerance)
          e.Display.DrawDottedLine(grab, e.CurrentPoint, _colour);
      }
      base.OnDynamicDraw(e);
    }
  }
}
