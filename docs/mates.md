# Mates

<!-- explain-like-i-am-5 -->

A mate is a rule between two components, such as "these two faces touch" or "this pin shares an axis with that hole". You pick the two places the rule is about, and the solver moves the parts until the rule holds. From then on it keeps the rule true whenever a part moves.

## Add a mate

1. Press the mate's button in the panel, or type its command, such as `AsmCoincident`.
2. Click the first place: a face, an edge or a corner of one component.
3. Click the second place on another component.
4. For Distance, Angle and Insert, type the value and press Enter.

While you pick, whatever is under the mouse lights up, so you can see what a click will take.

The parts move at once, and the command line reads, for example, `Coincident1 added.` A grounded component stays where it is and the other one comes to it. When both are free to move, the solver moves them as little as it can.

A mate that cannot hold together with the mates you already have is refused. Nothing moves, and the command line names the mates that are in its way.

## What you can pick

| You click | The mate reads it as |
| --- | --- |
| A flat face | A plane |
| A round face, such as the wall of a hole or of a pin | Its axis, and for Tangent its curved surface |
| A ball-shaped face | Its center |
| A cone or a ring-shaped face | Its axis |
| A straight edge | A line |
| A round edge | Its axis, its center or the flat it lies in, whichever the mate needs |
| A corner, or a point object | A point |

A freeform face or edge has no plane, axis or center, so it cannot be mated. The command line says so; pick a corner or a straight or round edge of the same part instead.

The second click never takes the component of the first: a mate is always between two components, or between one component and the world.

### Options while you pick

These show on the command line during a mate command. Click one, or type its first letters.

| Option | What it does |
| --- | --- |
| `Kind` | Limits what a click can take: `Auto` (anything), `Face`, `Edge`, `Vertex` (corners) or `Frame`. Use it when a small edge keeps getting in the way of the face behind it. |
| `Align` | Whether the two places face the same way or opposite ways. See below. |
| `Flip` | Makes the mate the other way round. |
| `Value` | The distance or the angle, for the mates that take one. |
| `Type` | Only in `AsmMate`: the kind of mate, instead of letting the pair decide. |

With `Kind=Frame` you click a component and then choose a part of its own frame: its origin, one of its three planes or one of its three axes. The `World` option that then shows takes the same from the model's world instead, which is how you mate a part to the ground plane with no other component under it.

## Alignment and Flip

Two flat faces can meet in two ways. `AntiAligned` means they face each other, the way a block sits on a table. `Aligned` means they face the same way, so the two faces end up flush, side by side.

- A new Coincident, Distance or Insert between two flat faces starts `AntiAligned`, because that is how solid parts meet.
- Other mates start `Closest`: whichever of the two is nearer to how the parts already stand.
- **Flip** turns a mate round after it is made. A distance goes to the other side of the face. Any other mate changes its alignment.

## The mates

"Free" below is what one loose part can still do after this mate ties it to a part that cannot move. A loose part has six ways to move: it can slide along three directions and turn about three.

### Coincident

Two places lie on each other.

| Pick | Result | Left free |
| --- | --- | --- |
| Two flat faces | The faces lie in one plane | 3: slide two ways along the face, and spin on it |
| Two corners or points | The points stay together | 3: turn any way about the point |
| A point and a straight edge | The point stays on the line of the edge | 4 |
| A point and a flat face | The point stays in the plane of the face | 5 |
| Two straight edges or axes | The two lie on one line | 2: slide along the line, and spin about it |
| A straight edge and a flat face | The edge lies in the plane of the face | 4 |

Command: `AsmCoincident`.

### Concentric

Two round things share one center line: a pin in a hole, a wheel on a shaft.

| Pick | Result | Left free |
| --- | --- | --- |
| Two round faces or round edges | Their axes are one line | 2: slide along the axis, and spin about it |
| A ball-shaped face and another, or a point | Their centers stay together | 3 |

Command: `AsmConcentric`.

### Distance

Two places stay a set distance apart. Type the distance after the two clicks.

| Pick | Result | Left free |
| --- | --- | --- |
| Two flat faces | The faces stay parallel, that far apart | 3 |
| Two points | The points stay that far apart | 5 |
| A point and a flat face, or a point and a straight edge | The point stays that far from the plane or the line | 5 |
| Two straight edges or axes | The two stay parallel, that far apart | 3 |
| A straight edge and a flat face | The edge stays parallel to the face, that far from it | 4 |

Between two faces the distance is measured out of the first face you clicked. **Flip** puts the second face on the other side.

Command: `AsmDistance`.

### Angle

Two directions keep a set angle. Type the angle in degrees after the two clicks.

Pick two flat faces, two straight edges, or one of each. Round faces count by their axis. It leaves 5 free.

Command: `AsmAngle`.

### Parallel

Two directions stay parallel. Nothing is said about how far apart the parts are.

| Pick | Left free |
| --- | --- |
| Two flat faces, or two straight edges or axes | 4 |
| A straight edge and a flat face | 5 |

Command: `AsmParallel`.

### Perpendicular

Two directions stay at a right angle.

| Pick | Left free |
| --- | --- |
| Two flat faces, or two straight edges or axes | 5 |
| A straight edge and a flat face: the edge stands straight up from the face | 4 |

Command: `AsmPerpendicular`.

### Tangent

A curved surface keeps touching another surface along a line or at a point, the way a roller rests on a table.

| Pick | Left free |
| --- | --- |
| A flat face and a round face | 4 |
| A flat face and a ball-shaped face | 5 |
| Two round faces | 3 |

Pick the round face itself, not its edge. The alignment here records the side: which side of the flat face the round part is on, or whether two round faces touch from outside or one sits inside the other.

Command: `AsmTangent`.

### Insert

Two round edges share an axis and the flats they lie in meet: a bolt in a hole with its head down on the plate. It is a Concentric and a Coincident in one mate.

Pick the round edge of the hole and the round edge under the head. Type an offset, or press Enter for 0. It leaves 1 free: the part can spin.

Command: `AsmInsert`.

### Lock

Two components keep the position they have to each other, as if they were glued. Pick the two components anywhere. It leaves nothing free between the two.

Command: `AsmLock`.

### Let the pair decide

`AsmMate`, the first button beside **Mates**, takes the mate the two picks suggest: two flat faces give Coincident, two round things give Concentric, a flat face with a round face or a ball gives Tangent, and anything with a point gives Coincident.

## What the tree says about a mate

| Status | Meaning | What to do |
| --- | --- | --- |
| `Solved` | The mate holds. | Nothing. |
| `Conflict` | The mate cannot hold together with the others. | Edit or delete one of the mates involved. |
| `Suppressed` | You switched the mate off. It stays in the list and takes no part in solving. | Unsuppress it when you want it back. |
| `Missing` | One of its components was deleted. | Undo the delete, or delete the mate. |
| `Broken` | The face or edge it was made on is gone, because the part was edited. | Delete the mate and make it again. |
| `Paused` | The assembly is exploded, so no mate is being solved. | Collapse the assembly. |

## Change a mate

Click a mate in the tree. Its two places are drawn in the viewport in two colours, and the mate opens in the editor under the tree.

- **Change the value or the alignment.** Type the new value or choose the alignment, then press **Apply**. A change that the other mates do not allow is refused and nothing moves.
- **Suppress.** Tick **Suppressed** to switch the mate off without losing it.
- **Flip, suppress or delete from the tree.** Right-click the mate and choose from the menu. The Delete key deletes the selected mates.

Each change is one step for Ctrl+Z.

## The same words in other programs

If you know another assembly modeler, this table maps its words to the ones used here.

| Assembly Mode | SolidWorks | Inventor |
| --- | --- | --- |
| Coincident, anti-aligned | Coincident | Mate |
| Coincident, aligned | Coincident, aligned | Flush |
| Concentric | Concentric | Mate, axis to axis |
| Distance | Distance | Mate or Flush with an offset |
| Angle | Angle | Angle |
| Parallel, Perpendicular | Parallel, Perpendicular | Angle of 0 or 90 |
| Tangent | Tangent | Tangent |
| Insert | Concentric plus Coincident | Insert |
| Lock | Lock | Rigid joint |
| Ground | Fix | Grounded |

Next: [Commands](commands.md).

SolidWorks is a registered trademark of Dassault Systemes SolidWorks Corporation. Autodesk and Inventor are registered trademarks or trademarks of Autodesk, Inc. Assembly Mode is not affiliated with, sponsored by or endorsed by either company.
