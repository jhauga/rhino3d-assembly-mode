# Tests

Four suites, in the order they should fail in:

| Suite | Runs in | Covers |
| --- | --- | --- |
| `unit` | `dotnet test`, no Rhino needed | the plain C# under `src/AssemblyMode/Core` that never references RhinoCommon: the math, the model and its stored form, the solver, and the planners behind explode and the bill of materials |
| `smoke` | Rhino 8 | the plugin loads at startup from the build output, its commands are registered and belong to it alone, the scripting object answers, the panel opens and closes, the version is the same everywhere it is written |
| `regression` | Rhino 8 | a small demo assembly end to end: components, mates and the placements they solve to, a refused mate, editing, suppressing, deleting and undoing, nested blocks, save and reopen, each command in its scripted form, and the tools: freedom, interference, explode and collapse, and the bill of materials |
| `ui` | Rhino 8 | the panel on the demo assembly: its rows and statuses are the report's, every button and menu entry runs the command it names, the selection goes both ways between the tree and the viewport, the editor changes a mate, and the panel follows undo, a new model and a reopened one |

## Running them

From the repository folder:

```shell
powershell -File tests\run-tests.ps1
powershell -File tests\run-tests.ps1 -Suite unit
powershell -File tests\run-tests.ps1 -Suite regression -Runtime net8 -SkipBuild
```

| Parameter | Values |
| --- | --- |
| `-Suite` | `all` (default), `unit`, `rhino` (every suite that runs inside Rhino), `smoke`, `regression`, `ui`; comma separated values work |
| `-Runtime` | `both` (default), `net8`, `net10`, `default` (whatever Rhino is set to) |
| `-SkipBuild` | skips the Release build before the in-Rhino suites |
| `-Template` | the `.3dm` to start from; Rhino opens a copy of it |
| `-RhinoExe` | the path of `Rhino.exe`, when Rhino is not in its usual folder |
| `-TimeoutSeconds` | how long one Rhino may run before it is stopped (default 600) |

The script exits with 0 when every requested suite passed and with 1
otherwise.

Rhino 8 can host .NET 8 and .NET 10. The in-Rhino suites run once per runtime,
picked per launch with Rhino's `/netcore-8` and `/netcore-10` switches, so the
runtime chosen in Rhino's own options is left alone.

## What the in-Rhino suites need

- Rhino 8 for Windows with a licence, and a desktop session: Rhino opens its
  window. A hosted build machine has neither, so the workflow in
  `.github/workflows/build.yml` builds the plugin and runs only the unit suite.
- A repository path without spaces. Rhino reads the start-up macro word by
  word, so a space would cut the script's path short. The launcher checks this
  and says so.

The launcher starts its own Rhino and stops only that one, through the process
it started. Any other Rhino that is open is never closed and never used.

## How the in-Rhino suites work

`run-tests.ps1` builds the plugin, copies a template to
`tests/artifacts/test-model-<runtime>.3dm`, and starts Rhino with:

- `RHINO_PACKAGE_DIRS` set to the build output, so Rhino loads the fresh build
  with no install step;
- `/runscript` running `tests/rhino/run_in_rhino.py`;
- four variables that only this Rhino sees:

  | Variable | Holds |
  | --- | --- |
  | `_ASM_TESTS_DIR` | the `tests` folder |
  | `_ASM_RHP` | the `.rhp` that was just built; the smoke suite checks the plugin loaded from it |
  | `_ASM_SUITES` | the suites to run, separated by commas |
  | `_ASM_RUNTIME` | `net8`, `net10` or `default`; it names the report and is checked against the runtime Rhino reports |

Assembly Mode does part of its work outside commands: on `RhinoApp.Idle`, and
in undo records. A script started with `-_RunPythonScript` is itself a
command, Idle does not fire while it runs, and an Undo inside it cannot undo
anything. So `run_in_rhino.py` only sets things up and returns. An Eto
`UITimer` in `asm_harness.py` then steps through the cases, one step per tick,
while no command is running, the way a person works between commands.

A case is a Python function that takes the shared context. It may be a
generator that yields to let Rhino go idle:

```python
@SUITE.case("the panel opens from its command")
def panel_opens(ctx):
    outcome = ctx.run("_AssemblyMode")
    h.ok(outcome["ran"], "the command ran")
    yield h.until(h.panel_visible, 10, "the panel to open")
    h.close_panel()
    yield h.until(lambda: not h.panel_visible(), 10, "the panel to close")
```

| A case yields | The runner then |
| --- | --- |
| nothing (`yield`) | waits one tick, so Rhino goes idle once |
| a number (`yield 5`) | waits that many ticks |
| `h.until(condition, seconds, "what")` | waits until the condition holds, and fails the case after that many seconds |

No case sends keys or mouse clicks: another program may be in front of Rhino.
The ui suite presses a control through the panel's own `Invoke`, which does
what a click on that control does, and reads what the controls show from the
panel's `Snapshot`.
A macro that leaves a command waiting for input is cancelled after 15 seconds,
and a case that has not finished after 90 seconds is recorded as an error.

When the last case is done the runner puts the plugin's saved settings, the
panel and the window back as they were, replaces the test model with an empty
one, writes `tests/artifacts/rhino-report-<runtime>.json` and
`rhino-tests-<runtime>.log`, and closes Rhino. Closing the test model runs the
plugin's own handlers, so an exception there is recorded as an error of the
run. Rhino's exit code says nothing about the results, so
`run-tests.ps1` reads the report. A suite that was asked for and does not exist
is an error in the report, not a suite that is skipped.

## Adding a suite or a case

- **A unit case** goes in `AssemblyMode.Core.Tests/`. The project compiles
  `Core/Math`, `Core/Model`, `Core/Solver` and `Core/Tools` straight from `src`
  and has no RhinoCommon reference, so a file in those folders that uses Rhino
  breaks this build first.
- **An in-Rhino case** goes in the suite's `asm_<suite>.py` file, under
  `@SUITE.case("...")`.
- **A new in-Rhino suite** needs its file, a line in `SUITE_MODULES` in
  `run_in_rhino.py`, and its name in `$rhinoSuiteNames` in `run-tests.ps1`.
- **A new command** is added to `COMMANDS` in `asm_smoke.py`. The smoke suite
  fails while the list and the plugin's registered commands differ, and when
  another installed plug-in registers a command of the same name.

## Files

| File | Holds |
| --- | --- |
| `run-tests.ps1` | the launcher |
| `AssemblyMode.Core.Tests/` | the unit suite (xUnit); it compiles the plain folders of `Core` directly |
| `rhino/run_in_rhino.py` | the entry script Rhino runs |
| `rhino/asm_harness.py` | the timer-driven runner, the assertions, the guards for the saved settings, the panel and the window, and captures of the panel (drawn offscreen, so nothing that covers Rhino can appear in them) |
| `rhino/asm_smoke.py` | the smoke suite |
| `rhino/asm_regression.py` | the regression suite; its cases run in order on one document and build on each other |
| `rhino/asm_ui.py` | the ui suite; it builds the demo assembly in a new model, opens the panel on it, and saves captures of the panel |
| `rhino/asm_model.py` | the three demo parts (a base, a block and a pin), the demo assembly built from them, and the helpers the suites share |
| `artifacts/` | reports, logs, models and captures of the last run (not committed) |

The in-Rhino scripts run under IronPython 2.7, so they stay ASCII.
