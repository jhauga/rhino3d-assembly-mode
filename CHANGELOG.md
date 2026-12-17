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
- A unit test project, a smoke suite that runs inside Rhino, the launcher
  `tests/run-tests.ps1` for both, and a workflow that builds the plugin and
  runs the unit tests.
