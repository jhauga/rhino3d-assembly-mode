# Changelog

All notable changes to Assembly Mode are documented in this file. The format
is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and
versions follow [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0-alpha.0.0.0] - 2026-12-17

### Added

- The repository: README with Getting Started, MIT license, roadmap in
  TODO.md, documentation site and its Pages workflow, logo and icon.
- The plugin loads in Rhino 8 at startup and registers the Assembly Mode
  panel, which shows a header, an empty tree and the version.
- The `AssemblyMode` command, which opens the panel.
- A scripting object, reached with `RhinoApp.GetPlugInObject("AssemblyMode")`,
  that reports the plugin's version.
- A unit test project, a smoke suite and a regression suite that run inside
  Rhino, the launcher `tests/run-tests.ps1` for all three, and a workflow
  that builds the plugin and runs the unit tests.
- Components: `AsmMakeComponent` turns selected objects into a block and a
  component in place, or marks selected block instances as components; the
  first component of a model is grounded. `AsmGround` grounds or frees a
  component, and `AsmRemove` takes one out of the assembly.
- `AsmPlace` adds a part file as a component at picked points, as a block
  that is embedded in the model and linked to the file.
- A built-in constraint solver that moves the components so that every mate
  holds, and `AsmSolve` to run it and print each mate and each component's
  remaining freedom. A mate that cannot hold together with the others is
  refused, and nothing moves.
- The assembly is saved inside the `.3dm`, and every change to it undoes and
  redoes with Rhino's own Undo and Redo.
- `AssemblyMode` takes `Mode` (`On`, `Off`, `Toggle`) and `Panel` (`Show`,
  `Hide`, `Keep`) when run with a dash.
- The scripting object makes components, grounds them, adds, edits,
  suppresses and deletes mates, solves, and reports the assembly as JSON.
