using System;
using System.Globalization;
using System.Text.Json;
using AssemblyMode.Core.Model;
using AssemblyMode.Core.Runtime;
using Eto.Drawing;
using Eto.Forms;

namespace AssemblyMode.Views
{
  /// <summary>
  /// The editor under the tree, shown while one mate is selected:
  ///
  ///   Mate: Distance1
  ///   Base:1 plane  to  Block:2 plane
  ///   Value [ 12.5 ] mm
  ///   Align [Anti-aligned v]
  ///   [ ] Suppressed          [Apply]
  ///
  /// Value is open for the mates that take one (Distance, Angle, Insert), and Align
  /// for the mates whose alignment changes what they ask for. Apply runs AsmEditMate
  /// with what was changed; the Suppressed box runs AsmSuppress at once.
  /// </summary>
  internal sealed class MateEditor
  {
    const int LabelWidth = 40;
    static readonly string[] AlignTexts = { "Aligned", "Anti-aligned" };

    readonly Panel _box;
    readonly Label _title;
    readonly Label _pair;
    readonly TextBox _value;
    readonly Label _unit;
    readonly DropDown _align;
    readonly Label _note;
    readonly CheckBox _suppressed;
    readonly Button _apply;
    readonly Action<string> _run;
    MateReport _mate;
    int _quiet;

    /// <param name="run">Runs a macro once the control's own handler has returned.</param>
    public MateEditor(Action<string> run)
    {
      _run = run;

      _title = new Label { ID = AssemblyModePanel.Ids.EditorTitle, Font = SystemFonts.Bold() };
      _pair = new Label { ID = AssemblyModePanel.Ids.EditorPair, Wrap = WrapMode.Word };

      _value = new TextBox { ID = AssemblyModePanel.Ids.EditorValue, Width = 72, ToolTip = "The distance or the angle the mate keeps" };
      _value.KeyDown += (sender, e) =>
      {
        if (e.Key == Keys.Enter)
        {
          Apply();
          e.Handled = true;
        }
      };
      _unit = new Label { ID = AssemblyModePanel.Ids.EditorUnit };

      _align = new DropDown { ID = AssemblyModePanel.Ids.EditorAlign, ToolTip = "Whether the two directions point the same way or oppose each other" };
      foreach (string text in AlignTexts)
        _align.Items.Add(text);

      _note = new Label { ID = AssemblyModePanel.Ids.EditorNote, Wrap = WrapMode.Word, Visible = false };

      _suppressed = new CheckBox
      {
        ID = AssemblyModePanel.Ids.EditorSuppressed,
        Text = "Suppressed",
        ToolTip = "AsmSuppress\nA suppressed mate stays in the model and takes no part in solving.",
      };
      _suppressed.CheckedChanged += (sender, e) =>
      {
        if (_quiet == 0 && _mate != null)
          _run(PanelMacro.Suppress(new[] { _mate.Name }, _suppressed.Checked == true ? "On" : "Off"));
      };

      _apply = new Button
      {
        ID = AssemblyModePanel.Ids.EditorApply,
        Text = "Apply",
        MinimumSize = new Size(64, 24),
        ToolTip = "AsmEditMate\nChanges the mate to the value and the alignment shown here, and solves.",
      };
      _apply.Click += (sender, e) => Apply();

      var valueRow = Row(new Label { Text = "Value", Width = LabelWidth }, _value, _unit);
      var alignRow = Row(new Label { Text = "Align", Width = LabelWidth }, _align);
      var lastRow = new StackLayout
      {
        Orientation = Orientation.Horizontal,
        Spacing = 4,
        VerticalContentAlignment = VerticalAlignment.Center,
        Items = { _suppressed, new StackLayoutItem { Expand = true }, _apply },
      };

      _box = new Panel
      {
        ID = AssemblyModePanel.Ids.Editor,
        // The space under the editor belongs to it, so nothing is left when it is hidden.
        Padding = new Padding(0, 0, 0, 8),
        Visible = false,
        Content = new StackLayout
        {
          Orientation = Orientation.Vertical,
          Spacing = 4,
          HorizontalContentAlignment = HorizontalAlignment.Stretch,
          Items = { _title, _pair, valueRow, alignRow, _note, lastRow },
        },
      };
    }

    public Control Control => _box;

    /// <summary>The name of the mate in the editor, or an empty string.</summary>
    public string MateName => _mate == null ? string.Empty : _mate.Name;

    /// <summary>Shows a mate, or hides the editor when there is none.</summary>
    public void Load(MateReport mate, string lengthUnit)
    {
      _quiet++;
      try
      {
        _mate = mate;
        if (mate == null)
        {
          _box.Visible = false;
          return;
        }

        _title.Text = "Mate: " + mate.Name;
        _pair.Text = mate.A + "  to  " + mate.B;
        _value.Text = mate.HasValue ? Format(mate.Value) : string.Empty;
        _value.Enabled = mate.HasValue;
        _unit.Text = !mate.HasValue ? string.Empty : mate.Type == MateType.Angle ? "deg" : lengthUnit ?? string.Empty;
        _align.SelectedIndex = mate.Align == Align.Aligned ? 0 : 1;
        _align.Enabled = mate.UsesAlign;
        _suppressed.Checked = mate.Status == MateStatus.Suppressed;
        _apply.Enabled = mate.HasValue || mate.UsesAlign;
        Note(string.Empty);
        _box.Visible = true;
      }
      finally
      {
        _quiet--;
      }
    }

    /// <summary>
    /// Runs AsmEditMate with what was changed. Returns false, with a line under the
    /// fields, when the value is not a number or nothing was changed.
    /// </summary>
    public bool Apply()
    {
      if (_mate == null)
        return false;

      double? value = null;
      if (_mate.HasValue)
      {
        double typed;
        if (!TryNumber(_value.Text, out typed))
        {
          Note("The value is a number, such as 12.5.");
          return false;
        }
        if (System.Math.Abs(typed - _mate.Value) > 1e-12 * System.Math.Max(1.0, System.Math.Abs(_mate.Value)))
          value = typed;
      }

      string align = null;
      if (_mate.UsesAlign)
      {
        Align chosen = _align.SelectedIndex == 1 ? Align.AntiAligned : Align.Aligned;
        if (chosen != _mate.Align)
          align = chosen.ToString();
      }

      if (!value.HasValue && align == null)
      {
        Note("Nothing was changed.");
        return false;
      }

      Note(string.Empty);
      _run(PanelMacro.EditMate(_mate.Name, value, align));
      return true;
    }

    /// <summary>Types into the value box or picks an alignment, as a person would.</summary>
    public bool SetText(string id, string text)
    {
      if (_mate == null)
        return false;
      if (id == AssemblyModePanel.Ids.EditorValue && _value.Enabled)
      {
        _value.Text = text ?? string.Empty;
        return true;
      }
      if (id == AssemblyModePanel.Ids.EditorAlign && _align.Enabled)
      {
        for (int i = 0; i < AlignTexts.Length; i++)
        {
          if (string.Equals(AlignTexts[i], text, StringComparison.OrdinalIgnoreCase)
              || string.Equals(((Align)i).ToString(), text, StringComparison.OrdinalIgnoreCase))
          {
            _align.SelectedIndex = i;
            return true;
          }
        }
      }
      return false;
    }

    /// <summary>Ticks or clears the Suppressed box, as a click does.</summary>
    public bool ToggleSuppressed()
    {
      if (_mate == null)
        return false;
      _suppressed.Checked = _suppressed.Checked != true;
      return true;
    }

    /// <summary>Writes what the editor shows into an open JSON object.</summary>
    public void WriteTo(Utf8JsonWriter writer)
    {
      writer.WriteBoolean("visible", _mate != null && _box.Visible);
      writer.WriteString("mate", MateName);
      writer.WriteString("title", _mate == null ? string.Empty : _title.Text);
      writer.WriteString("pair", _mate == null ? string.Empty : _pair.Text);
      writer.WriteString("value", _mate == null ? string.Empty : _value.Text);
      writer.WriteBoolean("valueEnabled", _mate != null && _value.Enabled);
      writer.WriteString("unit", _mate == null ? string.Empty : _unit.Text);
      writer.WriteString("align", _mate == null || _align.SelectedIndex < 0 ? string.Empty : AlignTexts[_align.SelectedIndex]);
      writer.WriteBoolean("alignEnabled", _mate != null && _align.Enabled);
      writer.WriteBoolean("suppressed", _mate != null && _suppressed.Checked == true);
      writer.WriteString("note", _note.Text ?? string.Empty);
    }

    void Note(string text)
    {
      _note.Text = text;
      _note.Visible = text.Length > 0;
    }

    static StackLayout Row(params Control[] controls)
    {
      var row = new StackLayout
      {
        Orientation = Orientation.Horizontal,
        Spacing = 4,
        VerticalContentAlignment = VerticalAlignment.Center,
      };
      foreach (Control control in controls)
        row.Items.Add(control);
      return row;
    }

    /// <summary>A value with a point as its decimal sign, as the command line writes it.</summary>
    static string Format(double value) => value.ToString("0.########", CultureInfo.InvariantCulture);

    /// <summary>Reads a number written with a point, or with the system's decimal sign.</summary>
    static bool TryNumber(string text, out double value)
    {
      string trimmed = (text ?? string.Empty).Trim();
      bool read = double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
               || double.TryParse(trimmed, NumberStyles.Float, CultureInfo.CurrentCulture, out value);
      return read && !double.IsNaN(value) && !double.IsInfinity(value);
    }
  }
}
