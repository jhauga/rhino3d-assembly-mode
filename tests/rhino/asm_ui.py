# -*- coding: utf-8 -*-
"""
UI suite: the panel shows the demo assembly as the report has it, its buttons
and menus run the commands they name, the selection goes both ways between the
tree and the viewport, and the panel follows the document through undo, a new
model and a reopened one.

No case sends a key or a click. A control is pressed through the panel's own
Invoke, which does what a click on it does: it posts the control's macro. The
cases run in order on one document and build on each other.

The demo assembly here is the regression suite's, with a spare Block:2 held 5
from the Base's end face by Distance1, so the editor has a value to change.
"""

import json
import os
import re

import clr
import System
import Rhino

import asm_harness as h
import asm_model as m
import asm_smoke

SUITE = h.Suite("ui", "the panel's tree and buttons match the model and the commands")

G = Rhino.Geometry

# What the cases hand on to each other: component ids by name, and the spare's name.
U = {}

# Timers that must outlive the function that made them.
KEEP = []

MATE_ROWS = ["Coincident1", "Concentric1", "Parallel1", "Insert1", "Concentric2", "Coincident2", "Distance1"]


# ---- Helpers ----------------------------------------------------------------


def snapshot(ctx):
    """The scripting object's view of the panel, open or not."""
    return json.loads(str(ctx.api.PanelSnapshot()))


def shown(panel):
    """What the panel's own controls show now."""
    return json.loads(str(panel.Snapshot()))


def panel_of(ctx):
    return h.not_none(h.panel_instance(ctx), "the open panel")


def row(panel, row_id):
    for item in shown(panel)["rows"]:
        if item["id"] == row_id:
            return item
    return None


def status_of(panel, row_id):
    item = row(panel, row_id)
    return None if item is None else item["status"]


def selected_rows(panel):
    return [item["id"] for item in shown(panel)["rows"] if item["selected"]]


def selected_objects(doc):
    return sorted(str(obj.Id).lower() for obj in doc.Objects.GetSelectedObjects(False, False))


def component_row(component_id):
    return "component:" + str(component_id).lower()


def press(panel, control_id):
    h.ok(bool(panel.Invoke(control_id)), "the control %s could be pressed" % control_id)


def idle():
    return not bool(Rhino.Commands.Command.InCommand())


def flat(rows, depth=0, compact=False):
    """
    The rows of the snapshot's tree as (id, depth, text, status), a parent before
    its children. A narrow panel shows the short text: a mate's name alone.
    """
    result = []
    for item in rows:
        result.append((item["id"], depth, item["short"] if compact else item["text"], item["status"]))
        result.extend(flat(item["children"], depth + 1, compact))
    return result


def floating_panel(ctx, width, height):
    """
    A second panel on the active document in a window of its own, of a size the
    case chooses. Returns the window, the panel and a function that closes both.
    """
    import Eto.Forms as EF
    import Eto.Drawing as ED
    cls = h.not_none(h.plugin_type(ctx, h.PANEL_TYPE), "the panel's type")
    serial = System.UInt32(int(ctx.doc.RuntimeSerialNumber))
    panel = System.Activator.CreateInstance(cls, System.Array[System.Object]([serial]))
    form = EF.Form()
    form.Title = "Assembly Mode"
    form.ShowActivated = False
    form.ShowInTaskbar = False
    form.ClientSize = ED.Size(width, height)
    form.Content = panel

    def close():
        try:
            panel.PanelClosing(serial, False)
        finally:
            form.Close()

    form.Show()
    panel.PanelShown(serial, Rhino.UI.ShowPanelReason.Show)
    return form, panel, close


def check_toolbar(state, what):
    """Every button lies inside the panel, no two share a place, and the rows suit the width."""
    width = state["width"]
    bar = state["toolbar"]
    buttons = bar["buttons"]
    # The room inside the panel: its width less the space round it, and less a scroll bar when one shows.
    inner = state["inner"]
    h.ok(width - 16 - 20 <= inner <= width - 16, "%s: the room inside a width of %d is %d" % (what, width, inner))
    left = min(button["x"] for button in buttons)
    h.equal(bar["columns"], max(1, (inner - left + 4) // 32), "%s: buttons per row at a width of %d" % (what, width))
    for button in buttons:
        h.ok(button["x"] >= 0 and button["x"] + button["width"] <= inner,
             "%s: %s reaches %d in a width of %d" % (what, button["id"], button["x"] + button["width"], inner))
        h.equal((button["width"], button["height"]), (28, 28), "%s: the size of %s" % (what, button["id"]))
    places = set((button["x"], button["y"]) for button in buttons)
    h.equal(len(places), len(buttons), "%s: no two buttons share a place" % what)
    h.equal(bar["height"], max(button["y"] + button["height"] for button in buttons), "%s: the toolbar's height" % what)


# ---- The assembly and the panel ---------------------------------------------


@SUITE.case("the demo assembly is built in a new model and the panel opens on it")
def build_and_open(ctx):
    ctx.doc.Modified = False
    ctx.run("_-New _None")
    yield 3
    doc = ctx.doc

    U.clear()
    U.update(m.build_demo(ctx.api, doc))
    spare, spare_name = m.add_spare_block(ctx.api, doc, U["Block:1"], (120, 5, 0))
    U[spare_name] = spare
    U["spare"] = spare_name
    name = str(ctx.api.AddMate("Distance", "Base:1", "face:80,40,5", spare_name,
                               m.local(doc, spare, "face", 0, 22, 10), 5.0, "AntiAligned"))
    h.equal(name, "Distance1", "the distance mate (%s)" % ctx.api.LastMessage)
    h.ok(bool(ctx.api.Solve()), "the demo assembly solves")
    h.equal([item["name"] for item in m.report(ctx.api)["mates"]], MATE_ROWS, "the mates")
    yield 2

    if h.panel_visible():
        h.close_panel()
        yield h.until(lambda: not h.panel_visible(), 10, "the panel to close before the case")
    h.ok(snapshot(ctx)["panel"] is None, "the snapshot says the panel is closed")

    outcome = ctx.run("_AssemblyMode")
    h.equal(outcome["result"], "Success", "the AssemblyMode command")
    yield h.until(h.panel_visible, 10, "the panel to open")
    yield h.until(lambda: len(shown(panel_of(ctx))["rows"]) == 14, 10, "the panel to list the assembly")
    ctx.run("_Zoom _All _Extents")
    yield 2


@SUITE.case("the tree's rows and statuses are the report's")
def rows_match_report(ctx):
    snap = snapshot(ctx)
    report = m.report(ctx.api)
    model = m.model(ctx.api)

    h.equal(len(snap["tree"]), 2, "the tree has two roots")
    components, mates = snap["tree"]
    h.equal((components["id"], components["text"]), ("components", "Components (5)"), "the first root")
    h.equal((mates["id"], mates["text"]), ("mates", "Mates (7)"), "the second root")

    h.equal([(item["name"], item["status"]) for item in components["children"]],
            [(item["name"], item["status"]) for item in report["components"]], "the component rows")
    h.equal([(item["name"], item["status"]) for item in mates["children"]],
            [(item["name"], item["status"]) for item in report["mates"]], "the mate rows")
    h.equal([item["status"] for item in components["children"]],
            ["Grounded", "Fixed by mates", "3 free", "1 free", "1 free"], "the components' statuses")

    for entry in components["children"]:
        owner = entry["component"].lower()
        own = [item["name"] for item in model["mates"]
               if owner in (item["a"]["component"].lower(), item["b"]["component"].lower())]
        h.equal([child["name"] for child in entry["children"]], own, "the mates listed under " + entry["name"])
        h.equal(entry["grounded"], entry["name"] == "Base:1", "whether %s is grounded" % entry["name"])
        h.equal(entry["id"], component_row(entry["component"]), "the row id of " + entry["name"])
    h.equal(mates["children"][0]["text"], "Coincident1  Base:1, Block:1", "a mate row names its two components")
    h.equal(mates["children"][0]["short"], "Coincident1", "and in a narrow panel shows its name alone")

    h.equal(snap["summary"], "5 components, 7 mates, OK", "the summary")
    h.ok(re.match(r"^Solved, \d+(\.\d)? ms$", snap["status"]) is not None, "the status line: %r" % snap["status"])
    h.equal(snap["version"], "Assembly Mode " + str(ctx.api.Version), "the version line")
    h.equal((snap["modeOn"], snap["autoSolve"]), (True, True), "the mode and the footer's box")

    # What the open panel's own controls show: the same rows, the components closed.
    live = h.not_none(snap["panel"], "the open panel in the snapshot")
    expected = [entry for entry in flat(snap["tree"], 0, live["compact"]) if entry[1] <= 1]
    h.equal([(item["id"], item["depth"], item["text"], item["status"]) for item in live["rows"]], expected,
            "the rows the tree lists")
    h.equal(live["summary"], snap["summary"], "the header's summary")
    h.ok(re.match(r"^Solved, \d+(\.\d)? ms$", live["status"]) is not None, "the footer's status: %r" % live["status"])
    h.equal(live["version"], snap["version"], "the footer's version")
    h.equal((live["modeOn"], live["autoSolve"], live["listening"]), (True, True, True), "the panel's switches")
    h.equal(int(live["document"]), int(ctx.doc.RuntimeSerialNumber), "the panel's document")
    h.equal(live["editor"]["visible"], False, "the editor is hidden while no mate is selected")
    h.equal(live["menu"], [], "there is no menu while nothing is selected")


# ---- Toolbar ----------------------------------------------------------------


@SUITE.case("every toolbar button runs a registered command, and every command is reachable from the panel")
def toolbar_and_controls(ctx):
    snap = snapshot(ctx)
    own = set(str(name) for name in Rhino.PlugIns.PlugIn.GetEnglishCommandNames(System.Guid(h.PLUGIN_ID)))

    ids = [button["id"] for button in snap["toolbar"]]
    h.equal(len(ids), len(set(ids)), "the toolbar ids are unique")
    groups = []
    for button in snap["toolbar"]:
        if button["group"] not in groups:
            groups.append(button["group"])
    h.equal(groups, ["Components", "Mates", "Tools"], "the three groups, in order")

    reachable = set()
    for button in snap["toolbar"]:
        command = button["command"]
        h.ok(bool(Rhino.Commands.Command.IsCommand(command)), "%s is a command" % command)
        h.contains(own, command, "the plug-in's commands")
        h.equal(button["macro"], "_" + command, "the macro of " + button["id"])
        lines = button["tooltip"].split("\n")
        h.equal(lines[0], command, "the first line of the tooltip of " + button["id"])
        h.ok(len(lines) == 2 and len(lines[1]) > 10, "the tooltip of %s says what to pick" % button["id"])
        h.equal(button["icon"], "file", "where the picture of %s comes from" % button["id"])
        reachable.add(command)

    control_ids = [control["id"] for control in snap["controls"]]
    h.equal(len(control_ids), len(set(control_ids)), "the control ids are unique")
    for control in snap["controls"]:
        if control["command"] == "Zoom":
            h.contains(control["macro"], "_Zoom _Selected", "the macro of " + control["id"])
            continue
        h.contains(own, control["command"], "the plug-in's commands")
        h.contains(control["macro"], control["command"], "the macro of " + control["id"])
        reachable.add(control["command"])
    h.equal(sorted(reachable), sorted(asm_smoke.COMMANDS), "the commands the panel reaches")

    panel = panel_of(ctx)
    Rhino.RhinoApp.ClearCommandHistoryWindow()
    before = snap["macroCount"]
    press(panel, "tool-solve")
    yield h.until(lambda: "Assembly: Solved" in h.history(), 10, "AsmSolve to print its report")
    after = snapshot(ctx)
    h.equal((after["lastMacro"], after["macroCount"]), ("_AsmSolve", before + 1), "the macro the button ran")
    h.ok(not bool(panel.Invoke("tool-nothing")), "an id that is no control is refused")


@SUITE.case("a toolbar button cancels a command that is waiting, then runs its own")
def button_while_waiting(ctx):
    panel = panel_of(ctx)
    clr.AddReference("System.Windows.Forms")
    import System.Windows.Forms as WF

    pressed = []
    timer = WF.Timer()
    timer.Interval = 1200
    KEEP.append(timer)

    def fire(sender, args):
        timer.Stop()
        pressed.append(bool(Rhino.Commands.Command.InCommand()))
        pressed.append(bool(panel.Invoke("tool-solve")))

    timer.Tick += fire
    yield 2
    before = snapshot(ctx)["macroCount"]
    timer.Start()
    # _Line waits for its first point until the button's macro cancels it.
    ctx.run("_Line")
    yield h.until(lambda: snapshot(ctx)["macroCount"] == before + 1, 10, "the button's macro to run")
    yield h.until(lambda: "Assembly: Solved" in h.history(), 10, "AsmSolve to run once _Line was cancelled")
    h.equal(pressed, [True, True], "the button was pressed while _Line waited")
    h.ok(idle(), "no command is left waiting")
    h.equal(len([obj for obj in ctx.doc.Objects if obj.ObjectType == Rhino.DocObjects.ObjectType.Curve]), 0,
            "the cancelled _Line drew nothing")


@SUITE.case("the toolbar wraps to the panel's width and stays whole at 220 pixels")
def wraps(ctx):
    snap = snapshot(ctx)
    docked = h.not_none(snap["panel"], "the open panel")
    check_toolbar(docked, "docked")

    icons = snap["icons"]
    for key in ("strokeOnLight", "strokeOnDark", "accentOnLight", "accentOnDark", "fileStrokeOnLight", "fileStrokeOnDark"):
        h.ok(icons[key] >= 3.0, "the contrast %s is %.2f, below 3" % (key, icons[key]))
    ctx.log("        Rhino's dark mode: %r; the docked panel is %d wide with %d buttons in a row"
            % (icons["dark"], docked["width"], docked["toolbar"]["columns"]))

    # A second panel on the same document, in a window of its own that is 220 wide.
    import Eto.Drawing as ED
    form, narrow, close_form = floating_panel(ctx, 220, 640)
    try:
        yield 8
        state = shown(narrow)
        h.equal(state["width"], 220, "the narrow panel's width")
        check_toolbar(state, "at 220 pixels")
        h.equal(state["toolbar"]["columns"], 4, "buttons in a row at 220 pixels")
        h.equal(len(state["rows"]), 14, "the narrow panel lists the same rows")
        h.equal(state["summary"], snap["summary"], "the narrow panel's summary")
        h.equal(state["compact"], True, "at 220 pixels a mate row shows the mate's name alone")
        h.equal([item["text"] for item in state["rows"] if item["kind"] == "mate"], MATE_ROWS, "the mate rows at 220 pixels")
        h.ok(state["nameColumn"] <= state["inner"] - 48, "the status column keeps some room: the name column is %d of %d"
             % (state["nameColumn"], state["inner"]))
        h.capture_control(ctx, narrow, "ui-panel-220-%s.png" % ctx.runtime, "the panel 220 pixels wide")

        h.equal(int(narrow.SelectRows("mate:Distance1")), 1, "a mate row is selected in the narrow panel")
        yield 6
        state = shown(narrow)
        h.equal(state["editor"]["visible"], True, "the editor opens in the narrow panel")
        check_toolbar(state, "at 220 pixels with the editor open")
        h.capture_control(ctx, narrow, "ui-panel-220-editor-%s.png" % ctx.runtime,
                          "the panel 220 pixels wide with the mate editor open")
        narrow.SelectRows("")
        yield 2

        # Too short for everything: the panel scrolls, and the buttons still fit beside the scroll bar.
        form.ClientSize = ED.Size(220, 300)
        yield 8
        state = shown(narrow)
        check_toolbar(state, "at 220 by 300 pixels")
        h.capture_control(ctx, narrow, "ui-panel-220-short-%s.png" % ctx.runtime, "the panel 220 pixels wide and 300 high")

        # With room to spare, a mate row names its two components.
        form.ClientSize = ED.Size(380, 640)
        yield 8
        state = shown(narrow)
        h.equal(state["width"], 380, "the wide panel's width")
        check_toolbar(state, "at 380 pixels")
        h.equal(state["compact"], False, "at 380 pixels a mate row names its components")
        h.equal(row(narrow, "mate:Coincident1")["text"], "Coincident1  Base:1, Block:1", "a mate row at 380 pixels")
        h.capture_control(ctx, narrow, "ui-panel-380-%s.png" % ctx.runtime, "the panel 380 pixels wide")
    finally:
        close_form()
    yield 3
    h.equal(shown(panel_of(ctx))["listening"], True, "the docked panel still listens")


# ---- Selection --------------------------------------------------------------


@SUITE.case("selecting an object selects its row, and selecting a row selects the object")
def selection_both_ways(ctx):
    doc = ctx.doc
    panel = panel_of(ctx)
    block, pin, second = U["Block:1"], U["Pin:1"], U["Pin:2"]

    doc.Objects.UnselectAll()
    yield 3
    h.equal(selected_rows(panel), [], "no row is selected to begin with")

    doc.Objects.Select(System.Guid(block))
    yield h.until(lambda: selected_rows(panel) == [component_row(block)], 10, "Block:1's row to be selected")
    doc.Objects.Select(System.Guid(pin))
    yield h.until(lambda: selected_rows(panel) == [component_row(block), component_row(pin)], 10,
                  "the rows of Block:1 and Pin:1 to be selected")
    doc.Objects.UnselectAll()
    yield h.until(lambda: selected_rows(panel) == [], 10, "the rows to be unselected")

    # An object that is no component selects no row.
    loose = doc.Objects.AddLine(G.Point3d(0, -60, 0), G.Point3d(20, -60, 0))
    doc.Objects.Select(loose)
    yield 4
    h.equal(selected_rows(panel), [], "a loose curve selects no row")
    doc.Objects.Delete(loose, True)
    yield 2

    # The other way: rows to objects.
    h.equal(int(panel.SelectRows(component_row(second))), 1, "one row is selected")
    yield 2
    h.equal(selected_objects(doc), [second.lower()], "Pin:2 is selected in the viewport")
    h.equal(int(panel.SelectRows(component_row(block) + "," + component_row(pin))), 2, "two rows are selected")
    yield 2
    h.equal(selected_objects(doc), sorted([block.lower(), pin.lower()]), "Block:1 and Pin:1 are selected")

    # A mate row selects no object; it opens the editor and shows the mate's two references.
    h.equal(int(panel.SelectRows("mate:Distance1")), 1, "a mate row is selected")
    yield 2
    h.equal(selected_objects(doc), [], "a mate row selects no object")
    state = shown(panel)
    entry = m.mate(ctx.api, "Distance1")
    editor = state["editor"]
    h.equal((editor["visible"], editor["mate"], editor["title"]), (True, "Distance1", "Mate: Distance1"), "the editor")
    h.equal(editor["pair"], entry["a"] + "  to  " + entry["b"], "the editor's line about the two references")
    h.equal((editor["value"], editor["valueEnabled"]), ("5", True), "the editor's value")
    h.equal(editor["unit"], str(doc.GetUnitSystemName(True, False, True, True)), "the unit beside the value")
    h.equal((editor["align"], editor["alignEnabled"], editor["suppressed"]), ("Anti-aligned", True, False),
            "the editor's alignment and box")
    h.equal(state["highlight"], "Distance1", "the mate's references are drawn")

    # A mate without a value: the box is closed.
    panel.SelectRows("mate:Insert1")
    yield 2
    editor = shown(panel)["editor"]
    h.equal((editor["mate"], editor["value"], editor["valueEnabled"], editor["unit"]), ("Insert1", "0", True, editor["unit"]),
            "an Insert takes a value")
    panel.SelectRows("mate:Parallel1")
    yield 2
    editor = shown(panel)["editor"]
    h.equal((editor["mate"], editor["value"], editor["valueEnabled"], editor["unit"]), ("Parallel1", "", False, ""),
            "a Parallel takes no value")

    # Selecting a component in the viewport takes the selection from the mate.
    doc.Objects.Select(System.Guid(block))
    yield h.until(lambda: selected_rows(panel) == [component_row(block)], 10, "Block:1's row to take the selection")
    state = shown(panel)
    h.equal(state["editor"]["visible"], False, "the editor closes when a component is selected")
    h.equal(state["highlight"], "", "and the mate's references are no longer drawn")
    doc.Objects.UnselectAll()
    yield h.until(lambda: selected_rows(panel) == [], 10, "the rows to be unselected")


# ---- Menus ------------------------------------------------------------------


@SUITE.case("suppressing from the tree's menu changes the row's status, and the row stays selected")
def suppress_from_menu(ctx):
    panel = panel_of(ctx)
    block_row = component_row(U["Block:1"])
    row_id = "mate:Concentric1"

    panel.SelectRows(row_id)
    yield 2
    menu = shown(panel)["menu"]
    h.equal([(item["id"], item["text"], item["enabled"]) for item in menu],
            [("menu-edit", "Edit", True), ("menu-flip", "Flip", True),
             ("menu-suppress", "Suppress", True), ("menu-delete", "Delete", True)], "the menu of a mate")
    h.equal([item["macro"] for item in menu],
            ['_-AsmEditMate "Concentric1"', '_-AsmEditMate "Concentric1" _Flip=_Yes _Enter',
             '_-AsmSuppress "Concentric1" _State=_On _Enter', '_-AsmDeleteMate "Concentric1" _Enter'],
            "the menu's macros")

    press(panel, "menu-suppress")
    yield h.until(lambda: status_of(panel, row_id) == "Suppressed", 10, "the row to show Suppressed")
    h.equal(m.mate(ctx.api, "Concentric1")["status"], "Suppressed", "the report agrees")
    h.equal(status_of(panel, block_row), "2 free", "Block:1's row shows the freedom it gained")
    h.equal(status_of(panel, block_row), m.component(ctx.api, "Block:1")["status"], "as the report has it")
    h.equal(selected_rows(panel), [row_id], "the row is still selected after the refresh")
    state = shown(panel)
    h.equal(state["editor"]["suppressed"], True, "the editor's box is ticked")
    h.equal(state["menu"][2]["text"], "Unsuppress", "the menu now offers to bring it back")
    h.equal(snapshot(ctx)["lastMacro"], '_-AsmSuppress "Concentric1" _State=_On _Enter', "the macro the menu ran")

    press(panel, "menu-suppress")
    yield h.until(lambda: status_of(panel, row_id) == "Solved", 10, "the row to show Solved again")
    h.equal(status_of(panel, block_row), "Fixed by mates", "Block:1 is held again")

    # Two mates at once: one macro names both.
    panel.SelectRows("mate:Concentric1,mate:Parallel1")
    yield 2
    menu = shown(panel)["menu"]
    h.equal([(item["id"], item["enabled"]) for item in menu],
            [("menu-edit", False), ("menu-flip", False), ("menu-suppress", True), ("menu-delete", True)],
            "with two mates selected, Edit and Flip are closed")
    h.equal(menu[2]["macro"], '_-AsmSuppress "Concentric1" "Parallel1" _State=_On _Enter', "the macro for two mates")
    h.equal(shown(panel)["editor"]["visible"], False, "the editor shows one mate, not two")
    press(panel, "menu-suppress")
    yield h.until(lambda: (status_of(panel, "mate:Concentric1"), status_of(panel, "mate:Parallel1"))
                  == ("Suppressed", "Suppressed"), 10, "both rows to show Suppressed")
    press(panel, "menu-suppress")
    yield h.until(lambda: (status_of(panel, "mate:Concentric1"), status_of(panel, "mate:Parallel1"))
                  == ("Solved", "Solved"), 10, "both rows to show Solved again")

    # A mate and a component together have no menu in common.
    panel.SelectRows("mate:Concentric1," + block_row)
    yield 2
    h.equal(shown(panel)["menu"], [], "a mixed selection has no menu")
    panel.SelectRows("")
    yield 2


@SUITE.case("a component's own mate rows open, and stay open and selected through a refresh")
def nested_rows(ctx):
    panel = panel_of(ctx)
    block_row = component_row(U["Block:1"])
    nested = block_row + "/Concentric1"

    h.ok(row(panel, nested) is None, "the Block's own mates are closed to begin with")
    h.equal(int(panel.SelectRows(nested)), 1, "the row under Block:1 could be selected")
    yield 2
    state = shown(panel)
    under = [item["name"] for item in state["rows"] if item["id"].startswith(block_row + "/")]
    h.equal(under, ["Coincident1", "Concentric1", "Parallel1", "Insert1"], "the mates listed under Block:1")
    h.equal(row(panel, nested)["depth"], 2, "they sit one level under the component")
    h.equal(state["editor"]["mate"], "Concentric1", "a mate row under a component opens the editor too")

    press(panel, "editor-suppressed")
    yield h.until(lambda: status_of(panel, nested) == "Suppressed", 10, "the row under Block:1 to show Suppressed")
    h.equal(status_of(panel, "mate:Concentric1"), "Suppressed", "the same mate under Mates")
    h.equal(selected_rows(panel), [nested], "the row is still selected")
    press(panel, "editor-suppressed")
    yield h.until(lambda: status_of(panel, nested) == "Solved", 10, "the row to show Solved again")
    h.equal(len(shown(panel)["rows"]), 18, "Block:1's rows are still open")
    panel.SelectRows("")
    yield 2


# ---- The editor -------------------------------------------------------------


@SUITE.case("the editor changes a distance, refuses what is not a number, and follows undo")
def editor(ctx):
    doc = ctx.doc
    panel = panel_of(ctx)
    spare = U[U["spare"]]

    panel.SelectRows("mate:Distance1")
    yield 2
    h.ok(bool(panel.SetText("editor-value", "12.5")), "12.5 was typed into the value box")
    h.ok(bool(panel.Invoke("editor-apply")), "Apply ran")
    yield h.until(lambda: m.mate(ctx.api, "Distance1")["value"] == 12.5, 10, "the distance to change")
    yield h.until(lambda: shown(panel)["editor"]["value"] == "12.5", 10, "the editor to show the new distance")
    h.close(m.translation(doc, spare)[0], 92.5, 1e-6, "the spare block's x")
    h.equal(snapshot(ctx)["lastMacro"], '_-AsmEditMate "Distance1" _Value=12.5 _Enter', "the macro Apply ran")
    h.equal(status_of(panel, "mate:Distance1"), "Solved", "the row's status")

    count = snapshot(ctx)["macroCount"]
    panel.SetText("editor-value", "wide")
    h.ok(not bool(panel.Invoke("editor-apply")), "a word is not applied")
    h.contains(shown(panel)["editor"]["note"], "number", "the line under the fields")
    panel.SetText("editor-value", "12.5")
    h.ok(not bool(panel.Invoke("editor-apply")), "the value it already has is not applied again")
    h.contains(shown(panel)["editor"]["note"], "Nothing", "the line under the fields")
    h.equal(snapshot(ctx)["macroCount"], count, "neither ran a macro")

    press(panel, "menu-flip")
    yield h.until(lambda: m.mate(ctx.api, "Distance1")["value"] == -12.5, 10, "the distance to flip")
    yield h.until(lambda: shown(panel)["editor"]["value"] == "-12.5", 10, "the editor to show the flipped distance")
    h.close(m.translation(doc, spare)[0], 67.5, 1e-6, "the spare block is on the other side")

    ctx.run("_Undo")
    yield h.until(lambda: shown(panel)["editor"]["value"] == "12.5", 10, "the editor to follow the undo")
    h.equal(m.mate(ctx.api, "Distance1")["value"], 12.5, "the model after the undo")
    h.close(m.translation(doc, spare)[0], 92.5, 1e-6, "the spare block is back")
    h.equal(selected_rows(panel), ["mate:Distance1"], "the row is still selected")


@SUITE.case("the component menu grounds, zooms to and removes a component")
def component_menu(ctx):
    doc = ctx.doc
    panel = panel_of(ctx)
    name = U["spare"]
    spare = U[name]
    row_id = component_row(spare)

    panel.SelectRows(row_id)
    yield 2
    menu = shown(panel)["menu"]
    h.equal([(item["id"], item["text"], item["enabled"]) for item in menu],
            [("menu-ground", "Ground", True), ("menu-drag", "Drag", True),
             ("menu-remove", "Remove from assembly", True), ("menu-zoom", "Zoom to", True)], "the menu of a component")
    h.equal(menu[0]["macro"], "_SelNone _SelID %s _Enter _-AsmGround _State=_On _Enter" % spare.lower(),
            "the Ground macro")
    h.equal(menu[1]["macro"], "_AsmDrag", "the Drag macro")

    press(panel, "menu-ground")
    yield h.until(lambda: status_of(panel, row_id) == "Grounded", 20, "the row to show Grounded")
    h.ok(idle(), "no command is left waiting after Ground")
    h.equal(m.component(ctx.api, name)["grounded"], True, "the report agrees")
    menu = shown(panel)["menu"]
    h.equal((menu[0]["text"], menu[1]["enabled"]), ("Unground", False), "a grounded component is not dragged")
    press(panel, "menu-ground")
    yield h.until(lambda: status_of(panel, row_id) == "3 free", 20, "the row to show its freedom again")
    h.equal(m.component(ctx.api, name)["grounded"], False, "the report agrees")

    doc.Objects.UnselectAll()
    yield 3
    panel.SelectRows(row_id)
    yield 2
    press(panel, "menu-zoom")
    yield h.until(lambda: "_Zoom _Selected" in snapshot(ctx)["lastMacro"], 20, "the Zoom macro to run")
    yield 3
    h.ok(idle(), "no command is left waiting after Zoom to")
    h.equal(selected_objects(doc), [spare.lower()], "the component is the one selected")

    press(panel, "menu-remove")
    yield h.until(lambda: row(panel, row_id) is None, 20, "the row to go")
    h.ok(idle(), "no command is left waiting after Remove")
    h.ok(m.exists(doc, spare), "the block itself stays in the model")
    h.ok(m.mate(ctx.api, "Distance1") is None, "its mate went with it")
    h.equal(shown(panel)["summary"], "4 components, 6 mates, OK", "the summary")
    # The block is an ordinary block again; the later cases and pictures do without it.
    doc.Objects.Delete(System.Guid(spare), True)
    doc.Objects.UnselectAll()
    yield 3
    h.equal(shown(panel)["summary"], "4 components, 6 mates, OK", "deleting an ordinary block changes nothing")


# ---- Switches and keys ------------------------------------------------------


@SUITE.case("the mode switch and the footer's box run their commands")
def switches(ctx):
    panel = panel_of(ctx)

    press(panel, "auto-solve")
    yield h.until(lambda: m.model(ctx.api)["settings"]["autoSolve"] is False, 10, "solving after moves to go off")
    yield h.until(lambda: shown(panel)["autoSolve"] is False, 10, "the box to be clear")
    h.equal(snapshot(ctx)["lastMacro"], "_-AsmOptions _AutoSolve=_Off _Enter", "the macro the box ran")
    press(panel, "auto-solve")
    yield h.until(lambda: m.model(ctx.api)["settings"]["autoSolve"] is True, 10, "solving after moves to come back")
    yield h.until(lambda: shown(panel)["autoSolve"] is True, 10, "the box to be ticked")

    press(panel, "mode-switch")
    yield h.until(lambda: not bool(ctx.api.IsModeOn), 10, "assembly mode to go off")
    yield h.until(lambda: shown(panel)["modeOn"] is False, 10, "the switch to be clear")
    state = shown(panel)
    h.equal(state["summary"], "Assembly mode is off", "the summary while the mode is off")
    h.equal([item["text"] for item in state["rows"]], ["Components (0)", "Mates (0)"], "the tree while the mode is off")
    h.equal(snapshot(ctx)["lastMacro"], "_-AssemblyMode _Mode=_Off _Panel=_Keep _Enter", "the macro the switch ran")
    h.ok(h.panel_visible(), "the panel stays open")

    press(panel, "mode-switch")
    yield h.until(lambda: bool(ctx.api.IsModeOn), 10, "assembly mode to come back")
    yield h.until(lambda: shown(panel)["summary"] == "4 components, 6 mates, OK", 10, "the tree to come back")
    h.equal(shown(panel)["modeOn"], True, "the switch is ticked")


@SUITE.case("the Delete key's action deletes the selected mate, and undo brings its row back")
def delete_key(ctx):
    panel = panel_of(ctx)

    panel.SelectRows("mate:Parallel1")
    yield 2
    press(panel, "tree-delete-key")
    yield h.until(lambda: row(panel, "mate:Parallel1") is None, 10, "the row to go")
    h.ok(m.mate(ctx.api, "Parallel1") is None, "the mate is deleted")
    h.equal(snapshot(ctx)["lastMacro"], '_-AsmDeleteMate "Parallel1" _Enter', "the macro the key ran")
    h.equal(shown(panel)["editor"]["visible"], False, "the editor closes with its mate")
    h.equal(shown(panel)["highlight"], "", "and nothing is drawn for it")

    ctx.run("_Undo")
    yield h.until(lambda: status_of(panel, "mate:Parallel1") == "Solved", 10, "undo to bring the row back")
    h.equal(shown(panel)["summary"], "4 components, 6 mates, OK", "the summary")

    panel.SelectRows(component_row(U["Pin:1"]))
    yield 2
    h.ok(not bool(panel.Invoke("tree-delete-key")), "Delete on a component row deletes nothing")
    panel.SelectRows("")
    ctx.doc.Objects.UnselectAll()
    yield 3


# ---- Tools ------------------------------------------------------------------


@SUITE.case("the four tool buttons run their commands")
def tool_buttons(ctx):
    panel = panel_of(ctx)
    ctx.doc.Objects.UnselectAll()
    yield 2

    printing = [("tool-freedom", "_AsmDof", "Freedom: 4 components, 2 free movements in all."),
                ("tool-interference", "_AsmInterference", "No components interfere."),
                ("tool-bom", "_AsmBom", "Bill of materials: 3 parts, 4 components.")]
    for control, macro, words in printing:
        Rhino.RhinoApp.ClearCommandHistoryWindow()
        before = snapshot(ctx)["macroCount"]
        press(panel, control)
        yield h.until(lambda: words in h.history(), 15, "%s to print its report" % macro)
        after = snapshot(ctx)
        h.equal((after["lastMacro"], after["macroCount"]), (macro, before + 1), "the macro %s ran" % control)
        h.ok(idle(), "%s left no command waiting" % macro)

    # Explode turns round: one press spreads the components, the next brings them back.
    home = m.matrix(ctx.doc, U["Block:1"])
    press(panel, "tool-explode")
    yield h.until(lambda: bool(ctx.api.IsExploded), 15, "the assembly to explode")
    yield h.until(lambda: shown(panel)["summary"] == "4 components, 6 mates, exploded", 10,
                  "the summary to say the assembly is exploded")
    state = shown(panel)
    h.equal(sorted(set(item["status"] for item in state["rows"] if item["kind"] == "mate")), ["Paused"],
            "every mate row shows Paused")
    h.ok(m.largest_difference(m.matrix(ctx.doc, U["Block:1"]), home) > 1.0, "Block:1 moved away")
    h.equal(snapshot(ctx)["lastMacro"], "_AsmExplode", "the macro the button ran")

    press(panel, "tool-explode")
    yield h.until(lambda: not bool(ctx.api.IsExploded), 15, "the assembly to collapse")
    yield h.until(lambda: shown(panel)["summary"] == "4 components, 6 mates, OK", 10, "the summary to say OK again")
    h.ok(m.largest_difference(m.matrix(ctx.doc, U["Block:1"]), home) <= 1e-9, "Block:1 is back where it stood")
    h.equal(sorted(set(item["status"] for item in shown(panel)["rows"] if item["kind"] == "mate")), ["Solved"],
            "every mate row shows Solved again")


# ---- Pictures ---------------------------------------------------------------


@SUITE.case("pictures of the assembly, the assembly exploded, and the panel")
def pictures(ctx):
    doc = ctx.doc
    doc.Objects.UnselectAll()
    panel_of(ctx).SelectRows("")
    yield 2

    view = None
    for candidate in doc.Views:
        if candidate.ActiveViewport.IsPerspectiveProjection:
            view = candidate
            break
    view = h.not_none(view, "a perspective view")
    viewport = view.ActiveViewport
    shaded = Rhino.Display.DisplayModeDescription.FindByName("Shaded")
    if shaded is not None:
        viewport.DisplayMode = shaded

    def frame():
        """Looks at the whole assembly from the front, a little to the right and from above."""
        box = m.find(doc, U["Base:1"]).Geometry.GetBoundingBox(True)
        for name in ("Block:1", "Pin:1", "Pin:2"):
            box = G.BoundingBox.Union(box, m.find(doc, U[name]).Geometry.GetBoundingBox(True))
        viewport.SetCameraLocations(box.Center, box.Center + G.Vector3d(150, -190, 130))
        viewport.ZoomBoundingBox(box)
        doc.Views.Redraw()

    frame()
    yield 3
    h.not_none(h.capture_view(ctx, view, "ui-demo-assembled-%s.png" % ctx.runtime, "the demo assembly"),
               "the picture of the assembly")

    h.ok(bool(ctx.api.Explode(2.0)), "Explode: %s" % ctx.api.LastMessage)
    frame()
    yield 3
    h.not_none(h.capture_view(ctx, view, "ui-demo-exploded-%s.png" % ctx.runtime,
                              "the demo assembly exploded by a factor of 2"), "the picture of the exploded assembly")
    h.ok(bool(ctx.api.Collapse()), "Collapse: %s" % ctx.api.LastMessage)
    frame()
    yield 3

    # The panel 300 wide, with a mate in the editor.
    form, wide, close_form = floating_panel(ctx, 300, 700)
    try:
        yield 8
        h.equal(int(wide.SelectRows("mate:Insert1")), 1, "a mate row is selected")
        yield 6
        state = shown(wide)
        h.equal((state["width"], state["editor"]["mate"]), (300, "Insert1"), "the panel for the picture")
        check_toolbar(state, "at 300 pixels")
        h.not_none(h.capture_control(ctx, wide, "ui-docs-panel-%s.png" % ctx.runtime,
                                     "the panel on the demo assembly, 300 pixels wide, with a mate in the editor"),
                   "the picture of the panel")
        wide.SelectRows("")
        yield 2
    finally:
        close_form()
    yield 3
    doc.Objects.UnselectAll()


@SUITE.case("a panel closed with work still waiting does nothing later, and throws nothing")
def closed_with_work_waiting(ctx):
    import Eto.Drawing as ED
    form, extra, close_form = floating_panel(ctx, 260, 500)
    yield 6
    Rhino.RhinoApp.ClearCommandHistoryWindow()
    # Selecting a row and changing the width both put work off until the layout has
    # settled. The panel is closed before that work runs.
    h.equal(int(extra.SelectRows("mate:Insert1")), 1, "a row is selected in the extra panel")
    form.ClientSize = ED.Size(240, 480)
    close_form()
    yield 6
    h.ok("Assembly Mode:" not in h.history(), "the closed panel said nothing: %s" % h.history()[-300:])

    # A command makes Rhino run whatever is still waiting; nothing may come out of it.
    outcome = ctx.run("_-AsmOptions _AutoSolve=_On _Enter")
    yield 3
    h.equal(outcome["result"], "Success", "a command after the panel closed: %s" % outcome["printed"])
    h.ok("could not be laid out" not in outcome["printed"], "nothing was left to lay out")
    h.equal(shown(panel_of(ctx))["listening"], True, "the docked panel still listens")
    panel_of(ctx).SelectRows("")
    yield 2


# ---- Documents --------------------------------------------------------------


def follows(ctx):
    """True once the open panel belongs to the active document."""
    panel = h.panel_instance(ctx)
    return panel is not None and int(panel.DocumentSerialNumber) == int(ctx.doc.RuntimeSerialNumber)


@SUITE.case("the panel follows the document through a new model and a reopened one")
def survives_reopen(ctx):
    path = ctx.artifact_path("ui-saved-%s.3dm" % ctx.runtime)
    if os.path.exists(path):
        os.remove(path)
    before = snapshot(ctx)
    yield 2

    ctx.run('_-SaveAs "%s"' % path)
    yield 3
    h.ok(os.path.exists(path), "the model was saved")
    ctx.artifact(os.path.basename(path), "the demo assembly as the ui suite saved it")

    ctx.run("_-New _None")
    yield h.until(lambda: follows(ctx), 15, "the panel to follow the new model")
    yield 4
    h.ok(h.panel_visible(), "the panel is still open on the new model")
    state = shown(panel_of(ctx))
    h.equal((state["modeOn"], state["listening"]), (False, True), "the panel on a new model")
    h.equal([item["text"] for item in state["rows"]], ["Components (0)", "Mates (0)"], "its tree is empty")
    h.equal(state["summary"], "Assembly mode is off", "its summary")

    ctx.run('_-Open "%s"' % path)
    yield h.until(lambda: follows(ctx) and shown(panel_of(ctx))["summary"] == before["summary"], 20,
                  "the panel to show the reopened assembly")
    yield 3
    after = snapshot(ctx)
    h.equal(flat(after["tree"]), flat(before["tree"]), "the tree after reopening")
    live = h.not_none(after["panel"], "the open panel in the snapshot")
    h.equal([(item["id"], item["status"]) for item in live["rows"] if item["depth"] == 1],
            [(entry[0], entry[3]) for entry in flat(after["tree"]) if entry[1] == 1], "the open panel's rows")
    h.equal((live["modeOn"], live["listening"]), (True, True), "the panel on the reopened model")
    h.ok("could not be shown" not in h.history(), "the panel reported no failure")

    panel = panel_of(ctx)
    ctx.run("_Zoom _All _Extents")
    yield 3
    h.capture_control(ctx, panel, "ui-panel-%s.png" % ctx.runtime, "the panel on the demo assembly")
    panel.SelectRows("mate:Insert1")
    yield 4
    h.capture_control(ctx, panel, "ui-panel-editor-%s.png" % ctx.runtime,
                      "the panel on the demo assembly with a mate in the editor")
    panel.SelectRows("")
    yield 2
    ctx.doc.Modified = False
