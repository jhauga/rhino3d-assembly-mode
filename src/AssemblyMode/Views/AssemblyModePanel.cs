using System;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.UI;

namespace AssemblyMode.Views
{
  /// <summary>
  /// The dockable Assembly Mode panel.
  ///
  ///   [ ] Assembly mode
  ///   0 components, 0 mates
  ///   Name                           Status
  ///   Components (0)
  ///   Mates (0)
  ///   Assembly Mode 1.0.0-alpha.0.0.0
  ///
  /// The header holds the mode switch and a one-line summary of the assembly, the tree
  /// lists the components and the mates, and the footer shows the plug-in's version.
  ///
  /// Every control carries a stable <see cref="Control.ID"/> (see the Ids class) so the
  /// panel can be driven by id from a script, the way a web page is driven by element id.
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
      public const string Tree = "tree";
      public const string Version = "version";
    }

    readonly uint _docSerial;
    readonly CheckBox _modeSwitch;
    readonly Label _summary;
    readonly TreeGridView _tree;
    readonly Label _version;

    public static Guid PanelId => typeof(AssemblyModePanel).GUID;

    public AssemblyModePanel(uint documentSerialNumber)
    {
      _docSerial = documentSerialNumber;

      // Nothing can be switched yet, so the control shows the state and stays disabled.
      _modeSwitch = new CheckBox
      {
        ID = Ids.ModeSwitch,
        Text = "Assembly mode",
        Checked = false,
        Enabled = false,
        ToolTip = "Turns assembly mode on or off for this model",
      };

      _summary = new Label
      {
        ID = Ids.Summary,
        Text = SummaryText(0, 0),
      };

      _tree = new TreeGridView
      {
        ID = Ids.Tree,
        ShowHeader = true,
        AllowMultipleSelection = false,
      };
      _tree.Columns.Add(new GridColumn { HeaderText = "Name", DataCell = new TextBoxCell(0), Expand = true });
      _tree.Columns.Add(new GridColumn { HeaderText = "Status", DataCell = new TextBoxCell(1), Width = 72 });
      _tree.DataStore = EmptyTree();

      _version = new Label
      {
        ID = Ids.Version,
        Text = VersionLine,
        TextColor = SystemColors.DisabledText,
      };

      var layout = new DynamicLayout { DefaultSpacing = new Size(8, 8), Padding = new Padding(8) };
      // Two header lines, so neither is cut short while the panel is narrow.
      layout.AddSeparateRow(_modeSwitch, null);
      layout.AddSeparateRow(_summary, null);
      layout.Add(_tree, xscale: true, yscale: true);
      layout.AddSeparateRow(_version, null);
      Content = layout;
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

    static string SummaryText(int components, int mates)
      => components + (components == 1 ? " component, " : " components, ")
       + mates + (mates == 1 ? " mate" : " mates");

    /// <summary>The two roots of the tree, with nothing under them.</summary>
    static TreeGridItemCollection EmptyTree()
    {
      return new TreeGridItemCollection
      {
        new TreeGridItem { Values = new object[] { "Components (0)", string.Empty }, Expanded = true },
        new TreeGridItem { Values = new object[] { "Mates (0)", string.Empty }, Expanded = true },
      };
    }

    // ---- IPanel -----------------------------------------------------------------

    public void PanelShown(uint documentSerialNumber, ShowPanelReason reason) { }

    public void PanelHidden(uint documentSerialNumber, ShowPanelReason reason) { }

    public void PanelClosing(uint documentSerialNumber, bool onCloseDocument) { }
  }
}
