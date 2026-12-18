# Commands

<!-- explain-like-i-am-5 -->

Assembly Mode has 25 commands. Each one can be run three ways:

- **From the panel.** Press its button, or use the tree's right-click menu.
- **Typed.** Type the command's name on Rhino's command line and press Enter. It then asks for what it needs, or acts at once with its usual settings.
- **In a macro.** Put a dash before the name, as in `-AsmSolve`. The dash form asks every question on the command line, so a macro can answer them all.

No command opens a dialog, and every command is one step for Ctrl+Z.

## Reading the macros on this page

A macro is a line of text that Rhino reads as if you typed it. You can paste one on the command line or put it on a toolbar button.

- `_` before a word tells Rhino the word is in English, so the macro works in any language of Rhino.
- `_Enter` stands for pressing Enter.
- A mate is named in quotes, such as `"Distance1"`.
- Where a command asks for a click, a macro gives a point, such as `40,40,10`. The command takes the face, edge or corner that lies at that point. A point on the center line of a hole or of a pin stands for that hole or pin.

The points in the examples are places on the parts of the [quick start](quick-start.md), most of them where the parts stand before the block is seated.

## The mode and the panel

### AssemblyMode

Opens the panel and turns assembly mode on for the model. While the mode is off, the plugin leaves the model alone: nothing is solved and the tree is empty.

- **In the panel:** the **Assembly mode** box at the top.
- **Options, with a dash:** `Mode` is `On`, `Off` or `Toggle`. `Panel` is `Show`, `Hide` or `Keep` (leave it as it is).
- **In a macro:** `_-AssemblyMode _Mode=_On _Panel=_Show _Enter`

Any other command of this page turns the mode on by itself.

### AsmOptions

Sets two options that are saved with the model. `AutoSolve` says whether the mates are solved again after Rhino's own Move, Rotate or gumball moves a component. `Highlight` is the colour of the face, edge or corner under the mouse while you pick.

- **In the panel:** the **Solve after moves** box at the bottom, and the **Options** button.
- **Options:** `AutoSolve` is `On` or `Off`. `Highlight` is a colour written as `#rrggbb`.
- **In a macro:** `_-AsmOptions _AutoSolve=_Off _Enter` or `_-AsmOptions _Highlight #3366cc _Enter`

## Components

### AsmMakeComponent

Turns the selected objects into one new block and one component, in place. Selected block instances are marked as components as they are. The first component of a model is grounded.

- **In the panel:** the **Make** button.
- **Options:** the name of the new block, asked after the objects. Enter takes the object's own name, or `Part`.
- **In a macro,** with the objects selected: `_-AsmMakeComponent Bracket`. For a block instance, which needs no name: `_-AsmMakeComponent _Enter`

### AsmPlace

Adds a part file as a component at each point you click, until you press Enter.

- **In the panel:** the **Place** button.
- **Options:** the file's path first. Then, while placing, `Link` (`Yes` keeps the block linked to the file, `No` only stores it in the model) and `Name` (the block's name; the file's name is used when you give none).
- **In a macro:** `_-AsmPlace "C:\Parts\Bracket.3dm" _Link=_Yes 300,0,0 310,40,0 _Enter`

### AsmRemove

Takes the selected components out of the assembly. They stop being components and their mates are deleted. The blocks stay in the model.

- **In the panel:** right-click a component in the tree and choose **Remove from assembly**.
- **Options:** none.
- **In a macro,** with the components selected: `_AsmRemove`

### AsmGround

Grounds the selected components, or frees them. The solver never moves a grounded component.

- **In the panel:** the **Ground** button, and **Ground** or **Unground** in the tree's menu.
- **Options, with a dash:** `State` is `Toggle`, `On` or `Off`. Typed, the command toggles.
- **In a macro,** with the components selected: `_-AsmGround _State=_On _Enter`

### AsmDrag

Moves a component within the freedom its mates leave. Click the component at the point to grab it by, move the mouse, and click to drop it. Esc puts everything back. A grounded component cannot be dragged.

- **In the panel:** the **Drag** button, and **Drag** in the tree's menu.
- **Options:** none.
- **In a macro:** the point to grab and the point to drop at: `_-AsmDrag 28,25,32 20,33,32`

## Mates

Every mate command asks for two places and shares these options: `Kind` (`Auto`, `Face`, `Edge`, `Vertex`, `Frame`), `Align` (`Default`, `Aligned`, `AntiAligned`, `Closest`), `Flip` (`No`, `Yes`) and, where the mate takes one, `Value`. [Mates](mates.md) explains what each means and what each mate accepts.

### AsmMate

Adds the mate the two picks suggest: Coincident for two flat faces, Concentric for two round things, Tangent for a flat face with a round one.

- **In the panel:** the **Mate** button.
- **Options:** the shared ones, and `Type` to name the mate yourself.
- **In a macro:** `_-AsmMate 40,40,10 122,8,0` or `_-AsmMate _Type=_Parallel 0,40,5 100,15,10`

### AsmCoincident

Two places lie on each other: two faces in one plane, a point on an edge, an edge in a face.

- **In the panel:** the **Coincident** button.
- **Options:** `Kind`, `Align`, `Flip`.
- **In a macro:** `_-AsmCoincident _Align=_AntiAligned 40,40,10 122,8,0`

### AsmConcentric

Two round things share one center line.

- **In the panel:** the **Concentric** button.
- **Options:** `Kind`, `Align`, `Flip`.
- **In a macro:** `_-AsmConcentric 20,25,5 115,15,20`

### AsmDistance

Two places stay a set distance apart. The distance is asked after the two picks.

- **In the panel:** the **Distance** button.
- **Options:** `Kind`, `Align`, `Flip`, `Value`.
- **In a macro,** the distance last: `_-AsmDistance _Align=_AntiAligned 80,40,5 100,15,10 5`

### AsmAngle

Two directions keep a set angle. The angle, in degrees, is asked after the two picks.

- **In the panel:** the **Angle** button.
- **Options:** `Kind`, `Align`, `Flip`, `Value`.
- **In a macro,** the angle last: `_-AsmAngle 80,40,5 100,15,10 30`

### AsmParallel

Two directions stay parallel.

- **In the panel:** the **Parallel** button.
- **Options:** `Kind`, `Align`, `Flip`.
- **In a macro:** `_-AsmParallel _Align=_Aligned 0,40,5 5,25,20`

### AsmPerpendicular

Two directions stay at a right angle.

- **In the panel:** the **Perpendicular** button.
- **Options:** `Kind`, `Align`, `Flip`.
- **In a macro:** `_-AsmPerpendicular 80,40,5 100,15,10`

### AsmTangent

A round face keeps touching a flat face or another round face.

- **In the panel:** the **Tangent** button.
- **Options:** `Kind`, `Align`, `Flip`.
- **In a macro:** `_-AsmTangent _Kind=_Face 80,40,5 120.1,15,10`. `_Kind=_Face` makes sure the point takes the wall of the hole and not an edge that runs along it.

### AsmInsert

Two round edges share an axis and the flats they lie in meet, like a bolt in a hole. The offset between the flats is asked after the two picks.

- **In the panel:** the **Insert** button.
- **Options:** `Kind`, `Align`, `Flip`, `Value`.
- **In a macro,** the offset last: `_-AsmInsert _Kind=_Edge 20,30.1,30 160,20,30 0`

### AsmLock

Two components keep the position they have to each other. Each pick takes the whole component, wherever you click it.

- **In the panel:** the **Lock** button.
- **Options:** none.
- **In a macro:** `_-AsmLock 40,40,10 122,8,0`

## Changing mates

### AsmEditMate

Changes a mate's value or alignment, or flips it, and solves again. A change that the other mates do not allow is refused and nothing moves.

- **In the panel:** the **Apply** button of the editor under the tree. A double-click on a mate, and **Edit** or **Flip** in the tree's menu, start the same command.
- **Options:** the mate's name first. Then `Value`, `Align` (`Keep`, `Aligned`, `AntiAligned`) and `Flip` (`No`, `Yes`).
- **In a macro:** `_-AsmEditMate "Distance1" _Value=12.5 _Enter` or `_-AsmEditMate "Distance1" _Flip=_Yes _Enter`

### AsmSuppress

Switches mates off, or back on. A suppressed mate stays in the model and takes no part in solving.

- **In the panel:** the **Suppressed** box of the editor, and **Suppress** or **Unsuppress** in the tree's menu.
- **Options:** the mates' names, one after another. `State` is `Toggle`, `On` or `Off`.
- **In a macro:** `_-AsmSuppress "Distance1" _State=_On _Enter`

### AsmDeleteMate

Deletes mates.

- **In the panel:** **Delete** in the tree's menu, or the Delete key with mates selected in the tree.
- **Options:** the mates' names, one after another.
- **In a macro:** `_-AsmDeleteMate "Distance1" "Parallel1" _Enter`

## Solving

### AsmSolve

Solves the whole assembly and prints a report: every mate and every component with its status. Mates are solved for you as you work, so this is for checking, and for after you turned solving after moves off.

- **In the panel:** the **Solve** button.
- **Options:** none.
- **In a macro:** `_AsmSolve`

## Tools

[Tools](tools.md) explains what each of these is for.

### AsmDof

Prints how each component can still move: grounded, fixed by its mates, or the number of free movements it has left.

- **In the panel:** the **Freedom** button.
- **Options:** none.
- **In a macro:** `_AsmDof`

### AsmInterference

Reports the components that take up the same space, and how much of it. With two or more components selected it compares those; otherwise it compares them all.

- **In the panel:** the **Interference** button.
- **Options, with a dash:** `Mark` (`Yes` adds the overlaps to the model as solids on the layer `Assembly Mode::Interference`) and `Clear` (deletes them again).
- **In a macro:** `_-AsmInterference _Mark=_Yes _Enter` or `_-AsmInterference _Clear`

### AsmExplode

Spreads the components apart, or brings them back. Typed, it turns the state round each time.

- **In the panel:** the **Explode** button.
- **Options, with a dash:** `State` is `Explode`, `Collapse` or `Toggle`. `Factor` is how far apart: 2 doubles every part's distance from the middle.
- **In a macro:** `_-AsmExplode _State=_Explode _Factor=3 _Enter`

### AsmBom

Lists the parts and how many there are of each. Typed, it prints the list on the command line.

- **In the panel:** the **Bill of materials** button.
- **Options, with a dash:** `Output` is `CommandLine`, `Clipboard` (to paste into a spreadsheet) or `File`. `File` takes the path of a CSV file to write.
- **In a macro:** `_-AsmBom _File "C:\Parts\bom.csv" _Enter`
