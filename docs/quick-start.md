# Quick start

<!-- explain-like-i-am-5 -->

This page builds a small assembly from start to finish: a base plate, a block that sits on it, and two pins. It takes about fifteen minutes and uses every main idea: components, mates, the solver and the panel.

![A base plate with a block seated on it and two pins](images/demo-assembled.png)

You need the plugin loaded in Rhino 8. If typing `AssemblyMode` does nothing, do the [installation](installation.md) first.

## 1. Model the three parts

Start a new model in millimeters and draw three solids. Each one must be a single closed solid.

| Part | What to draw | Where |
| --- | --- | --- |
| Base | A box 80 long, 50 wide and 10 high, with two round holes of radius 5.1 straight through it | One corner at `0,0,0`. The holes are centered at `20,25` and `60,25`. |
| Block | A box 30 by 30 and 20 high, with one round hole of radius 5.1 straight through its middle | One corner at `100,0,0`, so the hole is centered at `115,15`. |
| Pin | A cylinder of radius 5 and height 30, with a head of radius 8 and height 4 on top, joined into one solid | Standing on the ground plane, centered at `160,15`. |

Rhino's `Box`, `Cylinder`, `BooleanDifference` (for the holes) and `BooleanUnion` (for the pin's head) are enough.

The parts stand apart on purpose, so you can reach every face. The exact positions only matter if you use the macros at the end of this page.

## 2. Open the panel

1. Type `AssemblyMode` on the command line.
2. Press Enter.

The Assembly Mode panel opens and its **Assembly mode** box is ticked. The tree lists `Components (0)` and `Mates (0)`.

The panel has five parts. You will use the toolbar to add things and the tree to see them.

![The parts of the panel: header, toolbar, tree, mate editor and footer](images/panel.svg)

## 3. Turn the parts into components

A component is a part the assembly knows about. Making one turns your solid into a block (Rhino's way of keeping geometry in one place and showing it somewhere else) without moving it.

1. Click the base plate to select it.
2. In the panel, press **Make**, the first button beside **Components**.
3. Type `Base` and press Enter.

The command line reads `Base:1 is a component, and grounded because it is the first.` Grounded means the solver never moves this part: everything else is placed against it. The tree now lists `Base:1` with the status `Grounded`.

Do the same three steps for the block, with the name `Block`, and for the pin, with the name `Pin`. The tree lists `Block:1` and `Pin:1`, each with the status `6 free`: nothing holds them yet.

The assembly needs a second pin:

1. Type `Insert` and press Enter.
2. In the dialog, choose the block named `Pin`.
3. Choose to insert it as a block instance and confirm.
4. Click a point beside the first pin.
5. With the new pin still selected, press **Make**.

The command line reads `Pin:2 is a component.`

## 4. Seat the block on the base

Three mates put the block in its place. A mate is a rule between two components that the solver then keeps true. While you pick, the face, edge or corner under the mouse lights up, so you can see what a click will take.

**The block stands on the base.**

1. Press **Coincident**, the second button beside **Mates**.
2. Click the top face of the base.
3. Turn the view until you see the underside of the block.
4. Click the bottom face of the block.

The block jumps so that its bottom face lies on the base's top face. The command line reads `Coincident1 added.`

**The block's hole is over the base's first hole.**

1. Press **Concentric**, the third button beside **Mates**.
2. Click the wall of the base's hole near `20,25`.
3. Click the wall of the block's hole.

The block slides until the two holes share one center line.

**The block is square to the base.**

1. Press **Parallel**.
2. Click the end face of the base at `x = 0`.
3. Click the face of the block that points the same way.

The tree now shows `Block:1` with the status `Fixed by mates`: it has no way left to move.

## 5. Insert the first pin

An Insert mate does what a bolt in a hole does: the two round edges share an axis and their faces meet.

1. Press **Insert**.
2. Click the round edge at the top of the block's hole.
3. Click the round edge under the pin's head, where the shank meets the head.
4. Press Enter to accept an offset of 0.

The pin drops into the block's hole with its head resting on the block. The tree shows `Pin:1` with the status `1 free`: it can still spin.

## 6. Seat the second pin in the base

1. Press **Concentric**.
2. Click the wall of the base's second hole, near `60,25`.
3. Click the shank of the second pin.
4. Press **Coincident**.
5. Click the top face of the base.
6. Click the flat ring under the head of the second pin.

The second pin now sits in the base with its head resting on the base's top face.

## 7. Look at what you built

The panel's first lines read `4 components, 6 mates, OK`.

![The Assembly Mode panel listing four components and six mates](images/panel.png)

| Component | Status | Why |
| --- | --- | --- |
| `Base:1` | `Grounded` | It was the first component. |
| `Block:1` | `Fixed by mates` | Three mates leave it no way to move. |
| `Pin:1` | `1 free` | It can spin in the block's hole. |
| `Pin:2` | `1 free` | It can spin in the base's hole. |

Click a mate in the tree, such as `Insert1`. Its two round edges are drawn in the viewport in two colours, and the mate opens in the editor under the tree.

## 8. Try it out

- **Drag a part.** Press **Drag**, click a pin's head near its rim, and move the mouse. The pin spins, because spinning is all its mates allow. Click to drop it, or press Esc to put it back.
- **Move the base.** Select the base and use Rhino's own `Move`. The block and both pins follow. A grounded part is one the solver will not move; you still can.
- **Check the mates.** Press **Solve**. The command line lists every mate and every component with its status.
- **Spread the assembly apart.** Press **Explode**. Each free part moves away from the middle. Press **Explode** again to bring them back.
- **Undo.** Press Ctrl+Z. Each mate, each drag and each solve is one step.
- **Save.** Save the model as usual. The assembly is stored inside the `.3dm` file and is there when you open it again.

![The same assembly spread apart](images/demo-exploded.png)

## The same steps as macros

Every button runs a command, and every command can be typed or put in a macro. With the three solids drawn exactly where the table in step 1 puts them, the lines below build the same assembly. A macro gives a point instead of a click: the command takes the face, edge or corner that lies at that point.

Select the base plate, then run the first line. Select the block for the second line and the pin for the third. The rest need nothing selected.

```text
_-AsmMakeComponent Base
_-AsmMakeComponent Block
_-AsmMakeComponent Pin
_-Insert Pin _Block 30,0,0 1 0
_SelNone _SelLast _-AsmMakeComponent _Enter
_-AsmCoincident _Align=_AntiAligned 40,40,10 122,8,0
_-AsmConcentric 20,25,5 115,15,20
_-AsmParallel _Align=_Aligned 0,40,5 5,25,20
_-AsmInsert _Kind=_Edge 20,30.1,30 160,20,30 0
_-AsmConcentric 60,25,5 190,15,15
_-AsmCoincident _Align=_AntiAligned 70,10,10 60,31.5,30
```

What the lines do, in order:

- The first three make the components. The word after the command is the name.
- `_-Insert` adds a second instance of the Pin block, 30 to the right of the first, and the line after it makes that instance a component.
- The next three seat the block. `20,25,5` is a point on the center line of the base's hole, which stands for the hole.
- `_-AsmInsert` takes the rim of the block's hole and the rim under the pin's head. `_Kind=_Edge` tells it to look for edges only, and the last `0` is the offset.
- The last two seat the second pin. `60,31.5,30` is a point on the ring under its head.

When the last line has run, the block stands with one corner at `5,10,10`, the first pin's axis is at `20,25` and the second pin's at `60,25`.

## Where to go next

- [Mates](mates.md) explains each kind of mate and what it leaves free.
- [Components](components.md) covers placing part files, grounding and removing.
- [Tools](tools.md) covers interference, explode and the bill of materials.
- [Commands](commands.md) lists every command with its options.
