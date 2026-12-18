# Limitations

<!-- explain-like-i-am-5 -->

This is the first version of Assembly Mode, an early one. It does the core of assembly modeling: components, mates, a solver and a few tools. This page says plainly what it does not do yet, so that you do not go looking for it.

## Where it runs

- **Rhino 8 for Windows only**, service release 8.20 or later. It has not been tried on Rhino for Mac, and it does not load in Rhino 7.
- **You build it yourself.** It is not in Rhino's package manager yet. See [Installation](installation.md).
- **It was checked by automated tests**, on Rhino 8 for Windows running on .NET 8 and on .NET 10. The tests run the commands, the solver and the panel on a small assembly. Picking with the mouse, dragging and the look of the panel in Rhino's dark mode have not yet been tried by a person clicking through them, so expect rough edges there.

## What you can mate

- **Flat, round and ball-shaped faces, straight and round edges, and corners.** A freeform face or edge has no plane, axis or center to mate, so the command refuses it. Pick a corner or a straight or round edge of the same part instead.
- **Meshes** can be mated by their corner points only.
- **Parts must be rigid.** The solver slides and turns parts; it never scales them. A component that was scaled, stretched or mirrored shows `Not rigid` and stays where it is.

## Kinds of mate that are missing

- **No limits.** A pin in a hole can spin all the way round and a slider can slide forever. There is no way yet to say "between 0 and 90 degrees".
- **No gears, cams, or paths.** Mates relate faces, edges and points. They cannot tie one part's turn to another's.
- **No patterns and no mirrored components.** Ten bolts are ten components with their own mates.

## Components

- **A subassembly is one stiff piece.** A block nested inside a component moves with it and cannot move inside it.
- **A component cannot be swapped** for another part while keeping its mates. Delete its mates, replace the part, and mate it again.
- **A copy keeps the name** of the component it was copied from. Rename it in Rhino's **Properties** panel.
- **A placed part file loses some things.** Blocks, annotations and lights inside the part file are left out, and the command line says how many.

## The solver

- **Which way a part ends up facing.** When a part has to come a long way and its mates do not say which way it should face, it may end up turned differently from what you pictured. Add the mate that says so, such as a Parallel, or use **Align** and **Flip**.
- **A mate that cannot hold is refused.** That is on purpose: the assembly is never left half solved. The message names the mates in the way.
- **Large groups.** Parts are solved in groups that mates tie together. A group of a few dozen parts solves in a blink. Counting the remaining freedom gets slower as a group grows, and takes most of a second for 50 parts in one group. Above 100 parts in one group the freedom is no longer counted, and those parts show `Unknown`.
- **Too many mates is fine.** Two mates that say the same thing do not conflict. Only mates that contradict each other do.

## Picking

- **A typed point on a seam.** A round face has a seam, an edge running along it where the surface closes. A point typed exactly on the seam finds that edge, not the face. Use `Kind=Face`, a point elsewhere on the face, or a point on the face's center line.
- **A click while another command runs.** Clicking a row in the tree while a Rhino command is asking for objects does not change the selection in the viewport.

## The tools

- **Interference compares closed solids only.** Open surfaces, meshes and SubD objects are left out and counted in the report. Parts that only touch are listed as touching.
- **Explode has one shape.** Every free part moves straight away from the middle by one factor. You cannot set a direction or an order per part, and no trail lines are drawn.
- **The bill of materials has fixed columns**: item, part, quantity, description and source. It counts by block, so two blocks that happen to look alike are two lines.
- **Freedom is a number.** The tree says how many ways a part can still move, not which ways. Drag the part to see.

## The panel

- **There is no toolbar file.** The buttons live in the panel. Any command can still be put on a Rhino toolbar button of your own as a macro; see [Commands](commands.md).
- **Dark mode.** The icons were chosen to stay readable on a light and on a dark panel, but the panel as a whole has not been looked at in Rhino's dark mode.
- **A narrow or short panel.** The panel works down to 220 pixels wide. Narrower than that, or when it is very short, it scrolls.

## Files

- **The assembly is saved inside the `.3dm` file.** Rhino without this plugin opens the model as ordinary blocks, and nothing solves the mates.
- **Newer files.** If a later version of the plugin saves a model in a form this version does not know, this version leaves that assembly untouched, keeps assembly mode off for the model, and says so on the command line. Nothing is lost when you save.
- **Importing** a model into an open one brings its parts, not its mates.

## What is planned

The [roadmap](https://github.com/jhauga/rhino3d-assembly-mode/blob/main/TODO.md) lists what comes next, among them patterns and mirrored components, joints with limits, replacing a component, and subassemblies that can move inside.
