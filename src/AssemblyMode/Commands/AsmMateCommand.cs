using System;
using AssemblyMode.Core.Model;
using AssemblyMode.Core.Runtime;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// The base of the mate commands. It asks for two references and adds a mate
  /// between them. A reference is picked with the mouse, the entity under the cursor
  /// highlighted, or given as a typed point, which finds the nearest face, edge or
  /// vertex there; the second reference never comes from the component of the first.
  ///
  /// Options on the prompts: Kind (Auto, Face, Edge, Vertex, Frame) limits what can be
  /// picked, Align (Default, Aligned, AntiAligned, Closest) sets how the two face each
  /// other, Flip makes the mate the other way round, and Value is the distance or the
  /// angle. With Kind=Frame a component is picked and then a part of its frame, and
  /// World takes the world's frame.
  /// </summary>
  public abstract class MateCommandBase : AsmCommand
  {
    static readonly string[] KindNames = { "Auto", "Face", "Edge", "Vertex", "Frame" };
    static readonly string[] AlignNames = { "Default", "Aligned", "AntiAligned", "Closest" };
    static readonly string[] FrameParts = { "Origin", "PlaneXY", "PlaneYZ", "PlaneZX", "AxisX", "AxisY", "AxisZ" };
    static readonly string[] TypeNames =
    {
      "Auto", "Coincident", "Concentric", "Distance", "Angle", "Parallel", "Perpendicular", "Tangent", "Insert", "Lock",
    };

    /// <summary>The mate type the command always makes, or null for the one the pair suggests.</summary>
    protected abstract MateType? FixedType { get; }

    sealed class Choices
    {
      public int Kind;
      public int Align;
      public int Type;
      public bool Flip;
      public double Value;
    }

    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
      AssemblyDoc state = AssemblyDoc.For(doc);
      var choices = new Choices();
      bool whole = FixedType == MateType.Lock;

      GeomRef first;
      Result picked = Pick(doc, state, mode, whole ? "First component" : "First reference", choices, Guid.Empty, whole, out first);
      if (picked != Result.Success)
        return picked;

      GeomRef second;
      picked = Pick(doc, state, mode, whole ? "Second component" : "Second reference", choices, first.Component, whole, out second);
      if (picked != Result.Success)
        return picked;

      MateType? type = FixedType;
      if (!type.HasValue && choices.Type > 0)
        type = (MateType)(choices.Type - 1);

      double value = choices.Value;
      if (FixedType == MateType.Distance || FixedType == MateType.Angle || FixedType == MateType.Insert)
      {
        var number = new GetNumber();
        number.SetCommandPrompt(FixedType == MateType.Angle ? "Angle in degrees" : (FixedType == MateType.Insert ? "Offset" : "Distance"));
        number.SetDefaultNumber(value);
        number.AcceptNothing(true);
        GetResult got = number.Get();
        if (got == GetResult.Number)
          value = number.Number();
        else if (got != GetResult.Nothing)
          return Result.Cancel;
      }

      AlignChoice? align = null;
      if (choices.Align > 0)
        align = (AlignChoice)(choices.Align - 1);

      string name;
      string message;
      bool added = AssemblyService.AddMate(doc, type, first, second, value, align, choices.Flip, out name, out message);
      Say(message);
      return added ? Result.Success : Result.Failure;
    }

    /// <summary>Asks for one reference. Options set on the way stay set for the next reference.</summary>
    Result Pick(RhinoDoc doc, AssemblyDoc state, RunMode mode, string prompt, Choices choices, Guid skip, bool whole, out GeomRef reference)
    {
      reference = null;
      for (;;)
      {
        bool frame = !whole && choices.Kind == 4;
        bool any = whole || frame;

        var picker = new ReferencePicker(doc, state, skip);
        picker.Kind = any ? PickKind.Auto : (PickKind)choices.Kind;
        picker.SetCommandPrompt(frame ? prompt + ": pick a component for its frame" : prompt);
        int kindOption = whole ? -1 : picker.AddOptionList("Kind", KindNames, choices.Kind);
        int typeOption = FixedType.HasValue ? -1 : picker.AddOptionList("Type", TypeNames, choices.Type);
        int alignOption = whole ? -1 : picker.AddOptionList("Align", AlignNames, choices.Align);
        var flip = new OptionToggle(choices.Flip, "No", "Yes");
        if (!whole)
          picker.AddOptionToggle("Flip", ref flip);
        var value = new OptionDouble(choices.Value);
        bool takesValue = !FixedType.HasValue || FixedType == MateType.Distance || FixedType == MateType.Angle || FixedType == MateType.Insert;
        if (takesValue)
          picker.AddOptionDouble("Value", ref value);
        int worldOption = frame ? picker.AddOption("World") : -1;

        GetResult got = picker.Get();
        choices.Flip = flip.CurrentValue;
        choices.Value = value.CurrentValue;

        if (got == GetResult.Option)
        {
          int index = picker.OptionIndex();
          if (index == kindOption)
            choices.Kind = picker.Option().CurrentListOptionIndex;
          else if (index == typeOption)
            choices.Type = picker.Option().CurrentListOptionIndex;
          else if (index == alignOption)
            choices.Align = picker.Option().CurrentListOptionIndex;
          else if (index == worldOption)
          {
            RefKind part;
            Result asked = AskFramePart(out part);
            if (asked != Result.Success)
              return asked;
            reference = GeomRef.World(part);
            return Result.Success;
          }
          continue;
        }
        if (got != GetResult.Point)
          return Result.Cancel;

        ComponentInfo owner;
        GeomRef found;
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
          if (hit.Entity == null && !any)
          {
            Say("That geometry is freeform and cannot be mated; pick a flat or round face, a straight or round edge, or a vertex.");
            continue;
          }
          owner = hit.Component;
          found = hit.Entity == null ? null : hit.ToReference();
        }
        else
        {
          // A typed point: the nearest thing that can be mated there.
          string reason;
          PickKind kind = any ? PickKind.Auto : (PickKind)choices.Kind;
          if (!ReferenceResolver.FromPointAny(doc, state, picker.Point(), kind, skip, out found, out owner, out reason))
          {
            Say(reason);
            return Result.Failure;
          }
        }

        if (whole)
        {
          reference = GeomRef.Body(owner.Id);
          return Result.Success;
        }
        if (frame)
        {
          RefKind part;
          Result asked = AskFramePart(out part);
          if (asked != Result.Success)
            return asked;
          reference = GeomRef.Frame(owner.Id, part);
          return Result.Success;
        }
        reference = found;
        return Result.Success;
      }
    }

    static Result AskFramePart(out RefKind part)
    {
      int index = 0;
      Result asked = PickFromList("Part of the frame", "Part", FrameParts, ref index);
      part = (RefKind)((int)RefKind.Origin + index);
      return asked;
    }
  }

  /// <summary>
  /// Picks two references and adds the mate the pair suggests: two planes give
  /// Coincident, two axes Concentric, a plane with a cylinder or a sphere Tangent, and
  /// anything with a point Coincident. Type sets the mate instead:
  /// <c>_-AsmMate _Type=_Parallel 0,40,5 5,32,20</c>.
  /// </summary>
  public class AsmMateCommand : MateCommandBase
  {
    public override string EnglishName => "AsmMate";

    protected override MateType? FixedType => null;
  }
}
