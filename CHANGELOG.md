# Changelog

All notable changes to Assembly Mode are documented in this file. The format
is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and
versions follow [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0-alpha.0.0.0] - 2026-12-17

### Added

- The repository: README with Getting Started, MIT license, roadmap in
  TODO.md, documentation site and its Pages workflow, logo and icon.
- The plugin loads in Rhino 8 at startup and registers the Assembly Mode
  panel.
- The `AssemblyMode` command, which opens the panel.
- A scripting object, reached with `RhinoApp.GetPlugInObject("AssemblyMode")`,
  that reports the plugin's version.
- A unit test project, and a smoke suite, a regression suite and a ui suite
  that run inside Rhino, the launcher `tests/run-tests.ps1` for all four,
  and a workflow that builds the plugin and runs the unit tests.
- Components: `AsmMakeComponent` turns selected objects into a block and a
  component in place, asking for the block's name, or marks selected block
  instances as components; the first component of a model is grounded. `AsmGround` grounds or frees a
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
- Mate commands: `AsmCoincident`, `AsmConcentric`, `AsmDistance`, `AsmAngle`,
  `AsmParallel`, `AsmPerpendicular`, `AsmTangent`, `AsmInsert` and `AsmLock`,
  and `AsmMate`, which takes the mate the picked pair suggests. A reference is
  picked with the mouse, the face, edge or vertex under the cursor
  highlighted, or typed as a point; `Kind`, `Align`, `Flip` and `Value` are
  options on the prompt.
- `AsmEditMate` changes a mate's value or alignment or flips it,
  `AsmSuppress` suppresses mates or brings them back, and `AsmDeleteMate`
  deletes them.
- `AsmDrag` moves a component within the freedom its mates leave: a part that
  can only turn turns, a part that can only slide slides.
- Mates stay solved after Rhino's own Move, Rotate and gumball: the moved
  part leads and the parts mated to it follow, in an undo step of its own.
  `AsmOptions` turns this off and on and sets the highlight colour.
- The Assembly Mode panel: a switch for the mode with a one-line summary, a
  toolbar with a button for each command in three groups that wrap to the
  panel's width, a tree of the components and the mates with their
  statuses, an editor for the selected mate, and a box for solving after
  moves. The panel stays usable 220 pixels wide and scrolls when it is too
  short.
- Selecting a component in the tree selects it in the viewport and the
  other way round. Selecting a mate draws its two references in the
  viewport and opens it in the editor.
- The tree's menu grounds, drags, removes and zooms to components, and
  edits, flips, suppresses and deletes mates. Delete in the tree deletes the
  selected mates.
- Every button and menu entry of the panel runs a command, so each action
  undoes on its own and can be typed or scripted just the same.
- The scripting object's `PanelSnapshot` reports what the panel shows as
  JSON.
- `AsmDof` prints how each component can still move: grounded, fixed by
  its mates, or the number of free movements left.
- `AsmInterference` reports the components that share space and the volume
  they share, among the selected components or all of them. Faces that only
  touch are listed as touching, not as interference. With `Mark=Yes` the
  overlaps are added to the model on the layer
  `Assembly Mode::Interference`, and `Clear` deletes them.
- `AsmExplode` spreads the components apart from the assembly's center by
  a factor, and brings them back. Where each component stood is saved with
  the model; while the assembly is exploded the mates are paused.
- `AsmBom` lists the parts and how many there are of each, on the command
  line, to the clipboard as tab separated text, or to a CSV file.
- The panel's Tools group has a button for each of the four, and the
  scripting object has `Dof`, `Interference`, `Bom`, `Explode` and
  `Collapse`.
- An icon for each of the panel's 20 buttons, drawn on one grid in two
  colours that stay readable on a light and on a dark panel.
- Documentation pages: installation, a quick start that builds a small
  assembly step by step, components, mates, every command with its options
  and its form in a macro, the tools, scripting, how the solver works, and
  the limitations of this version, with pictures of the assembly and of the
  panel.
- Tests that run the quick start's macros and the scripting page's example
  as the pages give them, and checks that every command is documented and
  every link between pages leads somewhere.
