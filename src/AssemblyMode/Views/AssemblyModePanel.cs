using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using AssemblyMode.Core.Model;
using AssemblyMode.Core.Runtime;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.UI;

namespace AssemblyMode.Views
{
  /// <summary>
  /// The dockable Assembly Mode panel.
  ///
  ///   [x] Assembly mode                      header: the mode switch and
  ///   4 components, 5 mates, OK              a one-line summary
  ///
  ///   Components  [Mk][Pl][Gr][Dr]           toolbar: three named groups whose
  ///   Mates       [Mt][Co][Cc][Di][An]       rows wrap to the panel's width
  ///               [Pa][Pe][Ta][In][Lk]
  ///   Tools       [So][Fr][If][Ex][Bm]
  ///               [Op]
  ///
  ///   Name                     Status        tree: components, each with its own
  ///   v Components (4)                       mates, then every mate
  ///       Base:1               Grounded
  ///     > Block:1              Fixed by mates
  ///   v Mates (5)
  ///       Coincident1  Base:1, Block:1  Solved
  ///
  ///   Mate: Distance1                        editor: shown while one mate is
  ///   Base:1 plane  to  Block:2 plane        selected
  ///   Value [ 12.5 ] mm
  ///   Align [Anti-aligned v]
  ///   [ ] Suppressed          [Apply]
  ///
  ///   [x] Solve after moves                  footer
  ///   Solved, 0.4 ms
  ///   Assembly Mode 1.0.0-alpha.0.0.0
  ///
  /// The panel only shows the assembly and starts commands. Everything it does to
  /// the assembly is a macro run through <see cref="PanelMacro"/>, so each action is
  /// a command with its own undo step and can be typed or scripted just the same.
  /// The parts sit on a 4 pixel grid: 8 pixels round the panel and between its
  /// parts, 4 between the lines of one part. The tree takes the height the other
  /// parts leave; in a panel too short to leave it any, the tree keeps a minimum
  /// height and the whole panel scrolls.
  ///
  /// Every control carries a stable <see cref="Control.ID"/> (see <see cref="Ids"/>),
  /// so the panel can be driven by id from a script, the way a web page is driven by
  /// element id: <see cref="Invoke"/> presses a control, <see cref="SelectRows"/>
  /// selects tree rows and <see cref="Snapshot"/> reports what the controls show.
  /// </summary>
  [System.Runtime.InteropServices.Guid("380f717c-aa57-4060-9c07-ed649a0d8a6e")]
  public class AssemblyModePanel : Panel, IPanel
  {
    /// <summary>The caption on the panel's tab and in the Panels menu.</summary>
    public const string Caption = "Assembly Mode";

    /// <summary>Control ids, stable across releases so scripts can find controls by name.</summary>
    public static class Ids
    {
      public const string ModeSwitch = "mode-switch";
      public const string Summary = "summary";
      public const string Toolbar = "toolbar";
      public const string Tree = "tree";
      public const string Editor = "editor";
      public const string EditorTitle = "editor-title";
      public const string EditorPair = "editor-pair";
      public const string EditorValue = "editor-value";
      public const string EditorUnit = "editor-unit";
      public const string EditorAlign = "editor-align";
      public const string EditorNote = "editor-note";
      public const string EditorSuppressed = "editor-suppressed";
      public const string EditorApply = "editor-apply";
      public const string AutoSolve = "auto-solve";
      public const string Status = "status";
      public const string Version = "version";

      /// <summary>The entries of the tree's menu for components.</summary>
      public const string MenuGround = "menu-ground";
      public const string MenuDrag = "menu-drag";
      public const string MenuRemove = "menu-remove";
      public const string MenuZoom = "menu-zoom";

      /// <summary>The entries of the tree's menu for mates.</summary>
      public const string MenuEdit = "menu-edit";
      public const string MenuFlip = "menu-flip";
      public const string MenuSuppress = "menu-suppress";
      public const string MenuDelete = "menu-delete";

      /// <summary>A double-click on a mate row, and the Delete key in the tree.</summary>
      public const string TreeActivate = "tree-activate";
      public const string TreeDeleteKey = "tree-delete-key";
    }

    /// <summary>One entry of the tree's menu.</summary>
    sealed class MenuEntry
    {
      public string Id;
      public string Text;
      public string Macro;
      public bool Enabled = true;
      public bool SeparatorBefore;
    }

    const int Pad = 8;
    const int LineGap = 4;

    static int _made;

    /// <summary>Tells this panel's waiting work from another panel's.</summary>
    readonly int _instance = ++_made;

    uint _docSerial;
    readonly CheckBox _modeSwitch;
    readonly Label _summary;
    readonly ToolbarRows _toolbar;
    readonly AssemblyTree _tree;
    readonly ContextMenu _menu;
    readonly MateEditor _editor;
    readonly CheckBox _autoSolve;
    readonly Label _status;
    readonly Label _version;
    readonly Scrollable _scroll;

    PanelView _view = PanelView.Empty(string.Empty);
    AssemblyDoc _watched;
    bool _dark;
    bool _arrangeWaiting;
    bool _closed;
    int _updating;
    int _selecting;

    public static Guid PanelId => typeof(AssemblyModePanel).GUID;

    public AssemblyModePanel(uint documentSerialNumber)
    {
      _docSerial = documentSerialNumber;
      if (_docSerial == 0 && RhinoDoc.ActiveDoc != null)
        _docSerial = RhinoDoc.ActiveDoc.RuntimeSerialNumber;
      _dark = Icons.DarkMode;

      _modeSwitch = new CheckBox
      {
        ID = Ids.ModeSwitch,
        Text = "Assembly mode",
        ToolTip = "AssemblyMode\nTurns assembly mode on or off for this model.",
      };
      _modeSwitch.CheckedChanged += (sender, e) =>
      {
        if (_updating == 0)
          Run(PanelMacro.Mode(_modeSwitch.Checked == true));
      };

      _summary = new Label { ID = Ids.Summary };

      _toolbar = new ToolbarRows(Ids.Toolbar, _dark, tool => Run(tool.Macro));

      _tree = new AssemblyTree(Ids.Tree, _dark);
      // The least it asks for. It is stretched to the panel's width and to the height
      // the other parts leave, so its columns never make the panel scroll sideways.
      _tree.Control.Size = new Size(AssemblyTree.MinimumWidth, AssemblyTree.MinimumHeight);
      _tree.SelectionChanged += () => AfterSelection(true);
      _tree.Activated += row =>
      {
        if (row.Kind == RowKind.Mate)
          Run(PanelMacro.EditMatePrompt(row.Name));
      };
      _tree.DeletePressed += () => DeleteSelectedMates();

      _menu = new ContextMenu();
      _menu.Opening += (sender, e) => FillMenu();
      _tree.Control.ContextMenu = _menu;

      _editor = new MateEditor(Run);

      _autoSolve = new CheckBox
      {
        ID = Ids.AutoSolve,
        Text = "Solve after moves",
        ToolTip = "AsmOptions\nSolves the mates again after Move, Rotate or the gumball moves a component.",
      };
      _autoSolve.CheckedChanged += (sender, e) =>
      {
        if (_updating == 0)
          Run(PanelMacro.AutoSolve(_autoSolve.Checked == true));
      };

      _status = new Label { ID = Ids.Status };

      _version = new Label
      {
        ID = Ids.Version,
        Text = VersionLine,
        TextColor = MutedText(),
      };

      var header = Lines(_modeSwitch, _summary);
      var footer = Lines(_autoSolve, _status, _version);

      // The editor brings its own space below it, so the footer sits right under
      // the tree while no mate is selected.
      var below = new StackLayout
      {
        Orientation = Orientation.Vertical,
        Spacing = 0,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        Items = { _editor.Control, footer },
      };

      _scroll = new Scrollable
      {
        Border = BorderType.None,
        ExpandContentWidth = true,
        ExpandContentHeight = true,
        Content = new StackLayout
        {
          Orientation = Orientation.Vertical,
          Padding = new Padding(Pad),
          Spacing = Pad,
          HorizontalContentAlignment = HorizontalAlignment.Stretch,
          Items =
          {
            header,
            _toolbar.Control,
            new StackLayoutItem(_tree.Control, true),
            below,
          },
        },
      };
      Content = _scroll;

      Show(_view);
    }

    /// <summary>A few lines of one part of the panel, each as wide as it needs to be.</summary>
    static StackLayout Lines(params Control[] controls)
    {
      var lines = new StackLayout
      {
        Orientation = Orientation.Vertical,
        Spacing = LineGap,
        HorizontalContentAlignment = HorizontalAlignment.Left,
      };
      foreach (Control control in controls)
        lines.Items.Add(control);
      return lines;
    }

    /// <summary>The colour of text that only informs, as Rhino's light or dark mode has it.</summary>
    static Color MutedText()
    {
      try
      {
        System.Drawing.Color colour = Rhino.ApplicationSettings.AppearanceSettings.GetPaintColor(
          Rhino.ApplicationSettings.PaintColor.TextDisabled);
        return Color.FromArgb(colour.R, colour.G, colour.B);
      }
      catch (Exception)
      {
        return SystemColors.DisabledText;
      }
    }

    /// <summary>The footer line: the product's name and the plug-in's version.</summary>
    public static string VersionLine => Caption + " " + AssemblyModePlugin.VersionText;

    /// <summary>The open panel for a document, or null when the panel is not open.</summary>
    public static AssemblyModePanel ForDocument(RhinoDoc doc)
      => doc == null ? null : Panels.GetPanel<AssemblyModePanel>(doc);

    /// <summary>The serial number of the document this panel shows.</summary>
    public uint DocumentSerialNumber => _docSerial;

    /// <summary>The text of the footer's version label, as the panel shows it.</summary>
    public string VersionLabelText => _version.Text;

    RhinoDoc Doc => _docSerial == 0 ? null : RhinoDoc.FromRuntimeSerialNumber(_docSerial);

    string RefreshKey => "panel-refresh:" + _instance;

    string SelectionKey => "panel-selection:" + _instance;

    // ---- Showing the assembly -----------------------------------------------------

    /// <summary>Looks at the document again and shows what is there.</summary>
    void Refresh()
    {
      RhinoDoc doc = Doc;
      if (doc == null || Gone)
        return;

      PanelView view;
      try
      {
        view = PanelView.Build(doc);
      }
      catch (Exception ex)
      {
        view = PanelView.Empty("The assembly could not be shown: " + ex.Message);
      }
      Show(view);
    }

    void Show(PanelView view)
    {
      _updating++;
      try
      {
        _view = view;
        _modeSwitch.Checked = view.ModeOn;
        _summary.Text = view.Summary;
        _autoSolve.Checked = view.AutoSolve;
        // A line with nothing to say keeps its height, so the footer does not jump.
        _status.Text = view.Status.Length == 0 ? " " : view.Status;
        _tree.Show(view.Roots);
      }
      finally
      {
        _updating--;
      }
      AfterSelection(false);
      ArrangeSoon();
    }

    /// <summary>A refresh once Rhino is idle and no command runs; a burst of changes leads to one.</summary>
    void RefreshSoon()
    {
      if (_watched != null)
        IdleQueue.Post(RefreshKey, Refresh);
    }

    void OnAssemblyChanged(AssemblyDoc state) => RefreshSoon();

    /// <summary>Posts a macro, and looks at the document again once it has run.</summary>
    void Run(string macro) => PanelMacro.Post(macro, RefreshSoon);

    /// <summary>
    /// The width the parts have to share: what the panel shows at once, less the
    /// space round it. A scroll bar at the side takes its width from this.
    /// </summary>
    int InnerWidth
    {
      get
      {
        int width = _scroll.ClientSize.Width;
        if (width <= 0)
          width = Width;
        return width - 2 * Pad;
      }
    }

    /// <summary>
    /// True once Rhino has closed the panel for good. Work that was put off until
    /// later can still arrive after that, and must then do nothing: a closed panel's
    /// controls are gone.
    /// </summary>
    bool Gone => _closed || IsDisposed;

    /// <summary>Lays the toolbar's rows and the tree's columns out for the panel's width.</summary>
    void Arrange()
    {
      if (Gone)
        return;
      int inner = InnerWidth;
      if (inner <= 0)
        return;
      _toolbar.Arrange(inner);
      _tree.Arrange(inner);
    }

    /// <summary>
    /// Arranges again once the layout has settled: showing the editor or wrapping
    /// the toolbar can bring a scroll bar in or take it away, and that changes the width.
    /// </summary>
    void ArrangeSoon()
    {
      if (_arrangeWaiting)
        return;
      _arrangeWaiting = true;
      Application.Instance.AsyncInvoke(() =>
      {
        _arrangeWaiting = false;
        // This runs from Rhino's own message loop, where nothing may be thrown.
        try
        {
          Arrange();
        }
        catch (Exception ex)
        {
          RhinoApp.WriteLine("Assembly Mode: the panel could not be laid out. " + ex.Message);
        }
      });
    }

    void UseTheme()
    {
      bool dark = Icons.DarkMode;
      if (dark == _dark)
        return;
      _dark = dark;
      _toolbar.UseTheme(dark);
      _tree.UseTheme(dark);
      _version.TextColor = MutedText();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
      base.OnSizeChanged(e);
      Arrange();
      ArrangeSoon();
    }

    protected override void OnShown(EventArgs e)
    {
      base.OnShown(e);
      Arrange();
      ArrangeSoon();
    }

    // ---- Selection ----------------------------------------------------------------

    /// <summary>
    /// Brings the editor, the highlight and, after a person's click, the viewport's
    /// selection in line with the rows selected in the tree.
    /// </summary>
    void AfterSelection(bool byPerson)
    {
      RhinoDoc doc = Doc;
      List<TreeRow> rows = _tree.SelectedRows();
      List<string> mates = MateNamesOf(rows);
      List<TreeRow> components = rows.Where(row => row.Kind == RowKind.Component).ToList();

      MateReport mate = mates.Count == 1 && components.Count == 0 ? _view.Mate(mates[0]) : null;
      _editor.Load(mate, doc == null ? string.Empty : doc.GetUnitSystemName(true, false, true, true));

      if (doc == null)
        return;
      if (mate != null)
        HighlightConduit.ShowMate(doc, mate.Name);
      else if (HighlightConduit.Showing.Length > 0)
        HighlightConduit.Clear(doc);

      // A command that is asking for objects keeps its own selection.
      if (byPerson && _view.ModeOn && !Rhino.Commands.Command.InCommand())
        SelectInViewport(doc, new HashSet<Guid>(components.Select(row => row.Component)));
      ArrangeSoon();
    }

    static List<string> MateNamesOf(List<TreeRow> rows)
    {
      var names = new List<string>();
      foreach (TreeRow row in rows)
      {
        if (row.Kind == RowKind.Mate && !names.Contains(row.Name, MateNames.Comparer))
          names.Add(row.Name);
      }
      return names;
    }

    /// <summary>Selects exactly these components in the viewport. Other objects keep their state.</summary>
    void SelectInViewport(RhinoDoc doc, HashSet<Guid> wanted)
    {
      _selecting++;
      try
      {
        bool changed = false;
        foreach (ComponentInfo component in ComponentTable.List(doc))
        {
          bool want = wanted.Contains(component.Id);
          bool has = component.Object.IsSelected(false) > 0;
          if (want == has)
            continue;
          doc.Objects.Select(component.Id, want);
          changed = true;
        }
        if (changed)
          doc.Views.Redraw();
      }
      finally
      {
        _selecting--;
      }
    }

    void OnObjectsSelected(object sender, Rhino.DocObjects.RhinoObjectSelectionEventArgs e)
      => SelectionChangedIn(e.Document);

    void OnAllDeselected(object sender, Rhino.DocObjects.RhinoDeselectAllObjectsEventArgs e)
      => SelectionChangedIn(e.Document);

    void SelectionChangedIn(RhinoDoc doc)
    {
      if (_selecting > 0 || _watched == null || doc == null || doc.RuntimeSerialNumber != _docSerial)
        return;
      IdleQueue.Post(SelectionKey, SelectRowsOfSelectedObjects);
    }

    /// <summary>
    /// Selects the rows of the components that are selected in the viewport. With no
    /// component selected there, a selected mate row stays selected.
    /// </summary>
    void SelectRowsOfSelectedObjects()
    {
      RhinoDoc doc = Doc;
      if (doc == null || Gone || !_view.ModeOn)
        return;

      var picked = new HashSet<string>(StringComparer.Ordinal);
      foreach (Rhino.DocObjects.RhinoObject obj in doc.Objects.GetSelectedObjects(false, false))
      {
        if (ComponentTable.IsComponent(obj))
          picked.Add(PanelView.ComponentRowId(obj.Id));
      }

      List<TreeRow> rows = _tree.SelectedRows();
      var current = new HashSet<string>(rows.Where(row => row.Kind == RowKind.Component).Select(row => row.Id), StringComparer.Ordinal);
      if (picked.SetEquals(current))
        return;

      ICollection<string> ids = picked.Count > 0
        ? (ICollection<string>)picked
        : rows.Where(row => row.Kind != RowKind.Component).Select(row => row.Id).ToList();
      _tree.Select(ids, false);
      AfterSelection(false);
    }

    // ---- The tree's menu ----------------------------------------------------------

    /// <summary>The menu for the rows that are selected: components, or mates, or nothing for a mix.</summary>
    List<MenuEntry> MenuEntries()
    {
      var entries = new List<MenuEntry>();
      List<TreeRow> rows = _tree.SelectedRows();
      List<TreeRow> components = rows.Where(row => row.Kind == RowKind.Component).ToList();
      List<TreeRow> mateRows = rows.Where(row => row.Kind == RowKind.Mate).ToList();
      List<string> mates = MateNamesOf(rows);

      if (components.Count > 0 && mates.Count == 0)
      {
        bool allGrounded = components.All(row => row.Grounded);
        List<string> ids = components.Select(row => row.Component.ToString("D")).ToList();
        entries.Add(new MenuEntry { Id = Ids.MenuGround, Text = allGrounded ? "Unground" : "Ground", Macro = PanelMacro.Ground(ids, !allGrounded) });
        entries.Add(new MenuEntry { Id = Ids.MenuDrag, Text = "Drag", Macro = PanelMacro.Typed("AsmDrag"), Enabled = components.Count == 1 && !components[0].Grounded });
        entries.Add(new MenuEntry { Id = Ids.MenuRemove, Text = "Remove from assembly", Macro = PanelMacro.Remove(ids) });
        entries.Add(new MenuEntry { Id = Ids.MenuZoom, Text = "Zoom to", Macro = PanelMacro.ZoomTo(ids), SeparatorBefore = true });
      }
      else if (mates.Count > 0 && components.Count == 0)
      {
        bool one = mates.Count == 1;
        bool allSuppressed = mateRows.All(row => row.Suppressed);
        entries.Add(new MenuEntry { Id = Ids.MenuEdit, Text = "Edit", Macro = PanelMacro.EditMatePrompt(mates[0]), Enabled = one });
        entries.Add(new MenuEntry { Id = Ids.MenuFlip, Text = "Flip", Macro = PanelMacro.Flip(mates[0]), Enabled = one && mateRows[0].MateType != MateType.Lock });
        entries.Add(new MenuEntry { Id = Ids.MenuSuppress, Text = allSuppressed ? "Unsuppress" : "Suppress", Macro = PanelMacro.Suppress(mates, allSuppressed ? "Off" : "On") });
        entries.Add(new MenuEntry { Id = Ids.MenuDelete, Text = "Delete", Macro = PanelMacro.DeleteMates(mates), SeparatorBefore = true });
      }
      return entries;
    }

    void FillMenu()
    {
      _menu.Items.Clear();
      foreach (MenuEntry entry in MenuEntries())
      {
        if (entry.SeparatorBefore)
          _menu.Items.Add(new SeparatorMenuItem());
        string macro = entry.Macro;
        var item = new ButtonMenuItem { ID = entry.Id, Text = entry.Text, Enabled = entry.Enabled };
        item.Click += (sender, e) => Run(macro);
        _menu.Items.Add(item);
      }
    }

    bool DeleteSelectedMates()
    {
      List<string> mates = MateNamesOf(_tree.SelectedRows());
      if (mates.Count == 0)
        return false;
      Run(PanelMacro.DeleteMates(mates));
      return true;
    }

    // ---- Driving the panel by id --------------------------------------------------

    /// <summary>
    /// Does what a click on a control does: a toolbar button, the mode switch, the
    /// footer's box, the editor's Apply or Suppressed, or an entry of the tree's menu
    /// for the selected rows. Returns false when there is no such control now or it
    /// is not enabled.
    /// </summary>
    public bool Invoke(string controlId)
    {
      if (string.IsNullOrEmpty(controlId))
        return false;
      if (_toolbar.Press(controlId))
        return true;

      switch (controlId)
      {
        case Ids.ModeSwitch:
          _modeSwitch.Checked = _modeSwitch.Checked != true;
          return true;
        case Ids.AutoSolve:
          _autoSolve.Checked = _autoSolve.Checked != true;
          return true;
        case Ids.EditorApply:
          return _editor.Apply();
        case Ids.EditorSuppressed:
          return _editor.ToggleSuppressed();
        case Ids.TreeDeleteKey:
          return DeleteSelectedMates();
        case Ids.TreeActivate:
          List<string> mates = MateNamesOf(_tree.SelectedRows());
          if (mates.Count != 1)
            return false;
          Run(PanelMacro.EditMatePrompt(mates[0]));
          return true;
      }

      foreach (MenuEntry entry in MenuEntries())
      {
        if (entry.Id != controlId)
          continue;
        if (!entry.Enabled)
          return false;
        Run(entry.Macro);
        return true;
      }
      return false;
    }

    /// <summary>
    /// Selects tree rows by their ids, separated by commas, as clicks on them would:
    /// the viewport's selection and the editor follow. Returns how many rows are
    /// then selected.
    /// </summary>
    public int SelectRows(string rowIdsCsv)
    {
      var ids = new List<string>();
      foreach (string part in (rowIdsCsv ?? string.Empty).Split(','))
      {
        if (part.Trim().Length > 0)
          ids.Add(part.Trim());
      }
      _tree.Select(ids, true);
      return _tree.SelectedIds().Count;
    }

    /// <summary>Types into the editor's value box, or picks its alignment.</summary>
    public bool SetText(string controlId, string text) => _editor.SetText(controlId, text);

    /// <summary>
    /// What the controls show now, as JSON: the header, the footer, every row the
    /// tree lists with its depth and whether it is selected, where each toolbar
    /// button sits, the editor, and the menu for the selected rows.
    /// </summary>
    public string Snapshot()
    {
      using (var stream = new MemoryStream())
      {
        using (var writer = new Utf8JsonWriter(stream))
        {
          writer.WriteStartObject();
          WriteTo(writer);
          writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
      }
    }

    void WriteTo(Utf8JsonWriter writer)
    {
      writer.WriteNumber("document", _docSerial);
      writer.WriteBoolean("listening", _watched != null);
      writer.WriteNumber("width", Width);
      writer.WriteNumber("height", Height);
      writer.WriteNumber("inner", InnerWidth);
      writer.WriteBoolean("dark", _dark);
      writer.WriteBoolean("modeOn", _modeSwitch.Checked == true);
      writer.WriteString("summary", _summary.Text ?? string.Empty);
      writer.WriteBoolean("autoSolve", _autoSolve.Checked == true);
      writer.WriteString("status", (_status.Text ?? string.Empty).Trim());
      writer.WriteString("version", _version.Text ?? string.Empty);

      writer.WriteStartArray("rows");
      foreach (ShownRow shown in _tree.ShownRows())
      {
        writer.WriteStartObject();
        writer.WriteString("id", shown.Row.Id);
        writer.WriteString("kind", shown.Row.KindWord);
        writer.WriteString("text", shown.Text);
        writer.WriteString("name", shown.Row.Name);
        writer.WriteString("status", shown.Row.Status);
        writer.WriteNumber("depth", shown.Depth);
        writer.WriteBoolean("selected", shown.Selected);
        writer.WriteEndObject();
      }
      writer.WriteEndArray();

      writer.WriteBoolean("compact", _tree.Compact);
      writer.WriteNumber("nameColumn", _tree.NameColumnWidth);

      writer.WriteStartObject("toolbar");
      writer.WriteNumber("columns", _toolbar.Columns);
      writer.WriteNumber("usedWidth", _toolbar.UsedWidth);
      writer.WriteNumber("height", _toolbar.Height);
      writer.WriteStartArray("buttons");
      foreach (ToolButton tool in ToolbarModel.Buttons)
      {
        Rectangle bounds = _toolbar.BoundsOf(tool.Id);
        writer.WriteStartObject();
        writer.WriteString("id", tool.Id);
        writer.WriteNumber("x", bounds.X);
        writer.WriteNumber("y", bounds.Y);
        writer.WriteNumber("width", bounds.Width);
        writer.WriteNumber("height", bounds.Height);
        writer.WriteEndObject();
      }
      writer.WriteEndArray();
      writer.WriteEndObject();

      writer.WriteStartObject("editor");
      _editor.WriteTo(writer);
      writer.WriteEndObject();

      writer.WriteStartArray("menu");
      foreach (MenuEntry entry in MenuEntries())
      {
        writer.WriteStartObject();
        writer.WriteString("id", entry.Id);
        writer.WriteString("text", entry.Text);
        writer.WriteString("macro", entry.Macro);
        writer.WriteBoolean("enabled", entry.Enabled);
        writer.WriteEndObject();
      }
      writer.WriteEndArray();

      writer.WriteString("highlight", HighlightConduit.Showing);
    }

    /// <summary>
    /// What the panel shows for a document, as JSON, whether the panel is open or
    /// not: the header, the footer, the tree, every toolbar button with its tooltip
    /// and macro, the other controls with the macros they run, the pictures' colours,
    /// and under "panel" the open panel's own controls, or null.
    /// </summary>
    internal static string SnapshotJson(RhinoDoc doc)
    {
      PanelView view = PanelView.Build(doc);
      using (var stream = new MemoryStream())
      {
        using (var writer = new Utf8JsonWriter(stream))
        {
          writer.WriteStartObject();
          view.WriteTo(writer);
          writer.WriteString("version", VersionLine);

          writer.WriteStartArray("toolbar");
          foreach (ToolButton tool in ToolbarModel.Buttons)
          {
            writer.WriteStartObject();
            writer.WriteString("id", tool.Id);
            writer.WriteString("group", tool.Group);
            writer.WriteString("label", tool.Label);
            writer.WriteString("command", tool.Command);
            writer.WriteString("tooltip", tool.ToolTip);
            writer.WriteString("macro", tool.Macro);
            writer.WriteString("icon", Icons.HasFile(tool.Command) ? "file" : "drawn");
            writer.WriteEndObject();
          }
          writer.WriteEndArray();

          writer.WriteStartArray("controls");
          WriteControls(writer);
          writer.WriteEndArray();

          writer.WriteStartObject("icons");
          writer.WriteBoolean("dark", Icons.DarkMode);
          writer.WriteString("lightPanel", Icons.Hex(Icons.LightPanel));
          writer.WriteString("darkPanel", Icons.Hex(Icons.DarkPanel));
          writer.WriteString("lightStroke", Icons.Hex(Icons.Stroke(false)));
          writer.WriteString("darkStroke", Icons.Hex(Icons.Stroke(true)));
          writer.WriteString("lightAccent", Icons.Hex(Icons.Accent(false)));
          writer.WriteString("darkAccent", Icons.Hex(Icons.Accent(true)));
          writer.WriteNumber("strokeOnLight", Icons.Contrast(Icons.Stroke(false), Icons.LightPanel));
          writer.WriteNumber("strokeOnDark", Icons.Contrast(Icons.Stroke(true), Icons.DarkPanel));
          writer.WriteNumber("accentOnLight", Icons.Contrast(Icons.Accent(false), Icons.LightPanel));
          writer.WriteNumber("accentOnDark", Icons.Contrast(Icons.Accent(true), Icons.DarkPanel));
          writer.WriteString("fileStroke", Icons.Hex(Icons.FileStroke));
          writer.WriteNumber("fileStrokeOnLight", Icons.Contrast(Icons.FileStroke, Icons.LightPanel));
          writer.WriteNumber("fileStrokeOnDark", Icons.Contrast(Icons.FileStroke, Icons.DarkPanel));
          writer.WriteEndObject();

          writer.WriteString("lastMacro", PanelMacro.Last);
          writer.WriteNumber("macroCount", PanelMacro.Count);

          AssemblyModePanel open = Panels.IsPanelVisible(PanelId) ? ForDocument(doc) : null;
          if (open == null)
          {
            writer.WriteNull("panel");
          }
          else
          {
            writer.WriteStartObject("panel");
            open.WriteTo(writer);
            writer.WriteEndObject();
          }
          writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
      }
    }

    /// <summary>
    /// The controls that are not toolbar buttons, each with the command it runs and
    /// its macro. A mate's name and a component's id are written as patterns.
    /// </summary>
    static void WriteControls(Utf8JsonWriter writer)
    {
      string[] mate = { PanelMacro.AnyMate };
      string[] component = { PanelMacro.AnyComponent };
      WriteControl(writer, Ids.ModeSwitch, "AssemblyMode", PanelMacro.Mode(true));
      WriteControl(writer, Ids.AutoSolve, "AsmOptions", PanelMacro.AutoSolve(true));
      WriteControl(writer, Ids.EditorApply, "AsmEditMate", PanelMacro.EditMate(PanelMacro.AnyMate, 12.5, null));
      WriteControl(writer, Ids.EditorSuppressed, "AsmSuppress", PanelMacro.Suppress(mate, "On"));
      WriteControl(writer, Ids.TreeActivate, "AsmEditMate", PanelMacro.EditMatePrompt(PanelMacro.AnyMate));
      WriteControl(writer, Ids.TreeDeleteKey, "AsmDeleteMate", PanelMacro.DeleteMates(mate));
      WriteControl(writer, Ids.MenuGround, "AsmGround", PanelMacro.Ground(component, true));
      WriteControl(writer, Ids.MenuDrag, "AsmDrag", PanelMacro.Typed("AsmDrag"));
      WriteControl(writer, Ids.MenuRemove, "AsmRemove", PanelMacro.Remove(component));
      WriteControl(writer, Ids.MenuZoom, "Zoom", PanelMacro.ZoomTo(component));
      WriteControl(writer, Ids.MenuEdit, "AsmEditMate", PanelMacro.EditMatePrompt(PanelMacro.AnyMate));
      WriteControl(writer, Ids.MenuFlip, "AsmEditMate", PanelMacro.Flip(PanelMacro.AnyMate));
      WriteControl(writer, Ids.MenuSuppress, "AsmSuppress", PanelMacro.Suppress(mate, "On"));
      WriteControl(writer, Ids.MenuDelete, "AsmDeleteMate", PanelMacro.DeleteMates(mate));
    }

    static void WriteControl(Utf8JsonWriter writer, string id, string command, string macro)
    {
      writer.WriteStartObject();
      writer.WriteString("id", id);
      writer.WriteString("command", command);
      writer.WriteString("macro", macro);
      writer.WriteEndObject();
    }

    // ---- IPanel -------------------------------------------------------------------
    //
    // The panel listens only while it is shown: it starts in PanelShown and stops in
    // PanelHidden and PanelClosing.

    void StartListening()
    {
      if (_watched != null)
        return;
      RhinoDoc doc = Doc;
      if (doc == null)
        return;

      _watched = AssemblyDoc.For(doc);
      _watched.Changed += OnAssemblyChanged;
      RhinoDoc.SelectObjects += OnObjectsSelected;
      RhinoDoc.DeselectObjects += OnObjectsSelected;
      RhinoDoc.DeselectAllObjects += OnAllDeselected;
      RhinoDoc.CloseDocument += OnDocumentClosed;
    }

    /// <summary>A panel whose document is gone has nothing left to listen to, or to show.</summary>
    void OnDocumentClosed(object sender, DocumentEventArgs e)
    {
      if (e.DocumentSerialNumber != _docSerial)
        return;
      _closed = true;
      StopListening();
    }

    void StopListening()
    {
      if (_watched == null)
        return;
      _watched.Changed -= OnAssemblyChanged;
      _watched = null;
      RhinoDoc.SelectObjects -= OnObjectsSelected;
      RhinoDoc.DeselectObjects -= OnObjectsSelected;
      RhinoDoc.DeselectAllObjects -= OnAllDeselected;
      RhinoDoc.CloseDocument -= OnDocumentClosed;
      IdleQueue.Cancel(RefreshKey);
      IdleQueue.Cancel(SelectionKey);

      // The mate that was being looked at is no longer on show.
      if (HighlightConduit.Showing.Length > 0)
        HighlightConduit.Clear(Doc);
    }

    public void PanelShown(uint documentSerialNumber, ShowPanelReason reason)
    {
      try
      {
        if (IsDisposed)
          return;
        // Rhino shows a panel again after it said it was closing it, when the
        // panel's tab is brought back.
        _closed = false;
        if (documentSerialNumber != 0 && documentSerialNumber != _docSerial)
        {
          StopListening();
          _docSerial = documentSerialNumber;
        }
        StartListening();
        UseTheme();
        Arrange();
        Refresh();
      }
      catch (Exception ex)
      {
        RhinoApp.WriteLine("Assembly Mode: the panel could not be shown. " + ex.Message);
      }
    }

    public void PanelHidden(uint documentSerialNumber, ShowPanelReason reason) => StopListening();

    public void PanelClosing(uint documentSerialNumber, bool onCloseDocument)
    {
      _closed = true;
      StopListening();
    }
  }
}
