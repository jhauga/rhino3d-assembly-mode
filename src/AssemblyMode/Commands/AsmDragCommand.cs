using System;
using AssemblyMode.Core.Runtime;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Moves a component within the freedom its mates leave. The component is picked at
  /// the point to grab it by; as the mouse moves, that point follows the cursor on a
  /// plane facing the view and the assembly is solved on every move, so a part that
  /// can only turn turns and a part that can only slide slides. A click drops it;
  /// Esc leaves everything where it was. A grounded component cannot be dragged.
  /// Scripted, the two points are typed: <c>_-AsmDrag 25,25,32 20,30,32</c>.
  /// </summary>
  public class AsmDragCommand : AsmCommand
  {
    public override string EnglishName => "AsmDrag";

    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
      AssemblyDoc state = AssemblyDoc.For(doc);

      ComponentInfo component = null;
      Point3d grab = Point3d.Unset;
      for (;;)
      {
        var picker = new ReferencePicker(doc, state, Guid.Empty);
        picker.Kind = PickKind.Auto;
        picker.SetCommandPrompt("Pick a component to drag, at the point to grab it by");
        if (picker.Get() != GetResult.Point)
          return Result.Cancel;

        if (picker.Clicked)
        {
          PickHit hit = picker.ClickHit;
          if (hit == null)
          {
            Say("No component is under the cursor.");
            if (mode == RunMode.Scripted)
              return Result.Failure;
            continue;
          }
          component = hit.Component;
          grab = hit.WorldPoint;
        }
        else
        {
          Core.Model.GeomRef found;
          string reason;
          if (!ReferenceResolver.FromPointAny(doc, state, picker.Point(), PickKind.Auto, Guid.Empty, out found, out component, out reason))
          {
            Say(reason);
            return Result.Failure;
          }
          grab = picker.Point();
        }
        break;
      }

      string message;
      AssemblyService.DragSession session = AssemblyService.BeginDrag(doc, component.Id, grab, out message);
      if (session == null)
      {
        Say(message);
        return Result.Failure;
      }

      var getter = new DragGetter(doc, session, ReferencePicker.HighlightColour(state));
      getter.SetCommandPrompt("Drag " + component.Name + ", and click to drop it");
      getter.SetBasePoint(grab, true);
      RhinoView view = doc.Views.ActiveView;
      Plane camera;
      if (view != null && view.ActiveViewport.GetCameraFrame(out camera))
        getter.Constrain(new Plane(grab, camera.XAxis, camera.YAxis), false);

      if (getter.Get() != GetResult.Point)
        return Result.Cancel;

      // A typed drop is solved from where the model stands, so that the same macro
      // gives the same result wherever the mouse happened to be.
      if (!getter.Clicked)
        session.Reset();
      AssemblyService.DragTo(doc, session, getter.Point(), true);
      if (!session.Solved)
        Say("The mates could not all be kept from there; the last placement that kept them is used.");
      bool moved = AssemblyService.EndDrag(doc, session, out message);
      Say(message);
      return moved ? Result.Success : Result.Nothing;
    }
  }
}
