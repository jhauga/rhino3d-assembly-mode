# Components

<!-- explain-like-i-am-5 -->

A component is a part that the assembly knows about. Only components can be mated, dragged and counted in the bill of materials. Everything else in your model is left alone.

Under the hood a component is a Rhino block instance (one placed copy of a block) that carries a small mark saying "I am a component". That is why a component moves as one piece, and why ten copies of the same bolt take the space of one.

## Make a component from objects

1. Select the objects that make up one part.
2. Press **Make** in the panel, or type `AsmMakeComponent`.
3. Type a name for the part, such as `Bracket`, and press Enter.

The objects become a block named `Bracket` and one component named `Bracket:1`. Nothing moves. The command line reads `Bracket:1 is a component.`

If you press Enter without typing a name, the block takes the object's own name, or `Part` when it has none.

## Make a component from a block you already have

If the part is already a block instance, the same button marks it as a component and keeps its block:

1. Select the block instance.
2. Press **Make**.

It is named after its block with the next free number: a second instance of the block `Pin` becomes `Pin:2`.

## Place a part file

`AsmPlace` brings in a part that is saved as its own Rhino file.

1. Press **Place**, or type `AsmPlace`.
2. Type or paste the path of the part file, such as `C:\Parts\Bracket.3dm`, and press Enter.
3. Click where the part goes.
4. Click again for each further copy.
5. Press Enter when you have placed them all.

Each click adds one component. The file's geometry is stored in your model as a block and stays linked to the file, so Rhino can update the block when the file changes. Click **Link** on the command line and set it to **No** before the first click if you want the block stored without the link.

## Grounded components

A grounded component is one the solver never moves. Everything else is placed against it, the way a machine is built up from its frame.

- The first component you make is grounded for you, and the command line says so.
- To ground another one, or to free one, select it and press **Ground**. The button turns the state round each time. The tree's menu has the same entry: right-click a component and choose **Ground** or **Unground**.
- Grounded only stops the solver. You can still move a grounded component yourself with Rhino's `Move`, and the parts mated to it follow.

An assembly needs at least one grounded component, or a mate to the world's own planes and axes. Without one, the whole assembly is free to float.

## What the tree says about a component

| Status | Meaning |
| --- | --- |
| `Grounded` | The solver will not move it. |
| `Fixed by mates` | Its mates leave it no way to move. |
| `1 free`, `2 free`, up to `6 free` | The number of ways it can still move. A loose part has six: it can slide along three directions and turn about three. |
| `Not rigid` | It was scaled, stretched or mirrored. See below. |

Click a component's row and the part is selected in the viewport. Select a part in the viewport and its row is selected in the tree. The small arrow beside a component opens the list of its own mates.

## Names

A component is named after its block and a number: `Bracket:1`, `Bracket:2`. To rename one, select it and change its name in Rhino's **Properties** panel. The tree shows the new name.

## Remove a component

Right-click the component in the tree and choose **Remove from assembly**, or select it and type `AsmRemove`. The part stops being a component and its mates are deleted. The block itself stays in your model.

Deleting a component with the Delete key takes the part out of the model. Its mates stay in the tree with the status `Missing` until you delete them, or until you undo and the part comes back.

## Things worth knowing

- **Copies.** A component copied with Rhino's `Copy` is a new component with no mates. It keeps the name of the one it was copied from, so rename it in **Properties**.
- **Blocks inside blocks.** A block nested inside a component moves with it as one piece, and its faces and edges can be mated like any others.
- **Scaled or mirrored parts.** The solver only slides and turns parts. A component that was scaled, stretched or mirrored shows `Not rigid`, and the solver leaves it where it is.
- **Editing a part.** When you edit a component's block, its mates look for the faces and edges they were made on. A mate whose face or edge is gone shows `Broken`; delete it and make it again.
- **Saving.** The marks are stored on the objects and the mates in the model file, so the assembly is saved with the `.3dm` and nothing else is needed.

Next: [Mates](mates.md).
