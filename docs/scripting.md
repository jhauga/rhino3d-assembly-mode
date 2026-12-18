# Scripting

The plugin exposes one object for scripts and for other plug-ins. It does what the commands do without prompting and without opening a window, so it can run unattended.

There are two ways to automate Assembly Mode:

- **Macros** run the commands with a dash. They are text, need no code, and are listed on the [Commands](commands.md) page.
- **The scripting object**, described here, is called from Python, C# or anything else that can reach a Rhino plug-in object.

## Getting the object

From a Python script in Rhino:

```python
import Rhino

asm = Rhino.RhinoApp.GetPlugInObject("AssemblyMode")
print(asm.Version)
```

From another plug-in in C#:

```csharp
var id = new Guid("ff590958-8e79-45b4-b60a-96d50cf6e324");
dynamic asm = Rhino.PlugIns.PlugIn.Find(id).GetPlugInObject();
string version = asm.Version;
```

Every member works on the active document. A call that fails returns `false` or an empty string and leaves the reason in `LastMessage`. A call that changes the assembly is one undo step, or part of the running command's undo step when it is made inside a command.

## Members

| Member | Returns | What it does |
| --- | --- | --- |
| `Version` | string | The plug-in's version, such as `1.0.0-alpha.0.0.0`. |
| `LastMessage` | string | What the last call had to say: the reason it failed, or what it did. |
| `Mode(bool on)` | bool | Turns assembly mode on or off. True when the mode is then as asked. |
| `IsModeOn` | bool | Whether assembly mode is on. |
| `MakeComponent(string objectIdsCsv, string name)` | string | Makes a component from the objects with these ids, separated by commas. Loose objects become one new block named `name`; block instances given with an empty name are marked as they are. Returns the component's id, or an empty string. |
| `Ground(string component, bool grounded)` | bool | Grounds or frees a component, given by its id or its name. |
| `AddMate(string type, string a, string refA, string b, string refB, double value, string align)` | string | Adds a mate and solves. Returns the mate's name, such as `Coincident1`, or an empty string when the mate was refused. See below. |
| `EditMate(string name, double value, string align)` | bool | Changes a mate's value, and its alignment when `align` is `Aligned` or `AntiAligned`. An empty `align` leaves it. False when the other mates do not allow the change; nothing moves then. |
| `Suppress(string name, bool suppressed)` | bool | Suppresses a mate or brings it back. |
| `DeleteMate(string name)` | bool | Deletes a mate. |
| `Solve()` | bool | Solves the whole assembly. True when every mate holds. |
| `Settle()` | bool | Solves at once for components that were moved, instead of waiting for Rhino to be idle. Call it after moving a component from a script. |
| `LastReport` | string | The state of the assembly, as JSON. |
| `Dof()` | string | Each component's remaining freedom, as JSON. |
| `Interference()` | string | The components that share space, as JSON. Nothing is added to the model. |
| `Bom()` | string | The bill of materials, as JSON. |
| `Explode(double factor)` | bool | Spreads the components apart. The factor is above 1; 2 doubles every component's distance from the assembly's center. |
| `Collapse()` | bool | Brings an exploded assembly back and solves its mates. |
| `IsExploded` | bool | Whether the assembly is exploded. |
| `PanelSnapshot()` | string | What the panel shows, as JSON, whether the panel is open or not. |
| `ModelJson` | string | The model as it is stored with the document, as JSON. |

## Adding a mate

```python
name = asm.AddMate("Coincident", "Base:1", "face:40,40,10", "Block:1", "face:122,8,0", 0.0, "AntiAligned")
```

| Argument | Values |
| --- | --- |
| `type` | `Coincident`, `Concentric`, `Distance`, `Angle`, `Parallel`, `Perpendicular`, `Tangent`, `Insert`, `Lock`, or `Auto` for the mate the pair suggests. |
| `a`, `b` | A component's id or its name, or `world` for the model's world frame. |
| `refA`, `refB` | A reference on that component. See the next table. For `Lock` the reference is ignored: the mate takes the components whole. |
| `value` | The distance or the offset in model units, or the angle in degrees. Ignored by mates that take no value. |
| `align` | `Aligned`, `AntiAligned`, `Closest`, or an empty string for the mate's default. |

A reference is one of:

| Reference | Meaning |
| --- | --- |
| `face:20,25,5`, `edge:20,30.1,30`, `vertex:0,0,10` | The face, edge or vertex of the component at that point of the world. A point on the axis of a round face, or at the center of a round edge, finds it too. |
| `point:20,25,5` | Whatever is at that point: a vertex before an edge, an edge before a face. |
| `face:3`, `edge:7`, `vertex:0` | By index, in the component's first object that has such a thing. Indices follow the Brep's own order. |
| `origin`, `xy`, `yz`, `zx`, `x`, `y`, `z` | A part of the component's own frame, or of the world's when the owner is `world`. |

A face, edge or vertex is stored by its index together with what it was when the mate was made (a plane with this normal, a cylinder with this axis and radius). After the block is edited, the mate looks the entity up by index and, when that no longer matches, searches for one that does.

## A complete example

This script builds the assembly of the [quick start](quick-start.md) in an empty model: three solids, four components and six mates. It runs as it is with Rhino's `RunPythonScript` command.

```python
import json

import Rhino
import System

asm = Rhino.RhinoApp.GetPlugInObject("AssemblyMode")
doc = Rhino.RhinoDoc.ActiveDoc
G = Rhino.Geometry
tolerance = doc.ModelAbsoluteTolerance


def box(x, y, z):
    return G.Box(G.Plane.WorldXY, G.Interval(0, x), G.Interval(0, y), G.Interval(0, z)).ToBrep()


def cylinder(x, y, bottom, top, radius):
    circle = G.Circle(G.Plane(G.Point3d(x, y, bottom), G.Vector3d.ZAxis), radius)
    return G.Cylinder(circle, top - bottom).ToBrep(True, True)


def drilled(solid, holes, height):
    cutters = [cylinder(x, y, -5, height + 5, 5.1) for x, y in holes]
    return G.Brep.CreateBooleanDifference([solid], cutters, tolerance)[0]


def component(brep, name, shift):
    brep.Translate(shift[0], shift[1], shift[2])
    solid = doc.Objects.AddBrep(brep)
    made = asm.MakeComponent(str(solid), name)
    if not made:
        raise Exception(asm.LastMessage)
    return made


# Three parts, standing apart. The first component is grounded.
component(drilled(box(80, 50, 10), [(20, 25), (60, 25)], 10), "Base", (0, 0, 0))
component(drilled(box(30, 30, 20), [(15, 15)], 20), "Block", (100, 0, 0))
shank = cylinder(0, 0, 0, 30, 5)
head = cylinder(0, 0, 30, 34, 8)
pin = component(G.Brep.CreateBooleanUnion([shank, head], tolerance)[0], "Pin", (160, 15, 0))

# A second instance of the Pin block, marked as a component as it is.
definition = doc.Objects.FindId(System.Guid(pin)).InstanceDefinition
second = doc.Objects.AddInstanceObject(definition.Index, G.Transform.Translation(30, 0, 0))
asm.MakeComponent(str(second), "")

# Each reference names the face or the edge at a point of the world.
mates = [
    ("Coincident", "Base:1", "face:40,40,10", "Block:1", "face:122,8,0", 0.0, "AntiAligned"),
    ("Concentric", "Base:1", "face:20,30.1,5", "Block:1", "face:115,20.1,20", 0.0, ""),
    ("Parallel", "Base:1", "face:0,40,5", "Block:1", "face:5,25,20", 0.0, "Aligned"),
    ("Insert", "Block:1", "edge:20,30.1,30", "Pin:1", "edge:160,20,30", 0.0, "AntiAligned"),
    ("Concentric", "Base:1", "face:60,30.1,5", "Pin:2", "face:190,20,15", 0.0, ""),
    ("Coincident", "Base:1", "face:70,10,10", "Pin:2", "face:60,31.5,30", 0.0, "AntiAligned"),
]
for kind, a, ref_a, b, ref_b, value, align in mates:
    if not asm.AddMate(kind, a, ref_a, b, ref_b, value, align):
        raise Exception(asm.LastMessage)

report = json.loads(asm.LastReport)
print(report["status"])
for item in report["components"]:
    print(item["name"] + ": " + item["status"])
doc.Views.Redraw()
```

It prints:

```text
Solved
Base:1: Grounded
Block:1: Fixed by mates
Pin:1: 1 free
Pin:2: 1 free
```

## The reports

`LastReport` is the report of the last solve, or a fresh look at the assembly when something changed since:

```json
{
  "status": "Solved",
  "iterations": 4,
  "maxResidual": 0.0,
  "milliseconds": 0.4,
  "freedom": 2,
  "mates": [
    {
      "name": "Coincident1", "type": "Coincident", "status": "Solved", "residual": 0.0,
      "a": "Base:1 plane", "b": "Block:1 plane", "value": 0.0, "align": "AntiAligned"
    }
  ],
  "components": [
    {
      "name": "Base:1", "id": "00000000-0000-0000-0000-000000000001", "definition": "Base",
      "grounded": true, "rigid": true, "freedom": 0, "status": "Grounded"
    }
  ],
  "moved": ["Block:1"],
  "message": ""
}
```

- `status` is `Solved`, `Conflict` or `NotConverged`.
- A mate's `status` is `Solved`, `Conflict`, `Suppressed`, `Missing`, `Broken` or `Paused`.
- A component's `status` is the text the tree shows.
- `moved` names the components the solve moved.

The others, in short:

| Call | Shape |
| --- | --- |
| `Dof()` | `total`, `exploded`, and `components` with `name`, `id`, `grounded`, `rigid`, `freedom`, `status`. |
| `Interference()` | `components`, `checked`, `skipped`, `pairs` (each with `a`, `b`, `idA`, `idB`, `volume`) and `touching` (the same without a volume). |
| `Bom()` | `total`, and `lines` with `item`, `part`, `quantity`, `description`, `source`. |
| `PanelSnapshot()` | `modeOn`, `summary`, `status`, `autoSolve`, `version`, `tree` (rows with `id`, `kind`, `text`, `short`, `name`, `status`, `children`), `toolbar` (each button's `id`, `group`, `label`, `command`, `tooltip`, `macro`, `icon`), `controls`, `icons`, and `panel`: what the open panel's own controls show, or null. |
| `ModelJson` | The stored model. See [How it works](how-it-works.md). |

## Moving components from a script

A component is a block instance, and its placement is the instance's transform. Move it with RhinoCommon and the mates are solved when Rhino is next idle, the moved component leading:

```python
doc.Objects.Transform(System.Guid(pin), G.Transform.Translation(0, 0, 40), True)
asm.Settle()
```

`Settle()` solves at once, which a script that goes on to read placements needs. It does nothing when solving after moves is turned off.

## Driving the panel

The panel's class, `AssemblyMode.Views.AssemblyModePanel`, has four public members for automation, used by the tests and usable from a script that holds the panel:

| Member | What it does |
| --- | --- |
| `Invoke(string controlId)` | Does what a click on the control does. Ids are those of `PanelSnapshot()`: `tool-solve`, `mode-switch`, `auto-solve`, `editor-apply`, `editor-suppressed`, `menu-ground`, and so on. |
| `SelectRows(string rowIdsCsv)` | Selects tree rows as clicks would. Row ids are `component:<id>` and `mate:<name>`. |
| `SetText(string controlId, string text)` | Types into the editor's value box (`editor-value`) or picks its alignment (`editor-align`). |
| `Snapshot()` | What the controls show now, as JSON. |
