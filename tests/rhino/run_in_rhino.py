# -*- coding: utf-8 -*-
"""
Entry point Rhino runs for the in-Rhino test suites.

Launched by tests/run-tests.ps1 as:

    Rhino.exe "<copy of a template>.3dm" /nosplash /netcore-8 /runscript="-_RunPythonScript <this file>"

It finds the plugin (it loads at startup), sets the plugin's saved settings
aside, notes whether the panel was open, maximizes Rhino's window and hands
the suites to a timer-driven runner, then returns so the cases run outside any
command. When the last case is done the runner writes
tests/artifacts/rhino-report-<runtime>.json and a readable log beside it, puts
the window, the panel and the saved settings back, and closes Rhino. Rhino's
exit code says nothing about the results, so the launcher reads the report.

Environment variables (set by the launcher for its own Rhino only):
    _ASM_TESTS_DIR   the tests folder (falls back to this file's location)
    _ASM_RHP         the .rhp the launcher built; the plugin must load from it
    _ASM_SUITES      comma separated suite names (default: every suite)
    _ASM_RUNTIME     net8, net10 or default; names the report and is checked
"""

import json
import os
import sys
import traceback

import Rhino
import System
import scriptcontext

# Suite name -> the modules that hold its cases, in the order they run.
SUITE_MODULES = [
    ("smoke", ["asm_smoke"]),
    ("regression", ["asm_regression"]),
    ("ui", ["asm_ui"]),
]


def tests_dir():
    from_env = os.environ.get("_ASM_TESTS_DIR")
    if from_env and os.path.isdir(from_env):
        return from_env
    return os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


TESTS = tests_dir()
RUNTIME = os.environ.get("_ASM_RUNTIME", "default")
ARTIFACTS = os.path.join(TESTS, "artifacts")
REPORT_PATH = os.path.join(ARTIFACTS, "rhino-report-%s.json" % RUNTIME)
LOG_PATH = os.path.join(ARTIFACTS, "rhino-tests-%s.log" % RUNTIME)

sys.path.insert(0, os.path.join(TESTS, "rhino"))


def write_report(report):
    handle = open(REPORT_PATH, "w")
    try:
        handle.write(json.dumps(report, indent=1, sort_keys=True))
    finally:
        handle.close()


def append_log(text):
    try:
        handle = open(LOG_PATH, "a")
        handle.write(text + "\n")
        handle.close()
    except Exception:
        pass


def find_plugin(plugin_id, plugin_name):
    """
    Returns the plugin, its scripting object, and whether it had to be loaded
    here. Rhino loads it at startup; loading it by hand only keeps the other
    cases running, and the smoke suite reports it.
    """
    guid = System.Guid(plugin_id)
    loaded_by_hand = False
    plugin = Rhino.PlugIns.PlugIn.Find(guid)
    if plugin is None:
        rhp = os.environ.get("_ASM_RHP")
        if rhp and os.path.exists(rhp):
            Rhino.PlugIns.PlugIn.LoadPlugIn(rhp)
            loaded_by_hand = True
        plugin = Rhino.PlugIns.PlugIn.Find(guid)
    if plugin is None:
        raise RuntimeError("the %s plugin could not be found or loaded" % plugin_name)
    plugin_object = Rhino.RhinoApp.GetPlugInObject(plugin_name)
    if plugin_object is None:
        raise RuntimeError("the %s plugin exposed no scripting object" % plugin_name)
    return plugin, plugin_object, loaded_by_hand


def selected_suites():
    requested = os.environ.get("_ASM_SUITES", "")
    names = [name.strip() for name in requested.split(",") if name.strip()]
    if not names:
        names = [name for name, modules in SUITE_MODULES]
    return names


def leave_model():
    """
    Replaces the test model with a new empty one, so nothing a case changed can
    ask to be saved at exit. Returns None, or what went wrong. Closing a document
    runs the plugin's own handlers, so an exception here is the plugin's.
    """
    try:
        scriptcontext.doc.Modified = False
    except Exception:
        pass
    try:
        if not Rhino.Commands.Command.InCommand():
            Rhino.RhinoApp.RunScript("_-New _None", True)
            Rhino.RhinoDoc.ActiveDoc.Modified = False
    except Exception:
        return traceback.format_exc()
    return None


def close_now():
    """Closes Rhino without a save prompt."""
    problem = leave_model()
    if problem is not None:
        append_log("could not start a new document before closing:\n" + problem)
    Rhino.RhinoApp.Exit(False)


def close_rhino():
    """
    Closes this Rhino. While the entry script itself is still running it is a
    command, so the close waits for Rhino to go idle.
    """
    if not Rhino.Commands.Command.InCommand():
        close_now()
        return

    def on_idle(sender, args):
        Rhino.RhinoApp.Idle -= on_idle
        close_now()

    Rhino.RhinoApp.Idle += on_idle


def main():
    if not os.path.isdir(ARTIFACTS):
        os.makedirs(ARTIFACTS)
    handle = open(LOG_PATH, "w")
    handle.close()
    if os.path.exists(REPORT_PATH):
        os.remove(REPORT_PATH)

    state = {"settings": None, "window": None, "panel": None}

    def put_back():
        for name, label in (("window", "the window"), ("panel", "the panel"),
                            ("settings", "the saved settings")):
            try:
                if state[name] is not None:
                    state[name].restore()
            except Exception:
                append_log("could not put %s back:\n%s" % (label, traceback.format_exc()))

    def done(report):
        try:
            context.log("")
            context.log("%d passed, %d failed, %d errored out of %d"
                        % (report["counts"]["passed"], report["counts"]["failed"],
                           report["counts"]["error"], report["total"]))
        except Exception:
            pass
        try:
            for teardown in context.state.get("teardown", []):
                try:
                    teardown()
                except Exception:
                    append_log("teardown failed:\n" + traceback.format_exc())
        except Exception:
            append_log(traceback.format_exc())
        put_back()
        # Leaving the test model is the last thing the plugin is asked to do, and it
        # counts: a failure there is an error of the run, not a line in a log.
        problem = leave_model()
        if problem is not None:
            append_log("ERROR harness / leave the test model\n" + problem)
            report["results"].append({"suite": "harness", "case": "leave the test model", "status": "error",
                                      "message": problem, "seconds": 0})
            report["counts"]["error"] = report["counts"]["error"] + 1
            report["total"] = report["total"] + 1
            report["ok"] = False
        write_report(report)
        Rhino.RhinoApp.Exit(False)

    try:
        import asm_harness as h

        plugin, plugin_object, loaded_by_hand = find_plugin(h.PLUGIN_ID, h.PLUGIN_NAME)
        state["settings"] = h.SettingsGuard(plugin.Settings)
        state["panel"] = h.PanelGuard()

        context = h.Context(plugin, plugin_object, TESTS, LOG_PATH, RUNTIME)
        context.state["teardown"] = []
        context.state["loaded_by_hand"] = loaded_by_hand
        state["window"] = h.WindowGuard(context)
        state["window"].maximize()
        context.log("Assembly Mode in-Rhino tests")
        context.log("rhino          : %s" % Rhino.RhinoApp.Version)
        context.log("runtime        : %s (%s)" % (
            System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription, RUNTIME))
        context.log("plugin version : %s" % plugin_object.Version)
        context.log("plugin path    : %s" % Rhino.PlugIns.PlugIn.PathFromId(System.Guid(h.PLUGIN_ID)))
        context.log("suites         : %s" % ", ".join(selected_suites()))

        runner = h.Runner(context, done)
        known = dict(SUITE_MODULES)
        for name in selected_suites():
            if name not in known:
                runner.fail(name, "find the suite", "there is no in-Rhino suite named %r" % name)
                continue
            for module_name in known[name]:
                try:
                    module = __import__(module_name)
                except Exception:
                    runner.fail(name, "import " + module_name, traceback.format_exc())
                    continue
                runner.add(module.SUITE)
        runner.start()

    except Exception:
        report = {"ok": False, "counts": {"passed": 0, "failed": 0, "error": 1}, "total": 1,
                  "results": [{"suite": "harness", "case": "start up", "status": "error",
                               "message": traceback.format_exc()}],
                  "artifacts": []}
        append_log(traceback.format_exc())
        put_back()
        write_report(report)
        close_rhino()


main()
