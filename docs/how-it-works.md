# How it works

This page is for people who want to know what the plugin does underneath, or who want to change it. It covers how an assembly is represented, how a mate becomes equations, how the solver works, and where everything is stored.

## The pieces

```text
src/AssemblyMode/
  Core/Math      vectors, rotations, placements, small matrices
  Core/Model     mates, references, the assembly model and its JSON form
  Core/Solver    constraints, residuals, the solver, the freedom count
  Core/Tools     the explode planner, the bill of materials, CSV
  Core/Runtime   everything that touches the Rhino document
  Commands       one class per command
  Views          the panel
```

`Core/Math`, `Core/Model`, `Core/Solver` and `Core/Tools` never reference RhinoCommon. The unit tests compile those four folders directly and run without Rhino. `Core/Runtime` is the only place where the model meets the document, and `AssemblyService` in it is the one door: the commands, the scripting object and the panel all go through it.

## Components are block instances

A component is a top-level block instance in model space whose attributes carry the user string `AssemblyMode.Component` = `1`. A grounded component also carries `AssemblyMode.Grounded` = `1`.

- **Identity** is the instance object's id. Mates refer to components by it.
- **Placement** is the instance's transform. Moving a component is `doc.Objects.Transform(id, delta, true)` with `delta = new * inverse(old)`, which keeps the object's id.
- **Geometry** stays in the block definition, in the definition's own coordinates. A face found once stays valid however the part moves, a solve only writes transforms, and counting instances per definition gives the bill of materials.

Because both marks live on the object, Rhino saves them, copies them and undoes them by itself.

Only rigid placements can be solved. A component whose transform is not a rotation plus a translation (scaled, sheared or mirrored) is reported as `Not rigid` and treated as fixed.

## References and entities

A mate stores two references. A reference names a piece of geometry inside a component:

| Field | Meaning |
| --- | --- |
| `component` | The instance's id. The empty id is the world frame. |
| `path` | The ids of nested instances from the component's block down. Empty for geometry directly in it. |
| `object` | The id of the object inside its block definition. |
| `kind` | `Face`, `Edge`, `Vertex`, a part of a frame (`Origin`, `PlaneXY`, `PlaneYZ`, `PlaneZX`, `AxisX`, `AxisY`, `AxisZ`), or `Body` for the whole component. |
| `index` | The face, edge or vertex index. |
| `signature` | What the entity was when the mate was made, in local coordinates. |

A reference resolves to an entity: the mathematical thing a mate can use.

| Geometry | Entity |
| --- | --- |
| A planar face | Plane: a point and the unit normal pointing out of the solid |
| A cylindrical face | Cylinder: an axis and a radius |
| A spherical face | Sphere: a center and a radius |
| A conical or toroidal face | Line: the axis |
| A linear edge or curve | Line: a point and a unit direction |
| A circular edge or arc | Circle: a center, a unit normal and a radius |
| A vertex or a point object | Point |
| A freeform face or edge | None. It cannot be mated. |

When a block is edited, each reference is looked up by index and compared with its signature. If they no longer match, the object's faces or edges are searched for one that does, and the reference is rebound to it. If none does, the mate's status is `Broken` and it is left out of solving.

## From mates to equations

Each mate becomes a short list of residuals: numbers that are all zero exactly when the mate holds. In world coordinates a point is `P = R p + t` and a direction is `u = R u_local` for a component's placement `(R, t)`. Below, `s` is `+1` for `Aligned` and `-1` for `AntiAligned`, `k` is the tangent side, and `perp(w, u) = w - (w . u) u`.

| Mate | Pair | Residuals | Removes |
| --- | --- | --- | --- |
| Coincident | Plane, Plane | `n1 - s n2`; `n1 . (O2 - O1)` | 3 |
| Coincident | Point, Point | `P1 - P2` | 3 |
| Coincident | Point, Line | `perp(P - A, u)` | 2 |
| Coincident | Point, Plane | `n . (P - O)` | 1 |
| Coincident | Line, Line | `u1 - s u2`; `perp(A2 - A1, u1)` | 4 |
| Coincident | Line, Plane | `u . n`; `n . (A - O)` | 2 |
| Concentric | Axis, Axis | as Line, Line | 4 |
| Concentric | Sphere with a sphere or a point | as Point, Point | 3 |
| Distance `d` | Plane, Plane | `n1 - s n2`; `n1 . (O2 - O1) - d` | 3 |
| Distance `d` | Point, Point | `length(P1 - P2) - d` | 1 |
| Distance `d` | Point, Plane | `n . (P - O) - d` | 1 |
| Distance `d` | Point, Line | `length(perp(P - A, u)) - d` | 1 |
| Distance `d` | Line, Line | `u1 - s u2`; `length(perp(A2 - A1, u1)) - d` | 3 |
| Distance `d` | Line, Plane | `u . n`; `n . (A - O) - d` | 2 |
| Angle `a` | Two planes or two lines | `a1 . a2 - cos(a)` | 1 |
| Angle `a` | Line, Plane | `u . n - sin(a)` | 1 |
| Parallel | Two planes or two lines | `a1 - s a2` | 2 |
| Parallel | Line, Plane | `u . n` | 1 |
| Perpendicular | Two planes or two lines | `a1 . a2` | 1 |
| Perpendicular | Line, Plane | `u - s n` | 2 |
| Tangent | Plane, Cylinder | `u . n`; `n . (A - O) - k r` | 2 |
| Tangent | Plane, Sphere | `n . (C - O) - k r` | 1 |
| Tangent | Cylinder, Cylinder | `u1 - s u2`; `length(perp(A2 - A1, u1)) - (r1 + k r2)` | 3 |
| Insert `d` | Circle, Circle | `n1 - s n2`; `perp(C2 - C1, n1)`; `n1 . (C2 - C1) - d` | 5 |
| Lock | Component, Component | the relative rotation as a rotation vector; the relative translation | 6 |

"Removes" is how many of the six movements between two free parts the mate takes away. A residual may have more numbers than that: `n1 - s n2` is three numbers but only fixes two tilts. The solver handles the redundancy.

Every length is divided by a characteristic length `L` of the group, the size of its geometry, so that a length residual and a direction residual weigh the same whatever the model's units are.

## The solver

The solver is a Levenberg-Marquardt least-squares solver over rigid placements, written for this plugin with no outside library.

1. **Groups.** The free components are split into groups that no mate connects. Each group is solved alone, so a problem in one corner of the assembly does not hold up the rest, and an unmated component is never touched.
2. **Unknowns.** Each free component has six: a translation, in units of `L`, and a small rotation vector about a pivot. The pivot is the middle of the component's mate anchors, which keeps turning and sliding from getting mixed up for a part that is far from the origin. Grounded components, non-rigid ones and the world have no unknowns.
3. **One step.** The residuals `r` and their Jacobian `J` (written out by hand per residual, not measured by finite differences) give the normal equations `(J'J + lambda D) dx = -J'r`. A step that lowers `|r|` is taken and `lambda` shrinks; one that does not is dropped and `lambda` grows. With `lambda` small this is Gauss-Newton, which converges fast near the answer; with `lambda` large it is a careful step downhill.
4. **Stopping.** A group is done when every mate holds within the document's tolerance. Lengths are checked against the absolute tolerance and directions against `1e-6`.
5. **Getting unstuck.** A step can stall at a point that is balanced but wrong, such as two faces that should be anti-aligned and start exactly aligned. The solver then gives the group a small fixed turn and tries again, up to three times.
6. **Conflict.** If a group comes to rest with mates that do not hold, they cannot all hold together. The group's status is `Conflict`, the mates that do not hold are named, and nothing in that group moves.

Before a new mate is solved, a component with no other mate is turned so that its direction lines up with the target. That saves the solver a half turn, which is the hardest thing to ask of it.

### A new mate is tried first

Adding or editing a mate solves a copy of the model. If the mate's group does not solve, the mate is refused: the model, the document and the undo list are left exactly as they were, and the message names the mates in its way. Only a solved result is written to the document.

### Counting freedom

Summing the "Removes" column overstates what mates take away, because two mates can remove the same movement. The count is done on the solved assembly instead: the eigenvalues of `J'J` for a group are computed, and the number of them that are zero is the number of independent movements left. The same analysis restricted to one component's unknowns gives that component's own number.

### Following a move or a drag

A drag and a move with Rhino's own tools are both solved as goals on top of the mates: "this point should be here" or "this component should stay where the user put it". Goals are never allowed to bend a mate. Each round takes a limited step toward the goals along the movements the mates leave free, then puts the mates back exactly with a solve of the mates alone, and keeps the round if the goals came nearer. A pin that can only spin therefore spins toward the cursor and never leaves its hole.

After a move with Rhino's tools, the solve runs when Rhino is next idle, in an undo step of its own. A move made by Undo or Redo is never solved again, so the plugin does not fight the undo list.

## A worked example

Take the block of the [quick start](quick-start.md) before it is seated: the base's top face is the plane through `(40, 40, 10)` with normal `(0, 0, 1)`, and the block's bottom face is the plane through `(122, 8, 0)` with normal `(0, 0, -1)`.

**Coincident, anti-aligned** (`s = -1`):

- `n1 - s n2 = (0, 0, 1) + (0, 0, -1) = (0, 0, 0)`. The faces already oppose each other.
- `n1 . (O2 - O1) = (0, 0, 1) . (82, -32, -10) = -10`. The block's face is 10 below the base's.

The smallest move that makes both zero is a lift of 10. The block lands on the base and keeps three movements: two slides and a spin.

**Concentric** between the base's hole, with its axis through `(20, 25)`, and the block's hole, through `(115, 15)`:

- `u1 - s u2 = 0`. Both axes already point along z.
- `perp(A2 - A1, u1) = (95, -10, 0)`. The axes are that far apart.

The block slides by `(-95, 10, 0)`. This mate removes four movements when it stands alone, but two of them, the two tilts, were already gone, so it takes two more. One is left: the spin about the hole.

**Parallel** between the two end faces removes two movements alone and one here, the spin. The block now has none, and the tree shows `Fixed by mates`.

The three mates together give `4 + 6 + 3 = 13` residual numbers for six unknowns, and their "Removes" numbers add up to nine for a part that has six movements. The count from the eigenvalues says zero left, which is the right answer.

## Where the assembly is stored

Components are objects of the document. Everything else is one JSON text, written into the `.3dm` through the plug-in's document data:

```json
{
  "schema": 1,
  "modeOn": true,
  "settings": { "autoSolve": true, "highlight": "#e8590c" },
  "mates": [
    {
      "id": "00000000-0000-0000-0000-00000000000a",
      "name": "Coincident1",
      "type": "Coincident",
      "a": {
        "component": "00000000-0000-0000-0000-000000000001",
        "path": [],
        "object": "00000000-0000-0000-0000-000000000002",
        "kind": "Face",
        "index": 5,
        "signature": { "type": "Plane", "origin": [40, 25, 10], "direction": [0, 0, 1], "radius": 0 }
      },
      "b": { "component": "00000000-0000-0000-0000-000000000003", "path": [], "object": "00000000-0000-0000-0000-000000000004", "kind": "Face", "index": 4, "signature": { "type": "Plane", "origin": [15, 15, 0], "direction": [0, 0, -1], "radius": 0 } },
      "value": 0,
      "align": "AntiAligned",
      "suppressed": false
    }
  ],
  "exploded": null
}
```

- A mate's status is worked out each time and never stored.
- `exploded` holds the factor and where each component stood, while the assembly is exploded.
- A model whose `schema` this version does not know is not read. Its text is kept as it is and written back untouched on save, and assembly mode stays off, so a file saved by a newer version loses nothing.
- Importing a file into an open model does not replace that model's assembly.

## Undo

The mates are not document objects, so Rhino cannot undo them by itself. Before every change, the model's JSON text goes into the current undo record as a custom undo event. On undo the handler puts that text back, and first records the text it is about to replace, which is what makes redo work. The component moves of the same change are ordinary object transforms in the same record, so one Ctrl+Z takes back a mate and the move it caused together.

## The panel

The panel never changes the assembly itself. Every button, menu entry and box posts a macro, and Rhino runs the command. That keeps one code path for the panel, the command line and macros, and gives every panel action an undo step.

The panel listens to one event, raised whenever the assembly would look different, and refreshes once Rhino is idle. The rows it shows, and the JSON that `PanelSnapshot()` returns, are built by the same code from the same report.

## Tests

`tests/README.md` describes the four suites: unit cases for the Rhino-free code, and three suites that run inside Rhino on a small demo assembly.
