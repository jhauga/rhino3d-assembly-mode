using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using AssemblyMode.Core.Model;
using AssemblyMode.Core.Runtime;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace AssemblyMode.Views
{
  internal enum RowKind
  {
    Root,
    Component,
    Mate,
  }

  /// <summary>One row of the tree: a root, a component or a mate.</summary>
  internal sealed class TreeRow
  {
    /// <summary>Stable while the row stands for the same thing, so a refresh can find it again.</summary>
    public string Id;

    public RowKind Kind;

    /// <summary>The name column as it is shown where there is room.</summary>
    public string Text = string.Empty;

    /// <summary>The name column in a narrow panel: a mate's name without its two components.</summary>
    public string Short = string.Empty;

    /// <summary>The status column as it is shown.</summary>
    public string Status = string.Empty;

    /// <summary>The component's or the mate's own name.</summary>
    public string Name = string.Empty;

    public Guid Component;
    public bool Grounded;
    public bool Suppressed;
    public MateType MateType;

    public readonly List<TreeRow> Children = new List<TreeRow>();

    public string KindWord => Kind == RowKind.Root ? "root" : Kind == RowKind.Component ? "component" : "mate";
  }

  /// <summary>
  /// What the panel shows for a document, worked out in one place: the header's
  /// summary, the footer's status and the rows of the tree. The panel draws it and
  /// the scripting object reports it, so the two cannot disagree.
  /// </summary>
  internal sealed class PanelView
  {
    public const string ComponentsRoot = "components";
    public const string MatesRoot = "mates";

    public bool ModeOn;
    public bool AutoSolve = true;
    public string Summary = string.Empty;
    public string Status = string.Empty;
    public readonly List<TreeRow> Roots = new List<TreeRow>();

    /// <summary>The report the rows were made from, or null while the mode is off.</summary>
    public SolveReport Report;

    public static string ComponentRowId(Guid id) => "component:" + id.ToString("D");

    public static string MateRowId(string name) => "mate:" + name;

    /// <summary>The view with nothing in it, for a panel that has no document to show yet.</summary>
    public static PanelView Empty(string summary)
    {
      var view = new PanelView { Summary = summary ?? string.Empty };
      view.Roots.Add(new TreeRow { Id = ComponentsRoot, Kind = RowKind.Root, Text = "Components (0)", Short = "Components (0)", Name = "Components" });
      view.Roots.Add(new TreeRow { Id = MatesRoot, Kind = RowKind.Root, Text = "Mates (0)", Short = "Mates (0)", Name = "Mates" });
      return view;
    }

    public static PanelView Build(RhinoDoc doc)
    {
      AssemblyDoc state = AssemblyDoc.For(doc);
      if (!state.Model.ModeOn)
      {
        PanelView off = Empty("Assembly mode is off");
        off.AutoSolve = state.Model.Settings.AutoSolve;
        return off;
      }

      SolveReport report = AssemblyService.CurrentReport(doc);
      var view = new PanelView { ModeOn = true, AutoSolve = state.Model.Settings.AutoSolve, Report = report };

      var components = new TreeRow { Id = ComponentsRoot, Kind = RowKind.Root, Name = "Components" };
      foreach (ComponentReport component in report.Components)
      {
        var row = new TreeRow
        {
          Id = ComponentRowId(component.Id),
          Kind = RowKind.Component,
          Text = component.Name,
          Short = component.Name,
          Name = component.Name,
          Status = component.Status,
          Component = component.Id,
          Grounded = component.Grounded,
        };
        // Each component lists the mates it takes part in.
        foreach (MateReport mate in report.Mates)
        {
          if (mate.ComponentA == component.Id || mate.ComponentB == component.Id)
            row.Children.Add(MateRow(row.Id + "/" + mate.Name, mate, mate.Name));
        }
        components.Children.Add(row);
      }
      components.Text = components.Short = "Components (" + Count(components.Children.Count) + ")";

      var mates = new TreeRow { Id = MatesRoot, Kind = RowKind.Root, Name = "Mates" };
      foreach (MateReport mate in report.Mates)
        mates.Children.Add(MateRow(MateRowId(mate.Name), mate, mate.Name + "  " + mate.OwnerA + ", " + mate.OwnerB));
      mates.Text = mates.Short = "Mates (" + Count(mates.Children.Count) + ")";

      view.Roots.Add(components);
      view.Roots.Add(mates);
      view.Summary = SummaryText(report);
      view.Status = report.Mates.Count == 0
        ? string.Empty
        : (report.Solved ? "Solved" : "Not solved") + ", " + Milliseconds(report.Milliseconds) + " ms";
      return view;
    }

    static TreeRow MateRow(string id, MateReport mate, string text)
    {
      return new TreeRow
      {
        Id = id,
        Kind = RowKind.Mate,
        Text = text,
        Short = mate.Name,
        Name = mate.Name,
        Status = mate.Status.ToString(),
        Suppressed = mate.Status == MateStatus.Suppressed,
        MateType = mate.Type,
      };
    }

    /// <summary>For example "4 components, 5 mates, OK".</summary>
    static string SummaryText(SolveReport report)
    {
      int problems = 0;
      bool paused = false;
      foreach (MateReport mate in report.Mates)
      {
        if (mate.Status == MateStatus.Conflict || mate.Status == MateStatus.Missing || mate.Status == MateStatus.Broken)
          problems++;
        if (mate.Status == MateStatus.Paused)
          paused = true;
      }

      string state = problems > 0 ? Count(problems) + (problems == 1 ? " problem" : " problems")
                   : paused ? "exploded"
                   : "OK";
      int components = report.Components.Count;
      int mates = report.Mates.Count;
      return Count(components) + (components == 1 ? " component, " : " components, ")
           + Count(mates) + (mates == 1 ? " mate, " : " mates, ") + state;
    }

    static string Count(int number) => number.ToString(CultureInfo.InvariantCulture);

    static string Milliseconds(double value)
    {
      if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0)
        value = 0.0;
      return value.ToString(value >= 100.0 ? "0" : "0.0", CultureInfo.InvariantCulture);
    }

    /// <summary>The mate of the report by name, or null.</summary>
    public MateReport Mate(string name) => Report == null ? null : Report.Mate(name);

    /// <summary>Writes the view's own properties into an open JSON object.</summary>
    public void WriteTo(Utf8JsonWriter writer)
    {
      writer.WriteBoolean("modeOn", ModeOn);
      writer.WriteString("summary", Summary);
      writer.WriteString("status", Status);
      writer.WriteBoolean("autoSolve", AutoSolve);
      writer.WriteStartArray("tree");
      foreach (TreeRow root in Roots)
        WriteRow(writer, root);
      writer.WriteEndArray();
    }

    static void WriteRow(Utf8JsonWriter writer, TreeRow row)
    {
      writer.WriteStartObject();
      writer.WriteString("id", row.Id);
      writer.WriteString("kind", row.KindWord);
      writer.WriteString("text", row.Text);
      writer.WriteString("short", row.Short);
      writer.WriteString("name", row.Name);
      writer.WriteString("status", row.Status);
      if (row.Kind == RowKind.Component)
      {
        writer.WriteString("component", row.Component.ToString("D"));
        writer.WriteBoolean("grounded", row.Grounded);
      }
      if (row.Kind == RowKind.Mate)
        writer.WriteBoolean("suppressed", row.Suppressed);
      writer.WriteStartArray("children");
      foreach (TreeRow child in row.Children)
        WriteRow(writer, child);
      writer.WriteEndArray();
      writer.WriteEndObject();
    }
  }

  /// <summary>A row as the tree control shows it now.</summary>
  internal sealed class ShownRow
  {
    public TreeRow Row;

    /// <summary>The name column as the tree shows it at its width.</summary>
    public string Text;
    public int Depth;
    public bool Selected;
  }

  /// <summary>
  /// The tree of components and mates: a name column with a picture, and a status
  /// column. It keeps which rows are open and which are selected by the rows' ids,
  /// so showing a new set of rows changes neither.
  ///
  /// The two columns share the tree's width by what the rows need. Where there is
  /// room a mate's row names its two components; in a narrow panel it shows the
  /// mate's name alone. When even that does not fit, the names keep their room and
  /// the status column narrows, because a name cut short of its number could be
  /// either of two mates while a status is known from its first letters. A row's
  /// tooltip always has both in full.
  /// </summary>
  internal sealed class AssemblyTree
  {
    /// <summary>The least the tree is tall, in a panel that has room for nothing more.</summary>
    public const int MinimumHeight = 120;

    /// <summary>The least the tree is wide: room for a short name and a status.</summary>
    public const int MinimumWidth = 120;

    const int MinimumStatusWidth = 48;
    const int MinimumNameWidth = 72;

    // Where the name's text starts in a row: the arrow, 16 more per level, then the picture.
    const int ArrowWidth = 22;
    const int LevelWidth = 16;
    const int PictureWidth = 18;
    const int NoPictureWidth = 8;
    const int CellPadding = 8;
    const int ScrollBarWidth = 18;

    readonly TreeGridView _grid;
    readonly GridColumn _nameColumn;
    readonly Dictionary<string, int> _textWidths = new Dictionary<string, int>(StringComparer.Ordinal);
    Font _font;
    int _width = -1;
    bool _compact = true;
    bool _fitWaiting;
    readonly Dictionary<string, bool> _open = new Dictionary<string, bool>(StringComparer.Ordinal);
    List<TreeRow> _roots = new List<TreeRow>();
    string _shape = string.Empty;
    bool _dark;
    int _quiet;

    /// <summary>Raised when the person changes the selection, not when the panel does.</summary>
    public event Action SelectionChanged;

    /// <summary>Raised on a double-click or Enter on a row.</summary>
    public event Action<TreeRow> Activated;

    /// <summary>Raised when Delete is pressed in the tree.</summary>
    public event Action DeletePressed;

    public AssemblyTree(string id, bool dark)
    {
      _dark = dark;
      _grid = new TreeGridView
      {
        ID = id,
        ShowHeader = true,
        AllowMultipleSelection = true,
      };
      _nameColumn = new GridColumn
      {
        HeaderText = "Name",
        DataCell = new ImageTextCell(0, 1),
        AutoSize = false,
        Width = 110,
        CellToolTipBinding = Binding.Delegate<object, string>(TipOf),
      };
      _grid.Columns.Add(_nameColumn);
      _grid.Columns.Add(new GridColumn
      {
        HeaderText = "Status",
        DataCell = new TextBoxCell(2),
        Expand = true,
        CellToolTipBinding = Binding.Delegate<object, string>(TipOf),
      });

      _grid.SelectionChanged += (sender, e) =>
      {
        if (_quiet == 0 && SelectionChanged != null)
          SelectionChanged();
      };
      _grid.Expanded += (sender, e) =>
      {
        Remember(e.Item, true);
        FitSoon();
      };
      _grid.Collapsed += (sender, e) =>
      {
        Remember(e.Item, false);
        FitSoon();
      };
      _grid.Activated += (sender, e) =>
      {
        TreeRow row = RowOf(e.Item);
        if (row != null && Activated != null)
          Activated(row);
      };
      _grid.KeyDown += (sender, e) =>
      {
        if (e.Key == Keys.Delete && DeletePressed != null)
        {
          DeletePressed();
          e.Handled = true;
        }
      };
      _grid.MouseDown += OnMouseDown;
    }

    public TreeGridView Control => _grid;

    /// <summary>Shows a new set of rows. Open rows stay open and selected rows stay selected.</summary>
    public void Show(List<TreeRow> roots)
    {
      List<string> selected = SelectedIds();
      string shape = Shape(roots);
      _quiet++;
      try
      {
        _roots = roots;
        var items = _grid.DataStore as TreeGridItemCollection;
        if (items != null && shape == _shape)
        {
          // The same rows in the same places: only what they say can have changed.
          Update(items, roots);
          _grid.ReloadData();
        }
        else
        {
          Rebuild();
          _shape = shape;
        }
        Apply(selected);
      }
      finally
      {
        _quiet--;
      }
      Fit();
    }

    /// <summary>Shares a new width between the two columns.</summary>
    public void Arrange(int width)
    {
      if (width <= 0 || width == _width)
        return;
      _width = width;
      Fit();
    }

    /// <summary>True while mate rows show the mate's name alone.</summary>
    public bool Compact => _compact;

    public int NameColumnWidth => _nameColumn.Width;

    /// <summary>Changes the rows' pictures for Rhino's light or dark mode.</summary>
    public void UseTheme(bool dark)
    {
      if (dark == _dark)
        return;
      _dark = dark;
      _shape = string.Empty;
      Show(_roots);
    }

    /// <summary>The selected rows, in the order the tree shows them.</summary>
    public List<TreeRow> SelectedRows()
    {
      var rows = new List<TreeRow>();
      foreach (ShownRow shown in ShownRows())
      {
        if (shown.Selected)
          rows.Add(shown.Row);
      }
      return rows;
    }

    public List<string> SelectedIds()
    {
      var ids = new List<string>();
      IEnumerable<object> items = _grid.SelectedItems;
      if (items == null)
        return ids;
      foreach (object item in items)
      {
        TreeRow row = RowOf(item as ITreeGridItem);
        if (row != null)
          ids.Add(row.Id);
      }
      return ids;
    }

    /// <summary>
    /// Selects exactly the rows with these ids, opening the rows above one that
    /// would not be visible. Raises <see cref="SelectionChanged"/> only when
    /// <paramref name="asPerson"/> is true.
    /// </summary>
    public void Select(ICollection<string> ids, bool asPerson)
    {
      _quiet++;
      try
      {
        bool opened = false;
        foreach (TreeRow root in _roots)
          Reveal(root, ids, ref opened);
        if (opened)
          Rebuild();
        Apply(ids);
      }
      finally
      {
        _quiet--;
      }
      if (asPerson && SelectionChanged != null)
        SelectionChanged();
    }

    /// <summary>Every row a person could see by scrolling: the rows under closed rows are left out.</summary>
    public List<ShownRow> ShownRows()
    {
      var selected = new HashSet<string>(SelectedIds(), StringComparer.Ordinal);
      var rows = new List<ShownRow>();
      var items = _grid.DataStore as TreeGridItemCollection;
      if (items != null)
        Walk(items, 0, (item, depth) =>
        {
          TreeRow row = RowOf(item);
          if (row != null)
            rows.Add(new ShownRow { Row = row, Text = Words(row), Depth = depth, Selected = selected.Contains(row.Id) });
        });
      return rows;
    }

    // ---- Items ---------------------------------------------------------------------

    void Rebuild()
    {
      var items = new TreeGridItemCollection();
      foreach (TreeRow root in _roots)
        items.Add(Item(root));
      _grid.DataStore = items;
    }

    TreeGridItem Item(TreeRow row)
    {
      var item = new TreeGridItem { Tag = row, Values = Values(row), Expanded = IsOpen(row) };
      foreach (TreeRow child in row.Children)
        item.Children.Add(Item(child));
      return item;
    }

    object[] Values(TreeRow row) => new object[] { Picture(row), Words(row), row.Status };

    string Words(TreeRow row) => _compact ? row.Short : row.Text;

    /// <summary>A row's tooltip: everything about it in full, whatever the columns cut off.</summary>
    static string TipOf(object item)
    {
      TreeRow row = RowOf(item as ITreeGridItem);
      if (row == null)
        return null;
      return row.Status.Length == 0 ? row.Text : row.Text + "\n" + row.Status;
    }

    // ---- Columns -------------------------------------------------------------------

    /// <summary>Fits once the event that asked for it has run its course.</summary>
    void FitSoon()
    {
      if (_fitWaiting)
        return;
      _fitWaiting = true;
      Application.Instance.AsyncInvoke(() =>
      {
        _fitWaiting = false;
        // This runs from Rhino's own message loop, where nothing may be thrown.
        try
        {
          Fit();
        }
        catch (Exception ex)
        {
          RhinoApp.WriteLine("Assembly Mode: the tree could not be laid out. " + ex.Message);
        }
      });
    }

    /// <summary>
    /// Shares the width between the columns for the rows that are listed now, and
    /// changes between long and short mate rows when the room for them changes.
    /// </summary>
    void Fit()
    {
      // A tree whose panel was closed has no columns left to size.
      if (_grid.IsDisposed)
        return;
      var items = _grid.DataStore as TreeGridItemCollection;
      if (_width <= 0 || items == null)
        return;

      int available = _width - 2 - ScrollBarWidth;
      int status = MinimumStatusWidth;
      int longNames = 0;
      int shortNames = 0;
      Walk(items, 0, (item, depth) =>
      {
        TreeRow row = RowOf(item);
        if (row == null)
          return;
        int start = ArrowWidth + depth * LevelWidth + (row.Kind == RowKind.Root ? NoPictureWidth : PictureWidth);
        longNames = System.Math.Max(longNames, start + TextWidth(row.Text) + CellPadding);
        shortNames = System.Math.Max(shortNames, start + TextWidth(row.Short) + CellPadding);
        status = System.Math.Max(status, TextWidth(row.Status) + 2 * CellPadding);
      });

      bool compact = longNames + status > available;
      int wanted = System.Math.Max(compact ? shortNames : longNames, available - status);
      int name = System.Math.Max(MinimumNameWidth, System.Math.Min(wanted, available - MinimumStatusWidth));

      if (compact != _compact)
      {
        _compact = compact;
        List<string> selected = SelectedIds();
        _quiet++;
        try
        {
          Update(items, _roots);
          _grid.ReloadData();
          Apply(selected);
        }
        finally
        {
          _quiet--;
        }
      }
      if (_nameColumn.Width != name)
        _nameColumn.Width = name;
    }

    int TextWidth(string text)
    {
      if (string.IsNullOrEmpty(text))
        return 0;
      int width;
      if (_textWidths.TryGetValue(text, out width))
        return width;
      try
      {
        if (_font == null)
          _font = SystemFonts.Default();
        width = (int)System.Math.Ceiling(_font.MeasureString(text).Width);
      }
      catch (Exception)
      {
        // About six pixels a letter in the system's font.
        width = 6 * text.Length;
      }
      if (_textWidths.Count > 2000)
        _textWidths.Clear();
      _textWidths[text] = width;
      return width;
    }

    Image Picture(TreeRow row)
    {
      switch (row.Kind)
      {
        case RowKind.Component: return Icons.Row(row.Grounded ? "grounded" : "component", _dark);
        case RowKind.Mate: return Icons.Row("mate", _dark);
        default: return null;
      }
    }

    /// <summary>Puts new words and pictures on the items of rows that kept their places.</summary>
    void Update(TreeGridItemCollection items, List<TreeRow> rows)
    {
      for (int i = 0; i < rows.Count && i < items.Count; i++)
      {
        var item = items[i] as TreeGridItem;
        if (item == null)
          continue;
        item.Tag = rows[i];
        item.Values = Values(rows[i]);
        Update(item.Children, rows[i].Children);
      }
    }

    /// <summary>The rows' ids and nesting as one text: two sets of rows with the same shape differ only in what they say.</summary>
    static string Shape(List<TreeRow> rows)
    {
      var text = new System.Text.StringBuilder();
      foreach (TreeRow row in rows)
      {
        text.Append(row.Id).Append('(').Append(row.Kind == RowKind.Component && row.Grounded ? "g" : string.Empty);
        text.Append(Shape(row.Children)).Append(')');
      }
      return text.ToString();
    }

    static TreeRow RowOf(ITreeGridItem item)
    {
      var gridItem = item as TreeGridItem;
      return gridItem == null ? null : gridItem.Tag as TreeRow;
    }

    // ---- Open rows -----------------------------------------------------------------

    /// <summary>
    /// Opens every closed row that has one of the ids somewhere under it. Returns
    /// whether the row itself or anything under it is one of them.
    /// </summary>
    bool Reveal(TreeRow row, ICollection<string> ids, ref bool opened)
    {
      bool below = false;
      foreach (TreeRow child in row.Children)
      {
        if (Reveal(child, ids, ref opened))
          below = true;
      }
      if (below && !IsOpen(row))
      {
        _open[row.Id] = true;
        opened = true;
      }
      return below || ids.Contains(row.Id);
    }

    bool IsOpen(TreeRow row)
    {
      bool open;
      if (_open.TryGetValue(row.Id, out open))
        return open;
      // The two roots start open, so the components and the mates show at once.
      return row.Kind == RowKind.Root;
    }

    void Remember(ITreeGridItem item, bool open)
    {
      TreeRow row = RowOf(item);
      if (row != null)
        _open[row.Id] = open;
    }

    // ---- Selection -----------------------------------------------------------------

    void Apply(ICollection<string> ids)
    {
      var items = _grid.DataStore as TreeGridItemCollection;
      var indexes = new List<int>();
      if (items != null && ids.Count > 0)
      {
        int index = 0;
        Walk(items, 0, (item, depth) =>
        {
          TreeRow row = RowOf(item);
          if (row != null && ids.Contains(row.Id))
            indexes.Add(index);
          index++;
        });
      }

      if (indexes.Count == 0)
        _grid.UnselectAll();
      else
        _grid.SelectedRows = indexes;
    }

    /// <summary>Visits the rows in the order the control lists them, skipping what is under a closed row.</summary>
    static void Walk(TreeGridItemCollection items, int depth, Action<ITreeGridItem, int> visit)
    {
      foreach (ITreeGridItem entry in items)
      {
        visit(entry, depth);
        var item = entry as TreeGridItem;
        if (item != null && item.Expanded && item.Children.Count > 0)
          Walk(item.Children, depth + 1, visit);
      }
    }

    void OnMouseDown(object sender, MouseEventArgs e)
    {
      // A right-click on a row that is not selected selects it first, so the menu is
      // about the row under the cursor.
      if (e.Buttons != MouseButtons.Alternate)
        return;
      TreeGridCell cell = _grid.GetCellAt(e.Location);
      var item = cell == null ? null : cell.Item as TreeGridItem;
      TreeRow row = RowOf(item);
      if (row != null && !SelectedIds().Contains(row.Id))
        _grid.SelectedItem = item;
    }
  }
}
