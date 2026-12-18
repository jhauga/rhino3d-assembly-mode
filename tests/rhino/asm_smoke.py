# -*- coding: utf-8 -*-
"""
Smoke suite: the plugin loads at startup from the build output, its commands
are registered and belong to it alone, the scripting object answers, the panel
opens and closes, and the version is the same in every place it is written.
"""

import os
import re

import System
import Rhino

import asm_harness as h

SUITE = h.Suite("smoke", "the plugin loads and registers")

# Every command the plugin registers. A command added to the plugin is added here.
COMMANDS = ["AssemblyMode", "AsmMakeComponent", "AsmPlace", "AsmRemove", "AsmGround", "AsmSolve",
            "AsmMate", "AsmCoincident", "AsmConcentric", "AsmDistance", "AsmAngle", "AsmParallel",
            "AsmPerpendicular", "AsmTangent", "AsmInsert", "AsmLock", "AsmEditMate", "AsmSuppress",
            "AsmDeleteMate", "AsmDrag", "AsmOptions", "AsmDof", "AsmInterference", "AsmExplode", "AsmBom"]

CSPROJ_VERSION_RE = re.compile(r"<Version>([^<]+)</Version>")
MANIFEST_VERSION_RE = re.compile(r"^version:\s*(\S+)\s*$", re.MULTILINE)
CHANGELOG_VERSION_RE = re.compile(r"^## \[([^\]]+)\]", re.MULTILINE)


def first(pattern, text, what):
    match = pattern.search(text)
    h.ok(match is not None, "no version found in " + what)
    return match.group(1).strip()


def same_path(a, b):
    return os.path.normcase(os.path.normpath(a)) == os.path.normcase(os.path.normpath(b))


def plugin_guid():
    return System.Guid(h.PLUGIN_ID)


@SUITE.case("the plugin loaded at startup from the build output")
def loaded_at_startup(ctx):
    info = h.not_none(Rhino.PlugIns.PlugIn.GetPlugInInfo(plugin_guid()), "plugin info")
    h.ok(bool(info.IsLoaded), "the plugin is loaded")
    h.ok(not ctx.state.get("loaded_by_hand"), "Rhino loaded the plugin itself at startup")
    h.equal(str(info.PlugInLoadTime), "AtStartup", "load time")
    h.equal(str(info.Name), h.PLUGIN_NAME, "plugin name")
    built = os.environ.get("_ASM_RHP")
    if built:
        loaded_from = str(Rhino.PlugIns.PlugIn.PathFromId(plugin_guid()))
        h.ok(same_path(loaded_from, built),
             "the plugin loaded from %s, not from the build output %s" % (loaded_from, built))


@SUITE.case("Rhino runs on the requested .NET runtime")
def runtime_matches(ctx):
    framework = str(System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription)
    expected = {"net8": ".NET 8.", "net10": ".NET 10."}.get(ctx.runtime)
    if expected is not None:
        h.ok(framework.startswith(expected), "the runtime is %s, asked for %s" % (framework, ctx.runtime))


@SUITE.case("every command is registered and belongs to this plugin")
def commands_registered(ctx):
    own = [str(name) for name in Rhino.PlugIns.PlugIn.GetEnglishCommandNames(plugin_guid())]
    for name in COMMANDS:
        h.ok(bool(Rhino.Commands.Command.IsValidCommandName(name)), name + " is a valid command name")
        h.ok(bool(Rhino.Commands.Command.IsCommand(name)), name + " is a command")
        h.contains(own, name, "the plugin's commands")
    h.equal(sorted(own), sorted(COMMANDS), "the plugin registers exactly the listed commands")


@SUITE.case("no other installed plug-in registers a command of the same name")
def no_command_collisions(ctx):
    ours = plugin_guid()
    wanted = set(name.lower() for name in COMMANDS)
    clashes = []
    checked = 0
    for entry in Rhino.PlugIns.PlugIn.GetInstalledPlugIns():
        if entry.Key == ours:
            continue
        checked += 1
        try:
            names = Rhino.PlugIns.PlugIn.GetEnglishCommandNames(entry.Key)
        except Exception:
            continue
        for name in names or []:
            if str(name).lower() in wanted:
                clashes.append("%s (%s)" % (name, entry.Value))
    h.ok(checked > 0, "other installed plug-ins were found to compare with")
    h.equal(clashes, [], "commands another plug-in also registers")


@SUITE.case("the scripting object answers")
def script_object(ctx):
    version = str(ctx.api.Version)
    h.ok(len(version) > 0, "Version is not empty")
    by_id = h.not_none(Rhino.RhinoApp.GetPlugInObject(plugin_guid()), "the scripting object by plug-in id")
    h.equal(str(by_id.Version), version, "Version through the plug-in id")
    h.equal(str(ctx.plugin.GetPlugInObject().Version), version, "Version through PlugIn.GetPlugInObject")


@SUITE.case("the panel is registered under its id and opens and closes")
def panel_opens_and_closes(ctx):
    if h.panel_visible():
        h.close_panel()
        yield h.until(lambda: not h.panel_visible(), 10, "the panel to close before the case")

    outcome = ctx.run("_AssemblyMode")
    h.ok(outcome["ran"], "the AssemblyMode command ran")
    h.equal(outcome["result"], "Success", "the AssemblyMode command's result")
    yield h.until(h.panel_visible, 10, "the panel to open")

    open_ids = [str(guid).lower() for guid in Rhino.UI.Panels.GetOpenPanelIds()]
    h.contains(open_ids, h.PANEL_ID, "the open panel ids")
    panel = h.not_none(h.panel_instance(ctx), "the panel of the active document")
    h.equal(str(panel.GetType().FullName), h.PANEL_TYPE, "the panel's type")
    h.equal(str(panel.GetType().GUID).lower(), h.PANEL_ID, "the panel type's id")
    h.equal(int(panel.DocumentSerialNumber), int(ctx.doc.RuntimeSerialNumber), "the panel's document")
    h.equal(str(panel.VersionLabelText), "Assembly Mode " + str(ctx.api.Version), "the panel's version line")
    yield 2
    h.capture_control(ctx, panel, "smoke-panel-%s.png" % ctx.runtime, "the panel as the smoke suite opened it")

    h.close_panel()
    yield h.until(lambda: not h.panel_visible(), 10, "the panel to close")


@SUITE.case("the version is the same in every place it is written")
def version_everywhere(ctx):
    project = h.read_text(os.path.join(ctx.root, "src", "AssemblyMode", "AssemblyMode.csproj"))
    expected = first(CSPROJ_VERSION_RE, project, "AssemblyMode.csproj")

    found = {}
    found["manifest.yml"] = first(MANIFEST_VERSION_RE,
                                  h.read_text(os.path.join(ctx.root, "manifest.yml")), "manifest.yml")
    found["CHANGELOG.md"] = first(CHANGELOG_VERSION_RE,
                                  h.read_text(os.path.join(ctx.root, "CHANGELOG.md")), "CHANGELOG.md")
    found["script object"] = str(ctx.api.Version)
    line = str(h.static_property(ctx, h.PANEL_TYPE, "VersionLine"))
    found["panel footer"] = line[len("Assembly Mode "):] if line.startswith("Assembly Mode ") else line

    wrong = dict((place, value) for place, value in found.items() if value != expected)
    h.equal(wrong, {}, "places whose version is not %s" % expected)
