# Tools

<!-- explain-like-i-am-5 -->

Four tools look at the assembly as a whole. Each is a button beside **Tools** in the panel and a command you can type. Three of them only report; the fourth, Explode, moves parts and puts them back.

## Freedom: how can each part still move?

A loose part can move in six ways: it can slide along three directions and turn about three. Each mate takes some of those away. This tool counts what is left.

1. Press **Freedom**, or type `AsmDof`.
2. Read the list on the command line. Press F2 if you need to see more of it.

```text
Freedom: 4 components, 2 free movements in all.
  Base:1  Grounded
  Block:1  Fixed by mates
  Pin:1  1 free
  Pin:2  1 free
```

| Line | Meaning |
| --- | --- |
| `Grounded` | The solver will not move this part. |
| `Fixed by mates` | Its mates leave it no way to move. |
| `1 free` to `6 free` | The number of ways it can still move. |

The tree's status column shows the same words all the time, so the command is mostly for a printed list.

A part with freedom left is not a mistake. A pin that can spin in its hole has `1 free`, and that is usually what you want. Look for parts that have more freedom than you meant: they need another mate.

While the assembly is exploded its mates are paused, so every free part shows `6 free`.

## Interference: do any parts overlap?

Two solid parts cannot take up the same space in the real world. This tool finds the places where they do in the model.

1. To check only some parts, select two or more of them. To check everything, select nothing.
2. Press **Interference**, or type `AsmInterference`.

This is the report for the assembly of the quick start with a second block pushed into the first:

```text
Interference: 5 components, 6 pairs close enough to compare.
  Block:1 and Block:2 overlap by 1500 cubic millimeters.
  Base:1 and Block:1 touch; no overlap was measured.
  Base:1 and Block:2 touch; no overlap was measured.
  Base:1 and Pin:2 touch; no overlap was measured.
  Block:1 and Pin:1 touch; no overlap was measured.
1 pair interferes.
```

- **Overlap** lines are the problems: the two parts share that much volume.
- **Touch** lines are for your information. Faces that only lie on each other, as mated faces do, are not interference.

### See where the overlap is

Type the command with a dash to get its options:

1. Type `-AsmInterference` and press Enter.
2. Click **Mark** so that it reads `Mark=Yes`.
3. Press Enter.

Each overlap is added to the model as a red solid on the layer `Assembly Mode::Interference`, named after its two parts. To delete them again, type `-AsmInterference`, press Enter and click **Clear**.

### What it can and cannot check

Only closed solids can be compared. Open surfaces, meshes and SubD objects are left out, and the last line of the report says how many were.

## Explode: show how it goes together

An exploded view pulls the parts away from each other so that you can see each one.

1. Press **Explode**, or type `AsmExplode`.
2. Press it again to bring the parts back.

![The demo assembly spread apart](images/demo-exploded.png)

Each free part moves straight away from the middle of the assembly. The middle is the center of the grounded parts, so the part everything is built on stays put.

To spread the parts further, use the dash form and set a factor: `-AsmExplode`, then **Factor**. A factor of 2, the usual one, doubles every part's distance from the middle; 3 triples it.

While the assembly is exploded:

- The mates are paused and show `Paused` in the tree, and the panel's first lines end in `exploded`.
- You cannot add a mate or drag a part.
- Where each part stood is saved with the model. You can save, close and open the model, and collapse later.

Collapsing puts every part back where it stood and solves the mates again. A part you moved by hand while it was exploded goes back too.

## Bill of materials: what parts, and how many?

A bill of materials is the parts list of an assembly: each part once, with the number of times it is used.

1. Press **Bill of materials**, or type `AsmBom`.
2. Read the table on the command line.

```text
Bill of materials: 3 parts, 4 components.
  Item  Part   Quantity
     1  Base          1
     2  Block         1
     3  Pin           2
```

Components are counted by their block, so two pins made from the block `Pin` are one line with a quantity of 2. When a part's block has a description, or is linked to a part file, the table gains a **Description** or a **Source** column.

### Get the list into a spreadsheet

Type the command with a dash to choose where the list goes:

1. Type `-AsmBom` and press Enter.
2. Click **Output** and choose **Clipboard**.
3. Press Enter.
4. Paste into your spreadsheet.

To write a file instead, click **File** in step 2, type the path of the file, such as `C:\Parts\bom.csv`, and press Enter twice. The file is a CSV file (comma separated values), which every spreadsheet program opens. An existing file of that name is replaced.

Next: [Scripting](scripting.md), or back to the [commands](commands.md).
