using System;
using System.Collections.Generic;
using Eto.Drawing;
using Eto.Forms;

namespace AssemblyMode.Views
{
  /// <summary>One toolbar button: where it sits, what it shows and the macro it runs.</summary>
  internal sealed class ToolButton
  {
    public string Id;
    public string Group;

    /// <summary>The word for the button, such as Coincident.</summary>
    public string Label;

    /// <summary>Two letters, drawn on the button when its command has no picture.</summary>
    public string Short;

    public string Command;
    public string Macro;

    /// <summary>The command's name, then one line on what to pick.</summary>
    public string ToolTip;
  }

  /// <summary>The toolbar as data: three groups and the buttons in each, in order.</summary>
  internal static class ToolbarModel
  {
    public const string Components = "Components";
    public const string Mates = "Mates";
    public const string Tools = "Tools";

    public static readonly string[] Groups = { Components, Mates, Tools };

    public static readonly IReadOnlyList<ToolButton> Buttons = new[]
    {
      Button(Components, "make", "Make", "Mk", "AsmMakeComponent", "Select objects to make one component, or blocks to mark as components."),
      Button(Components, "place", "Place", "Pl", "AsmPlace", "Choose a part file, then pick a point for each copy."),
      Button(Components, "ground", "Ground", "Gr", "AsmGround", "Select the components to ground or to free."),
      Button(Components, "drag", "Drag", "Dr", "AsmDrag", "Pick a component at the point to grab it by, then move the mouse."),

      Button(Mates, "mate", "Mate", "Mt", "AsmMate", "Pick two faces, edges or points. The pair decides the mate."),
      Button(Mates, "coincident", "Coincident", "Co", "AsmCoincident", "Pick two flat faces, straight edges or points to bring together."),
      Button(Mates, "concentric", "Concentric", "Cc", "AsmConcentric", "Pick two round faces or round edges to put on one axis."),
      Button(Mates, "distance", "Distance", "Di", "AsmDistance", "Pick two flat faces, straight edges or points, then type the distance between them."),
      Button(Mates, "angle", "Angle", "An", "AsmAngle", "Pick two flat faces or straight edges, then type the angle between them."),
      Button(Mates, "parallel", "Parallel", "Pa", "AsmParallel", "Pick two flat faces or straight edges to keep parallel."),
      Button(Mates, "perpendicular", "Perpendicular", "Pe", "AsmPerpendicular", "Pick two flat faces or straight edges to keep at a right angle."),
      Button(Mates, "tangent", "Tangent", "Ta", "AsmTangent", "Pick a flat face and a round face, or two round faces, to keep touching."),
      Button(Mates, "insert", "Insert", "In", "AsmInsert", "Pick two round edges, such as a pin's shoulder and a hole's rim."),
      Button(Mates, "lock", "Lock", "Lk", "AsmLock", "Pick two components to hold as they stand to each other."),

      Button(Tools, "solve", "Solve", "So", "AsmSolve", "Nothing to pick. Solves every mate and prints the report."),
      Button(Tools, "freedom", "Freedom", "Fr", "AsmDof", "Nothing to pick. Prints how each component can still move."),
      Button(Tools, "interference", "Interference", "If", "AsmInterference", "Select two or more components, or none for all. Prints the pairs that overlap."),
      Button(Tools, "explode", "Explode", "Ex", "AsmExplode", "Nothing to pick. Spreads the components apart, or brings them back."),
      Button(Tools, "bom", "Bill of materials", "Bm", "AsmBom", "Nothing to pick. Lists the parts and how many there are of each."),
      Button(Tools, "options", "Options", "Op", "AsmOptions", "Nothing to pick. Sets solving after moves and the highlight colour."),
    };

    static ToolButton Button(string group, string id, string label, string shortLabel, string command, string pick)
    {
      return new ToolButton
      {
        Id = "tool-" + id,
        Group = group,
        Label = label,
        Short = shortLabel,
        Command = command,
        Macro = PanelMacro.Typed(command),
        ToolTip = command + "\n" + pick,
      };
    }
  }

  /// <summary>
  /// The toolbar: each group's name on the left and its buttons to the right of it,
  /// in as many rows as the width needs.
  ///
  ///   Components  [Mk][Pl][Gr][Dr]
  ///   Mates       [Mt][Co][Cc][Di]
  ///               [An][Pa][Pe][Ta]
  ///               [In][Lk]
  ///   Tools       [So][Fr][If][Ex]
  ///               [Bm][Op]
  ///
  /// The buttons sit on a 4 pixel grid: 28 pixel buttons, 4 pixels between two
  /// buttons and 8 between two groups, so a group reads as one thing without a box
  /// round it. <see cref="Arrange"/> lays the buttons out again for a new width.
  /// </summary>
  internal sealed class ToolbarRows
  {
    public const int ButtonSize = 28;
    public const int Gap = 4;
    public const int GroupGap = 8;

    /// <summary>The room inside a panel 220 pixels wide, the narrowest it is meant for.</summary>
    public const int NarrowWidth = 204;

    readonly PixelLayout _layout = new PixelLayout();
    readonly Dictionary<string, Label> _labels = new Dictionary<string, Label>(StringComparer.Ordinal);
    readonly Dictionary<string, Button> _buttons = new Dictionary<string, Button>(StringComparer.Ordinal);
    readonly Dictionary<string, Rectangle> _bounds = new Dictionary<string, Rectangle>(StringComparer.Ordinal);
    readonly Action<ToolButton> _press;
    readonly int _labelWidth;
    readonly int _labelHeight;
    bool _dark;

    public ToolbarRows(string id, bool dark, Action<ToolButton> press)
    {
      _press = press;
      _dark = dark;
      _layout.ID = id;

      float widest = 0f;
      float tallest = 0f;
      foreach (string group in ToolbarModel.Groups)
      {
        var label = new Label { ID = "group-" + group.ToLowerInvariant(), Text = group };
        SizeF measured = Measure(label, group);
        widest = System.Math.Max(widest, measured.Width);
        tallest = System.Math.Max(tallest, measured.Height);
        _labels[group] = label;
        _layout.Add(label, 0, 0);
      }
      _labelWidth = (int)System.Math.Ceiling(widest) + GroupGap;
      _labelHeight = (int)System.Math.Ceiling(tallest);

      foreach (ToolButton tool in ToolbarModel.Buttons)
      {
        ToolButton pressed = tool;
        var button = new Button
        {
          ID = tool.Id,
          ToolTip = tool.ToolTip,
          MinimumSize = new Size(ButtonSize, ButtonSize),
          Size = new Size(ButtonSize, ButtonSize),
        };
        Dress(button, tool, dark);
        button.Click += (sender, e) => _press(pressed);
        _buttons[tool.Id] = button;
        _layout.Add(button, 0, 0);
      }

      // Until the panel knows its width, the rows are those of a narrow panel.
      Arrange(NarrowWidth);
    }

    public Control Control => _layout;

    /// <summary>The narrowest the toolbar gets: the label and one button.</summary>
    public int MinimumWidth => _labelWidth + ButtonSize;

    /// <summary>How many buttons a row holds at the width of the last <see cref="Arrange"/>.</summary>
    public int Columns { get; private set; }

    public int Height { get; private set; }

    /// <summary>The width the buttons take at the last arrangement.</summary>
    public int UsedWidth => _labelWidth + Columns * (ButtonSize + Gap) - Gap;

    /// <summary>How many buttons fit in one row beside a label.</summary>
    public static int ColumnsFor(int width, int labelWidth)
      => System.Math.Max(1, (width - labelWidth + Gap) / (ButtonSize + Gap));

    /// <summary>Lays the groups out for a width. Does nothing when the rows would not change.</summary>
    public void Arrange(int width)
    {
      int columns = ColumnsFor(width, _labelWidth);
      if (columns == Columns)
        return;
      Columns = columns;

      int y = 0;
      foreach (string group in ToolbarModel.Groups)
      {
        _layout.Move(_labels[group], 0, y + (ButtonSize - _labelHeight) / 2);

        int index = 0;
        foreach (ToolButton tool in ToolbarModel.Buttons)
        {
          if (tool.Group != group)
            continue;
          int x = _labelWidth + (index % columns) * (ButtonSize + Gap);
          int top = y + (index / columns) * (ButtonSize + Gap);
          _layout.Move(_buttons[tool.Id], x, top);
          _bounds[tool.Id] = new Rectangle(x, top, ButtonSize, ButtonSize);
          index++;
        }

        int rows = System.Math.Max(1, (index + columns - 1) / columns);
        y += rows * (ButtonSize + Gap) - Gap + GroupGap;
      }

      Height = y - GroupGap;
      _layout.Height = Height;
    }

    /// <summary>Changes the pictures for Rhino's light or dark mode.</summary>
    public void UseTheme(bool dark)
    {
      if (dark == _dark)
        return;
      _dark = dark;
      foreach (ToolButton tool in ToolbarModel.Buttons)
        Dress(_buttons[tool.Id], tool, dark);
    }

    /// <summary>Gives a button its picture, or its two letters when there is no picture.</summary>
    static void Dress(Button button, ToolButton tool, bool dark)
    {
      Image image = Icons.Command(tool.Command, tool.Short, dark);
      button.Image = image;
      button.Text = image == null ? tool.Short : null;
    }

    /// <summary>Where a button sits inside the toolbar.</summary>
    public Rectangle BoundsOf(string id)
    {
      Rectangle bounds;
      return _bounds.TryGetValue(id, out bounds) ? bounds : Rectangle.Empty;
    }

    /// <summary>Does what a click on the button does. Returns false when there is no such button.</summary>
    public bool Press(string id)
    {
      foreach (ToolButton tool in ToolbarModel.Buttons)
      {
        if (tool.Id != id)
          continue;
        Button button;
        if (!_buttons.TryGetValue(id, out button) || !button.Enabled)
          return false;
        _press(tool);
        return true;
      }
      return false;
    }

    static SizeF Measure(Label label, string text)
    {
      try
      {
        return label.Font.MeasureString(text);
      }
      catch (Exception)
      {
        // About the size of the longest group name in the system's font.
        return new SizeF(68f, 16f);
      }
    }
  }
}
