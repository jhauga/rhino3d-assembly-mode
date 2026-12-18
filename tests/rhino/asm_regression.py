# -*- coding: utf-8 -*-
"""
Regression suite: the demo assembly end to end. The cases run in order on one
document and build on each other: components, mates, a refused mate, editing,
suppressing, deleting and undoing, saving and reopening, the commands in their
scripted form, and the tools: freedom, interference, explode and the bill of
materials.

The demo assembly, once solved:

    Base:1   grounded, at the identity
    Block:1  on the Base top, its hole on the Base hole at (20, 25), its x = 0
             face parallel to the Base's: no rotation, translation (5, 10, 10)
    Pin:1    inserted into the Block's hole: axis up through (20, 25), origin
             at (20, 25, 0); free to spin
    Pin:2    in the Base hole at (60, 25) with its head on the Base top: axis up,
             origin at (60, 25, -20); free to spin
"""

import json
import os

import System
import Rhino

import asm_harness as h
import asm_model as m

SUITE = h.Suite("regression", "the demo assembly end to end")

G = Rhino.Geometry
POSE = 1e-6

# What the cases hand on to each other: ids by name.
S = {}


def tolerance(ctx):
    return ctx.doc.ModelAbsoluteTolerance


def near(actual, expected, tolerance_value, what):
    worst = m.largest_difference(actual, expected)
    h.ok(worst <= tolerance_value, "%s: expected %r, got %r (off by %r)" % (what, expected, tuple(actual), worst))


def add_mate(ctx, kind, a, ref_a, b, ref_b, value=0.0, align=""):
    name = str(ctx.api.AddMate(kind, a, ref_a, b, ref_b, value, align))
    h.ok(len(name) > 0, "%s between %s and %s was refused: %s" % (kind, a, b, ctx.api.LastMessage))
    return name


def select_only(ctx, object_id):
    ctx.doc.Objects.UnselectAll()
    ctx.doc.Objects.Select(System.Guid(str(object_id)))


# ---- Components -------------------------------------------------------------


@SUITE.case("1 the Base solid becomes the component Base:1, grounded, in place")
def make_base(ctx):
    doc = ctx.doc
    solid = m.base_solid(tolerance(ctx))
    box = solid.GetBoundingBox(True)
    solid_id = m.add_solid(doc, solid, "Base solid")

    made = str(ctx.api.MakeComponent(solid_id, "Base"))
    h.ok(len(made) > 0, "MakeComponent returned nothing: %s" % ctx.api.LastMessage)
    S["Base:1"] = made

    obj = h.not_none(m.find(doc, made), "the component object")
    h.equal(str(obj.GetType().Name), "InstanceObject", "the component is a block instance")
    h.equal(str(obj.Attributes.Name), "Base:1", "its name")
    h.equal(str(obj.Attributes.GetUserString("AssemblyMode.Component")), "1", "the component mark")
    h.equal(str(obj.Attributes.GetUserString("AssemblyMode.Grounded")), "1", "the first component is grounded")
    h.equal(str(obj.InstanceDefinition.Name), "Base", "the block's name")
    h.ok(not m.exists(doc, solid_id), "the loose solid is gone")

    after = obj.Geometry.GetBoundingBox(True)
    near([after.Min.X, after.Min.Y, after.Min.Z, after.Max.X, after.Max.Y, after.Max.Z],
         [box.Min.X, box.Min.Y, box.Min.Z, box.Max.X, box.Max.Y, box.Max.Z], 1e-9, "the block's bounding box")
    near(m.matrix(doc, made), [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1], 0.0, "it stands at the identity")
    h.contains(str(ctx.api.LastMessage), "grounded", "the message says it was grounded")
    h.ok(bool(ctx.api.IsModeOn), "making a component turned assembly mode on")

    entry = h.not_none(m.component(ctx.api, "Base:1"), "Base:1 in the report")
    h.equal(entry["status"], "Grounded", "Base:1's status")


@SUITE.case("2 a second and a third component are not grounded")
def make_block_and_pins(ctx):
    doc = ctx.doc
    block = str(ctx.api.MakeComponent(m.add_solid(doc, m.block_solid(tolerance(ctx)), "Block solid"), "Block"))
    pin = str(ctx.api.MakeComponent(m.add_solid(doc, m.pin_solid(tolerance(ctx)), "Pin solid"), "Pin"))
    h.ok(len(block) > 0 and len(pin) > 0, "MakeComponent failed: %s" % ctx.api.LastMessage)
    S["Block:1"] = block
    S["Pin:1"] = pin

    for name in ("Block:1", "Pin:1"):
        obj = m.find(doc, S[name])
        h.equal(str(obj.Attributes.Name), name, "name")
        h.equal(str(obj.Attributes.GetUserString("AssemblyMode.Component")), "1", name + " is a component")
        h.ok(obj.Attributes.GetUserString("AssemblyMode.Grounded") is None, name + " is not grounded")

    # A second pin: another instance of the same block, marked as it is.
    definition = m.find(doc, pin).InstanceDefinition
    loose = str(doc.Objects.AddInstanceObject(definition.Index, G.Transform.Translation(150, 0, 0)))
    second = str(ctx.api.MakeComponent(loose, ""))
    h.equal(second.lower(), loose.lower(), "marking a block instance keeps the object")
    S["Pin:2"] = second
    h.equal(str(m.find(doc, second).Attributes.Name), "Pin:2", "the second pin's name")

    names = sorted(item["name"] for item in m.report(ctx.api)["components"])
    h.equal(names, ["Base:1", "Block:1", "Pin:1", "Pin:2"], "the components")
    h.equal(m.component(ctx.api, "Block:1")["status"], "6 free", "an unmated component has all six movements")

    # Knock every free part off its seat, so that the mates have work to do.
    m.move(doc, S["Block:1"], m.knocked(25, (1, 1, 1), (70, -30, 40)))
    m.move(doc, S["Pin:1"], m.knocked(30, (1, 0, 0), (60, 10, 50)))
    m.move(doc, S["Pin:2"], m.knocked(-40, (0, 1, 0), (-30, 80, 20)))
    # A move keeps the object and its marks.
    h.equal(str(m.find(doc, S["Block:1"]).Attributes.Name), "Block:1", "the name survives a move")


# ---- Mates ------------------------------------------------------------------


@SUITE.case("3 Coincident, Concentric and Parallel seat Block:1")
def seat_block(ctx):
    doc = ctx.doc
    block = S["Block:1"]

    first = add_mate(ctx, "Coincident", "Base:1", "face:40,40,10", "Block:1", m.local(doc, block, "face", 22, 8, 0), 0.0, "AntiAligned")
    h.equal(first, "Coincident1", "the first mate's name")
    second = add_mate(ctx, "Concentric", "Base:1", "face:25.1,25,5", "Block:1", m.local(doc, block, "face", 20.1, 15, 10))
    h.equal(second, "Concentric1", "the second mate's name")
    third = add_mate(ctx, "Parallel", "Base:1", "face:0,40,5", "Block:1", m.local(doc, block, "face", 0, 22, 10), 0.0, "Aligned")
    h.equal(third, "Parallel1", "the third mate's name")

    near(m.matrix(doc, block), [1, 0, 0, 5, 0, 1, 0, 10, 0, 0, 1, 10, 0, 0, 0, 1], POSE, "Block:1's placement")
    h.equal(m.statuses(ctx.api), {"Coincident1": "Solved", "Concentric1": "Solved", "Parallel1": "Solved"}, "the mates")
    h.equal(m.component(ctx.api, "Block:1")["status"], "Fixed by mates", "Block:1's status")
    h.equal(m.report(ctx.api)["status"], "Solved", "the assembly")

    stored = m.model(ctx.api)
    h.equal(stored["schema"], 1, "the stored model's schema")
    h.equal([item["name"] for item in stored["mates"]], ["Coincident1", "Concentric1", "Parallel1"], "the stored mates")
    h.equal(stored["mates"][0]["a"]["signature"]["type"], "Plane", "the Base top is a plane")
    h.equal(stored["mates"][1]["a"]["signature"]["type"], "Cylinder", "the Base hole is a cylinder")


@SUITE.case("4 Insert seats Pin:1 in the Block and leaves it free to spin")
def insert_pin(ctx):
    doc = ctx.doc
    pin = S["Pin:1"]

    # The rim of the Block's hole on its top face, and the rim under the pin's head.
    name = add_mate(ctx, "Insert", "Block:1", "edge:20,30.1,30", "Pin:1", m.local(doc, pin, "edge", 0, 5, 30), 0.0, "AntiAligned")
    h.equal(name, "Insert1", "the mate's name")

    near(m.axis(doc, pin, 2), (0, 0, 1), POSE, "Pin:1 points up")
    near(m.translation(doc, pin), (20, 25, 0), POSE, "Pin:1's origin")
    h.equal(m.component(ctx.api, "Pin:1")["status"], "1 free", "Pin:1's status")
    h.equal(m.component(ctx.api, "Block:1")["status"], "Fixed by mates", "Block:1 is still held")
    near(m.matrix(doc, S["Block:1"]), [1, 0, 0, 5, 0, 1, 0, 10, 0, 0, 1, 10, 0, 0, 0, 1], POSE, "Block:1 did not move")


@SUITE.case("5 Concentric and Coincident seat Pin:2 in the Base")
def seat_second_pin(ctx):
    doc = ctx.doc
    pin = S["Pin:2"]

    add_mate(ctx, "Concentric", "Base:1", "face:65.1,25,5", "Pin:2", m.local(doc, pin, "face", 0, 5, 15))
    # The ring under the pin's head on the Base top.
    add_mate(ctx, "Coincident", "Base:1", "face:40,40,10", "Pin:2", m.local(doc, pin, "face", 0, 6.5, 30), 0.0, "AntiAligned")

    near(m.axis(doc, pin, 2), (0, 0, 1), POSE, "Pin:2 points up")
    near(m.translation(doc, pin), (60, 25, -20), POSE, "Pin:2's origin")
    h.equal(m.component(ctx.api, "Pin:2")["status"], "1 free", "Pin:2's status")

    report = m.report(ctx.api)
    h.equal(report["status"], "Solved", "the assembly")
    h.equal(report["freedom"], 2, "two spins are left in the whole assembly")
    h.equal(sorted(m.statuses(ctx.api).keys()),
            ["Coincident1", "Coincident2", "Concentric1", "Concentric2", "Insert1", "Parallel1"], "the six mates")
    h.ok(all(status == "Solved" for status in m.statuses(ctx.api).values()), "every mate is solved")


@SUITE.case("6 a Distance that contradicts a Coincident is refused and nothing moves")
def refuse_conflict(ctx):
    doc = ctx.doc
    before = dict((name, m.matrix(doc, S[name])) for name in S)
    count = len(m.model(ctx.api)["mates"])

    # The same two faces Coincident1 holds together, now asked to be 5 apart.
    name = str(ctx.api.AddMate("Distance", "Base:1", "face:40,40,10", "Block:1", "face:27,18,10", 5.0, "AntiAligned"))

    h.equal(name, "", "the mate was refused")
    h.contains(str(ctx.api.LastMessage), "Coincident1", "the message names the mate in its way")
    h.contains(m.report(ctx.api)["message"], "Coincident1", "the report names it too")
    h.equal(len(m.model(ctx.api)["mates"]), count, "the mate count")
    for name_of in S:
        near(m.matrix(doc, S[name_of]), before[name_of], 0.0, name_of + " did not move")
    h.ok(all(status == "Solved" for status in m.statuses(ctx.api).values()), "every mate is still solved")


# ---- Editing ----------------------------------------------------------------


@SUITE.case("12 suppressing Concentric1 frees Block:1 to slide; restoring it holds it again")
def suppress_and_restore(ctx):
    h.ok(bool(ctx.api.Suppress("Concentric1", True)), "Suppress failed: %s" % ctx.api.LastMessage)
    h.equal(m.mate(ctx.api, "Concentric1")["status"], "Suppressed", "the mate's status")
    # On the Base top with its side held parallel, the Block can slide two ways.
    h.equal(m.component(ctx.api, "Block:1")["status"], "2 free", "Block:1's status while suppressed")
    h.equal(m.model(ctx.api)["mates"][1]["suppressed"], True, "the stored flag")

    h.ok(bool(ctx.api.Suppress("Concentric1", False)), "restoring failed: %s" % ctx.api.LastMessage)
    h.equal(m.mate(ctx.api, "Concentric1")["status"], "Solved", "the mate's status again")
    h.equal(m.component(ctx.api, "Block:1")["status"], "Fixed by mates", "Block:1's status again")
    near(m.matrix(ctx.doc, S["Block:1"]), [1, 0, 0, 5, 0, 1, 0, 10, 0, 0, 1, 10, 0, 0, 0, 1], POSE, "Block:1 did not move")


@SUITE.case("13 editing a Distance from 5 to 12.5 moves the part by the difference")
def edit_distance(ctx):
    doc = ctx.doc
    # A spare block beside the Base, held 5 from the Base's x = 80 face.
    definition = m.find(doc, S["Block:1"]).InstanceDefinition
    spare = str(doc.Objects.AddInstanceObject(definition.Index, G.Transform.Translation(120, 5, 0)))
    h.equal(str(ctx.api.MakeComponent(spare, "")).lower(), spare.lower(), "the spare block is a component")
    spare_name = str(m.find(doc, spare).Attributes.Name)
    h.equal(spare_name, "Block:2", "the spare block's name")

    name = add_mate(ctx, "Distance", "Base:1", "face:80,40,5", spare_name, m.local(doc, spare, "face", 0, 22, 10), 5.0, "AntiAligned")
    h.equal(name, "Distance1", "the mate's name")
    near([m.translation(doc, spare)[0]], [85.0], POSE, "the gap is 5")

    h.ok(bool(ctx.api.EditMate("Distance1", 12.5, "")), "EditMate failed: %s" % ctx.api.LastMessage)
    near([m.translation(doc, spare)[0]], [92.5], POSE, "the gap is 12.5")
    h.equal(m.mate(ctx.api, "Distance1")["value"], 12.5, "the stored value")
    h.equal(m.mate(ctx.api, "Distance1")["status"], "Solved", "the mate")

    # Leave the demo as it was.
    h.ok(bool(ctx.api.DeleteMate("Distance1")), "DeleteMate failed: %s" % ctx.api.LastMessage)
    h.ok(m.mate(ctx.api, "Distance1") is None, "the mate is gone")
    doc.Objects.Delete(System.Guid(spare), True)
    h.equal(len(m.report(ctx.api)["components"]), 4, "four components again")


@SUITE.case("an added mate undoes and redoes in one step, with the move it made")
def undo_redo_mate(ctx):
    doc = ctx.doc
    definition = m.find(doc, S["Block:1"]).InstanceDefinition
    spare = str(doc.Objects.AddInstanceObject(definition.Index, G.Transform.Translation(120, 5, 0)))
    ctx.api.MakeComponent(spare, "")
    spare_name = str(m.find(doc, spare).Attributes.Name)
    yield 2

    start = m.matrix(doc, spare)
    name = add_mate(ctx, "Distance", "Base:1", "face:80,40,5", spare_name, m.local(doc, spare, "face", 0, 22, 10), 5.0, "AntiAligned")
    seated = m.matrix(doc, spare)
    h.ok(m.largest_difference(start, seated) > 1.0, "the mate moved the spare block")
    yield 2

    ctx.run("_Undo")
    yield 3
    h.ok(m.mate(ctx.api, name) is None, "undo removed the mate")
    near(m.matrix(doc, spare), start, 1e-9, "undo put the block back")

    ctx.run("_Redo")
    yield 3
    h.equal(h.not_none(m.mate(ctx.api, name), "the mate after redo")["status"], "Solved", "redo brought the mate back")
    near(m.matrix(doc, spare), seated, 1e-9, "redo moved the block again")

    ctx.api.DeleteMate(name)
    doc.Objects.Delete(System.Guid(spare), True)
    yield 2
    h.equal(len(m.report(ctx.api)["components"]), 4, "four components again")


@SUITE.case("11 deleting Block:1 leaves its mates Missing; undo brings them back")
def delete_and_undo(ctx):
    doc = ctx.doc
    select_only(ctx, S["Block:1"])
    yield 2
    ctx.run("_Delete")
    yield 3
    h.ok(not m.exists(doc, S["Block:1"]), "Block:1 is deleted")

    after = m.statuses(ctx.api)
    for name in ("Coincident1", "Concentric1", "Parallel1", "Insert1"):
        h.equal(after[name], "Missing", name + " after the delete")
    for name in ("Concentric2", "Coincident2"):
        h.equal(after[name], "Solved", name + " after the delete")
    h.equal(len(m.report(ctx.api)["components"]), 3, "three components are left")

    ctx.run("_Undo")
    yield 3
    h.ok(m.exists(doc, S["Block:1"]), "Block:1 is back")
    h.ok(all(status == "Solved" for status in m.statuses(ctx.api).values()),
         "every mate is solved again: %r" % m.statuses(ctx.api))
    h.equal(m.component(ctx.api, "Block:1")["status"], "Fixed by mates", "Block:1's status")


@SUITE.case("18 a scaled copy of a component is not rigid and is not moved")
def scaled_copy(ctx):
    doc = ctx.doc
    stretch = G.Transform.Translation(0, 150, 0) * G.Transform.Scale(G.Point3d.Origin, 2.0)
    copy_id = str(doc.Objects.Transform(System.Guid(S["Block:1"]), stretch, False))
    h.ok(m.exists(doc, copy_id) and copy_id.lower() != S["Block:1"].lower(), "the copy is a new object")
    before = m.matrix(doc, copy_id)

    entry = h.not_none(m.component_by_id(ctx.api, copy_id), "the copy in the report")
    h.equal(entry["status"], "Not rigid", "the copy's status")
    h.equal(entry["rigid"], False, "the copy is not rigid")

    h.ok(bool(ctx.api.Solve()), "the assembly still solves")
    near(m.matrix(doc, copy_id), before, 0.0, "the solve left the copy where it was")
    # A mate to it is judged where it stands: the copy cannot come to meet the Base.
    refused = str(ctx.api.AddMate("Coincident", "Base:1", "face:40,40,10", copy_id, m.local(doc, copy_id, "face", 22, 8, 0), 0.0, "AntiAligned"))
    h.equal(refused, "", "a mate the fixed copy cannot satisfy is refused")
    near(m.matrix(doc, copy_id), before, 0.0, "and the copy still has not moved")

    doc.Objects.Delete(System.Guid(copy_id), True)
    h.equal(len(m.report(ctx.api)["components"]), 4, "four components again")


@SUITE.case("a mate can use geometry inside a nested block, and the world frame")
def nested_and_world(ctx):
    doc = ctx.doc
    # A plate with a pin block nested in it: the pin's shank is geometry one level down.
    plate = m.add_solid(doc, G.Box(G.Plane.WorldXY, G.Interval(400, 440), G.Interval(0, 40), G.Interval(0, 5)).ToBrep(), "Plate solid")
    pin_block = m.find(doc, S["Pin:1"]).InstanceDefinition
    nested = str(doc.Objects.AddInstanceObject(pin_block.Index, G.Transform.Translation(420, 20, 5)))
    made = str(ctx.api.MakeComponent(plate + "," + nested, "Plate"))
    h.ok(len(made) > 0, "MakeComponent failed: %s" % ctx.api.LastMessage)
    h.equal(str(m.find(doc, made).Attributes.Name), "Plate:1", "the component's name")
    h.ok(not m.exists(doc, nested), "the loose pin instance went into the block")
    m.move(doc, made, m.knocked(35, (1, 0.5, 0), (0, 60, 30)))

    # The nested pin's shank on the world's z axis, and the plate's underside on the world's xy plane.
    first = add_mate(ctx, "Concentric", "world", "z", "Plate:1", m.local(doc, made, "face", 420, 25, 20))
    second = add_mate(ctx, "Coincident", "world", "xy", "Plate:1", m.local(doc, made, "face", 405, 5, 0), 0.0, "AntiAligned")

    stored = dict((item["name"], item) for item in m.model(ctx.api)["mates"])
    h.equal(len(stored[first]["b"]["path"]), 1, "the shank is reached through one nested instance")
    h.equal(stored[first]["b"]["signature"]["type"], "Cylinder", "the shank is a cylinder")
    h.equal(stored[first]["a"]["component"], "00000000-0000-0000-0000-000000000000", "the other side is the world")
    h.equal(len(stored[second]["b"]["path"]), 0, "the plate's own face is not nested")

    # The pin's axis, at (420, 20) in the plate, now stands on the world's z axis,
    # and the plate's underside lies on the world's xy plane.
    foot = m.to_world(doc, made, 420, 20, 0)
    head = m.to_world(doc, made, 420, 20, 30)
    near((foot.X, foot.Y, foot.Z), (0, 0, 0), POSE, "the foot of the nested pin's axis")
    near((head.X, head.Y), (0, 0), POSE, "the axis runs along the world's z axis")
    h.equal(m.component(ctx.api, "Plate:1")["status"], "1 free", "the plate can still spin about the pin")
    h.equal(m.mate(ctx.api, first)["a"], "World AxisZ", "how the report words the world reference")

    ctx.api.DeleteMate(first)
    ctx.api.DeleteMate(second)
    doc.Objects.Delete(System.Guid(made), True)
    h.equal(len(m.report(ctx.api)["components"]), 4, "four components again")
    h.equal(len(m.model(ctx.api)["mates"]), 6, "six mates again")


# ---- Saving -----------------------------------------------------------------


@SUITE.case("14 the assembly survives save and reopen, and a solve then moves nothing")
def save_and_reopen(ctx):
    doc = ctx.doc
    path = ctx.artifact_path("regression-saved-%s.3dm" % ctx.runtime)
    if os.path.exists(path):
        os.remove(path)

    stored = str(ctx.api.ModelJson)
    before_status = m.statuses(ctx.api)
    before_pose = dict((name, m.matrix(doc, S[name])) for name in S)
    before_components = dict((item["name"], item["status"]) for item in m.report(ctx.api)["components"])

    yield 2
    saved = ctx.run('_-SaveAs "%s"' % path)
    yield 3
    h.ok(os.path.exists(path), "the model was saved: %r" % saved)
    ctx.artifact(os.path.basename(path), "the demo assembly as the regression suite saved it")

    ctx.run("_-New _None")
    yield 3
    h.equal(len(m.model(ctx.api)["mates"]), 0, "a new model has no mates")
    h.ok(not bool(ctx.api.IsModeOn), "and assembly mode is off in it")

    ctx.run('_-Open "%s"' % path)
    yield 5
    doc = ctx.doc
    h.ok(bool(ctx.api.IsModeOn), "assembly mode is on again after reopening")
    h.equal(str(ctx.api.ModelJson), stored, "the stored model")
    h.equal(m.statuses(ctx.api), before_status, "the mates' statuses")
    h.equal(dict((item["name"], item["status"]) for item in m.report(ctx.api)["components"]),
            before_components, "the components' statuses")
    for name in S:
        h.ok(m.exists(doc, S[name]), name + " is there under the same id")
        near(m.matrix(doc, S[name]), before_pose[name], 0.0, name + " after reopening")

    h.ok(bool(ctx.api.Solve()), "the reopened assembly solves")
    h.equal(m.report(ctx.api)["moved"], [], "the solve moved nothing")
    for name in S:
        near(m.matrix(doc, S[name]), before_pose[name], 1e-9, name + " after the solve")


# ---- Commands, scripted -----------------------------------------------------


@SUITE.case("AssemblyMode, scripted, turns the mode off and on")
def mode_command(ctx):
    yield 2
    off = ctx.run("_-AssemblyMode _Mode=_Off _Panel=_Keep _Enter")
    yield 2
    h.equal(off["result"], "Success", "the command's result")
    h.ok(not bool(ctx.api.IsModeOn), "the mode is off")
    h.equal(m.model(ctx.api)["modeOn"], False, "the stored flag")
    h.equal(len(m.model(ctx.api)["mates"]), 6, "the mates are kept while the mode is off")

    ctx.run("_-AssemblyMode _Mode=_Toggle _Panel=_Keep _Enter")
    yield 2
    h.ok(bool(ctx.api.IsModeOn), "the mode is on again")
    ctx.run("_Undo")
    yield 3
    h.ok(not bool(ctx.api.IsModeOn), "undo turns it off again")
    ctx.run("_Redo")
    yield 3
    h.ok(bool(ctx.api.IsModeOn), "and redo turns it on")


@SUITE.case("AsmSolve prints the report")
def solve_command(ctx):
    yield 2
    outcome = ctx.run("_AsmSolve")
    yield 2
    h.equal(outcome["result"], "Success", "the command's result")
    h.contains(outcome["printed"], "Assembly: Solved", "the status line")
    h.contains(outcome["printed"], "Block:1  Fixed by mates", "a component line")
    h.contains(outcome["printed"], "Insert1", "a mate line")


@SUITE.case("AsmGround, scripted, grounds and frees a component")
def ground_command(ctx):
    doc = ctx.doc
    select_only(ctx, S["Pin:2"])
    yield 2
    ctx.run("_-AsmGround _State=_On _Enter")
    yield 2
    h.equal(str(m.find(doc, S["Pin:2"]).Attributes.GetUserString("AssemblyMode.Grounded")), "1", "Pin:2 is grounded")
    h.equal(m.component(ctx.api, "Pin:2")["status"], "Grounded", "its status")

    select_only(ctx, S["Pin:2"])
    yield 2
    ctx.run("_AsmGround")
    yield 2
    h.ok(m.find(doc, S["Pin:2"]).Attributes.GetUserString("AssemblyMode.Grounded") is None, "typed, the command toggles it free")
    h.equal(m.component(ctx.api, "Pin:2")["status"], "1 free", "its status again")
    h.ok(bool(ctx.api.Ground("Pin:2", True)) and bool(ctx.api.Ground("Pin:2", False)), "the script object does the same")
    doc.Objects.UnselectAll()


@SUITE.case("AsmMakeComponent and AsmRemove, scripted")
def make_and_remove_commands(ctx):
    doc = ctx.doc
    box = G.Box(G.Plane.WorldXY, G.Interval(200, 220), G.Interval(0, 20), G.Interval(0, 20)).ToBrep()
    loose = m.add_solid(doc, box, "Widget solid")
    select_only(ctx, loose)
    yield 2
    ctx.run("_-AsmMakeComponent Widget")
    yield 2
    entry = h.not_none(m.component(ctx.api, "Widget:1"), "the new component")
    widget = entry["id"]
    h.ok(not m.exists(doc, loose), "the loose solid is gone")
    h.equal(entry["grounded"], False, "a later component is not grounded")

    add_mate(ctx, "Coincident", "Base:1", "face:80,40,5", "Widget:1", m.local(doc, widget, "face", 200, 10, 10), 0.0, "AntiAligned")
    h.equal(len(m.model(ctx.api)["mates"]), 7, "the widget has a mate")

    select_only(ctx, widget)
    yield 2
    ctx.run("_AsmRemove")
    yield 2
    h.ok(m.component(ctx.api, "Widget:1") is None, "the widget is no longer a component")
    h.ok(m.exists(doc, widget), "but its block is still in the model")
    h.equal(len(m.model(ctx.api)["mates"]), 6, "its mate went with it")
    doc.Objects.Delete(System.Guid(widget), True)


@SUITE.case("AsmPlace, scripted, adds a part file as a component")
def place_command(ctx):
    doc = ctx.doc
    path = ctx.artifact_path("part-bracket-%s.3dm" % ctx.runtime)
    part = Rhino.FileIO.File3dm()
    part.Objects.AddBrep(G.Box(G.Plane.WorldXY, G.Interval(0, 12), G.Interval(0, 8), G.Interval(0, 4)).ToBrep())
    h.ok(bool(part.Write(path, 8)), "the part file was written")
    stem = os.path.splitext(os.path.basename(path))[0]

    yield 2
    placed = ctx.run('_-AsmPlace "%s" _Link=_Yes 300,0,0 310,40,0 _Enter' % path)
    yield 3
    h.equal(placed["result"], "Success", "the command's result: %s" % placed["printed"])

    first = h.not_none(m.component(ctx.api, stem + ":1"), "the first placed component")
    second = h.not_none(m.component(ctx.api, stem + ":2"), "the second placed component")
    near(m.translation(doc, first["id"]), (300, 0, 0), 1e-9, "the first one's place")
    near(m.translation(doc, second["id"]), (310, 40, 0), 1e-9, "the second one's place")
    definition = m.find(doc, first["id"]).InstanceDefinition
    h.equal(str(definition.UpdateType), "LinkedAndEmbedded", "the block is embedded and linked")
    h.equal(m.find(doc, second["id"]).InstanceDefinition.Index, definition.Index, "both use one block")

    missing = ctx.run('_-AsmPlace "%s" 0,0,0' % ctx.artifact_path("no-such-part.3dm"))
    yield 2
    h.equal(missing["result"], "Failure", "a file that is not there fails")
    h.contains(missing["printed"], "not found", "and the command says why")

    for item in (first, second):
        doc.Objects.Delete(System.Guid(str(item["id"])), True)
    h.equal(len(m.report(ctx.api)["components"]), 4, "four components again")


# ---- Mate commands, picking, dragging and solving after moves ---------------


def spare_block(ctx, shift):
    """A second instance of the Block's block, made a component, at a shift."""
    doc = ctx.doc
    definition = m.find(doc, S["Block:1"]).InstanceDefinition
    spare = str(doc.Objects.AddInstanceObject(definition.Index, G.Transform.Translation(*shift)))
    h.equal(str(ctx.api.MakeComponent(spare, "")).lower(), spare.lower(), "the spare block is a component")
    return spare, str(m.find(doc, spare).Attributes.Name)


def point_text(point):
    return "%s,%s,%s" % (repr(float(point.X)), repr(float(point.Y)), repr(float(point.Z)))


@SUITE.case("7 the mate commands with typed points build the same mates as the script object")
def typed_points(ctx):
    doc = ctx.doc
    # A fresh Base and Block, 1000 up the y axis, the Block knocked off its seat.
    base_block = m.find(doc, S["Base:1"]).InstanceDefinition
    base = str(doc.Objects.AddInstanceObject(base_block.Index, G.Transform.Translation(0, 1000, 0)))
    ctx.api.MakeComponent(base, "")
    h.ok(bool(ctx.api.Ground(base, True)), "the fresh Base is grounded")
    block, block_name = spare_block(ctx, (0, 0, 0))
    m.move(doc, block, m.knocked(25, (1, 1, 1), (70, 970, 40)))
    yield 3
    before = len(m.model(ctx.api)["mates"])

    one = ctx.run("_-AsmCoincident _Align=_AntiAligned 40,1040,10 " + point_text(m.to_world(doc, block, 22, 8, 0)))
    yield 2
    h.equal(one["result"], "Success", "AsmCoincident: %s" % one["printed"])
    # A hole is given by a point on its center line as well as by a point on its wall.
    two = ctx.run("_-AsmConcentric 20,1025,5 " + point_text(m.to_world(doc, block, 15, 15, 10)))
    yield 2
    h.equal(two["result"], "Success", "AsmConcentric: %s" % two["printed"])
    three = ctx.run("_-AsmParallel _Align=_Aligned 0,1040,5 " + point_text(m.to_world(doc, block, 0, 22, 10)))
    yield 2
    h.equal(three["result"], "Success", "AsmParallel: %s" % three["printed"])

    near(m.matrix(doc, block), [1, 0, 0, 5, 0, 1, 0, 1010, 0, 0, 1, 10, 0, 0, 0, 1], POSE, "the fresh Block's placement")
    stored = m.model(ctx.api)["mates"]
    h.equal(len(stored), before + 3, "three mates were added")
    made = stored[before:]
    first = m.model(ctx.api)["mates"][0:3]
    for new, old in zip(made, first):
        h.equal(new["type"], old["type"], "the mate's type")
        h.equal(new["align"], old["align"], new["name"] + "'s alignment")
        h.equal(new["a"]["signature"]["type"], old["a"]["signature"]["type"], new["name"] + "'s first entity")
        h.equal(new["b"]["signature"]["type"], old["b"]["signature"]["type"], new["name"] + "'s second entity")
    h.equal(m.component(ctx.api, block_name)["status"], "Fixed by mates", "the fresh Block's status")

    refused = ctx.run("_-AsmCoincident 5000,5000,5000 0,0,0")
    yield 2
    h.equal(refused["result"], "Failure", "a point with nothing at it fails")

    for item in made:
        ctx.api.DeleteMate(item["name"])
    doc.Objects.Delete(System.Guid(block), True)
    doc.Objects.Delete(System.Guid(base), True)
    yield 2
    h.equal(len(m.report(ctx.api)["components"]), 4, "four components again")
    h.equal(len(m.model(ctx.api)["mates"]), before, "the mate count again")


@SUITE.case("8 moving the grounded Base makes every other component follow")
def follow_the_base(ctx):
    doc = ctx.doc
    before = dict((name, m.matrix(doc, S[name])) for name in S)

    m.move(doc, S["Base:1"], G.Transform.Translation(100, 0, 0))
    h.ok(bool(ctx.api.Settle()), "Settle solved the assembly")
    near(m.translation(doc, S["Base:1"]), (100, 0, 0), 1e-9, "the Base stays where it was put")
    for name in ("Block:1", "Pin:1", "Pin:2"):
        was = before[name]
        near(m.translation(doc, S[name]), (was[3] + 100, was[7], was[11]), POSE, name + " followed by the same vector")
    near(m.matrix(doc, S["Block:1"]), [1, 0, 0, 105, 0, 1, 0, 10, 0, 0, 1, 10, 0, 0, 0, 1], POSE, "Block:1's placement")
    h.ok(all(status == "Solved" for status in m.statuses(ctx.api).values()), "every mate holds")

    # The same without asking: once Rhino is idle the others follow by themselves.
    m.move(doc, S["Base:1"], G.Transform.Translation(-100, 0, 0))
    yield h.until(lambda: abs(m.translation(doc, S["Block:1"])[0] - 5.0) < POSE, 10, "Block:1 to follow the Base home")
    for name in ("Block:1", "Pin:1", "Pin:2"):
        was = before[name]
        near(m.translation(doc, S[name]), (was[3], was[7], was[11]), POSE, name + " is home again")


@SUITE.case("9 a part moved off its mates goes back onto them")
def back_onto_mates(ctx):
    doc = ctx.doc
    m.move(doc, S["Block:1"], m.knocked(12, (0, 1, 0.3), (9, -4, 6)))
    h.ok(m.largest_difference(m.matrix(doc, S["Block:1"]), [1, 0, 0, 5, 0, 1, 0, 10, 0, 0, 1, 10, 0, 0, 0, 1]) > 1.0, "the Block was moved")

    h.ok(bool(ctx.api.Settle()), "Settle solved the assembly")
    near(m.matrix(doc, S["Block:1"]), [1, 0, 0, 5, 0, 1, 0, 10, 0, 0, 1, 10, 0, 0, 0, 1], POSE, "Block:1 is back on its mates")
    near(m.translation(doc, S["Pin:1"]), (20, 25, 0), POSE, "Pin:1 is still in the Block")
    yield 3


@SUITE.case("a Move command is followed by a solve, and two undos step back through both")
def move_command_and_undo(ctx):
    doc = ctx.doc
    home = dict((name, m.matrix(doc, S[name])) for name in S)
    select_only(ctx, S["Base:1"])
    yield 2
    ctx.run("_-Move 0,0,0 0,0,40")
    yield h.until(lambda: abs(m.translation(doc, S["Block:1"])[2] - 50.0) < POSE, 10, "the solve after the Move")
    near(m.translation(doc, S["Base:1"]), (0, 0, 40), 1e-9, "the Base was moved by the command")
    near(m.translation(doc, S["Pin:2"]), (60, 25, 20), POSE, "Pin:2 followed")

    ctx.run("_Undo")
    yield 6
    # The solve is undone and is not run again: the Base stays moved, the others are back.
    near(m.translation(doc, S["Base:1"]), (0, 0, 40), 1e-9, "after one undo the Base is still moved")
    near(m.matrix(doc, S["Block:1"]), home["Block:1"], 1e-9, "after one undo Block:1 is back where it was")
    near(m.matrix(doc, S["Pin:2"]), home["Pin:2"], 1e-9, "and so is Pin:2")

    ctx.run("_Undo")
    yield 6
    for name in S:
        near(m.matrix(doc, S[name]), home[name], 1e-9, name + " after the second undo")
    h.ok(all(status == "Solved" for status in m.statuses(ctx.api).values()), "every mate holds again")
    doc.Objects.UnselectAll()


@SUITE.case("10 AsmDistance undoes and redoes in one step")
def distance_undo_redo(ctx):
    doc = ctx.doc
    spare, spare_name = spare_block(ctx, (120, 5, 0))
    yield 2
    start = m.matrix(doc, spare)
    count = len(m.model(ctx.api)["mates"])

    made = ctx.run("_-AsmDistance _Align=_AntiAligned 80,40,5 120,27,10 5")
    yield 3
    h.equal(made["result"], "Success", "AsmDistance: %s" % made["printed"])
    name = m.model(ctx.api)["mates"][-1]["name"]
    h.equal(m.mate(ctx.api, name)["type"], "Distance", "the new mate's type")
    near([m.translation(doc, spare)[0]], [85.0], POSE, "the gap is 5")
    seated = m.matrix(doc, spare)

    ctx.run("_Undo")
    yield 4
    h.equal(len(m.model(ctx.api)["mates"]), count, "undo removed the mate")
    near(m.matrix(doc, spare), start, 1e-9, "undo put the block back")

    ctx.run("_Redo")
    yield 4
    h.equal(h.not_none(m.mate(ctx.api, name), "the mate after redo")["status"], "Solved", "redo brought the mate back")
    near(m.matrix(doc, spare), seated, 1e-9, "redo moved the block again")
    S["spare"] = spare
    S["spare mate"] = name


@SUITE.case("AsmEditMate, AsmSuppress and AsmDeleteMate, scripted")
def edit_suppress_delete_commands(ctx):
    doc = ctx.doc
    spare = S.pop("spare")
    name = S.pop("spare mate")
    yield 2

    edited = ctx.run('_-AsmEditMate "%s" _Value=12.5 _Enter' % name)
    yield 2
    h.equal(edited["result"], "Success", "AsmEditMate: %s" % edited["printed"])
    near([m.translation(doc, spare)[0]], [92.5], POSE, "the gap is 12.5")

    flipped = ctx.run('_-AsmEditMate "%s" _Flip=_Yes _Enter' % name)
    yield 2
    h.equal(flipped["result"], "Success", "AsmEditMate with Flip: %s" % flipped["printed"])
    h.equal(m.mate(ctx.api, name)["value"], -12.5, "a flipped distance is on the other side")
    near([m.translation(doc, spare)[0]], [67.5], POSE, "the block is 12.5 the other way")

    ctx.run('_-AsmSuppress "%s" _State=_On _Enter' % name)
    yield 2
    h.equal(m.mate(ctx.api, name)["status"], "Suppressed", "suppressed by the command")
    ctx.run('_-AsmSuppress "%s" _Enter' % name)
    yield 2
    h.equal(m.mate(ctx.api, name)["status"], "Solved", "toggled back by the command")

    missing = ctx.run('_-AsmDeleteMate "NoSuchMate" _Enter')
    yield 2
    h.equal(missing["result"], "Failure", "a name that is not a mate fails")
    ctx.run('_-AsmDeleteMate "%s" _Enter' % name)
    yield 2
    h.ok(m.mate(ctx.api, name) is None, "the mate is deleted")
    doc.Objects.Delete(System.Guid(spare), True)
    yield 2
    h.equal(len(m.report(ctx.api)["components"]), 4, "four components again")


@SUITE.case("AsmOptions turns solving after moves off and on, and sets the highlight colour")
def options_command(ctx):
    doc = ctx.doc
    home = m.matrix(doc, S["Block:1"])
    yield 2
    ctx.run("_-AsmOptions _AutoSolve=_Off _Enter")
    yield 2
    h.equal(m.model(ctx.api)["settings"]["autoSolve"], False, "the stored setting")

    m.move(doc, S["Base:1"], G.Transform.Translation(10, 0, 0))
    yield 8
    near(m.matrix(doc, S["Block:1"]), home, 0.0, "with it off, the Block does not follow the Base")
    ctx.api.Settle()
    near(m.matrix(doc, S["Block:1"]), home, 0.0, "and Settle moves nothing either while it is off")
    h.equal(m.statuses(ctx.api)["Concentric1"], "Conflict", "the mates the move broke show Conflict")
    m.move(doc, S["Base:1"], G.Transform.Translation(-10, 0, 0))
    yield 3

    ctx.run("_-AsmOptions _AutoSolve=_On _Highlight #3366CC _Enter")
    yield 2
    settings = m.model(ctx.api)["settings"]
    h.equal(settings["autoSolve"], True, "solving after moves is on again")
    h.equal(settings["highlight"], "#3366cc", "the highlight colour")
    h.ok(all(status == "Solved" for status in m.statuses(ctx.api).values()), "every mate holds")
    ctx.run("_-AsmOptions _Highlight #e8590c _Enter")
    yield 2


@SUITE.case("19 after a block is redefined, a mate finds its face again or shows Broken")
def redefine_block(ctx):
    doc = ctx.doc
    # A cube of its own, with one mate on its top face and one on its +x face.
    cube = m.add_solid(doc, G.Box(G.Plane.WorldXY, G.Interval(500, 520), G.Interval(0, 20), G.Interval(0, 20)).ToBrep(), "Cube solid")
    made = str(ctx.api.MakeComponent(cube, "Cube"))
    h.ok(len(made) > 0, "MakeComponent failed: %s" % ctx.api.LastMessage)
    top = add_mate(ctx, "Parallel", "Base:1", "face:40,40,10", "Cube:1", "face:510,10,20", 0.0, "Aligned")
    side = add_mate(ctx, "Parallel", "Base:1", "face:80,40,5", "Cube:1", "face:520,10,10", 0.0, "Aligned")
    h.equal(m.statuses(ctx.api)[top], "Solved", "the top mate before")
    h.equal(m.statuses(ctx.api)[side], "Solved", "the side mate before")
    old_object = [item for item in m.model(ctx.api)["mates"] if item["name"] == top][0]["b"]["object"]

    # The same cube with its +x face leaning: the top is still there, the upright side is not.
    corners = [G.Point3d(500, 0, 0), G.Point3d(520, 0, 0), G.Point3d(520, 20, 0), G.Point3d(500, 20, 0),
               G.Point3d(500, 0, 20), G.Point3d(512, 0, 20), G.Point3d(512, 20, 20), G.Point3d(500, 20, 20)]
    leaning = G.Brep.CreateFromBox(corners)
    definition = m.find(doc, made).InstanceDefinition
    h.ok(bool(doc.InstanceDefinitions.ModifyGeometry(definition.Index, [leaning])), "the block was redefined")
    yield 3

    after = m.statuses(ctx.api)
    h.equal(after[top], "Solved", "the mate on the face that survived")
    h.equal(after[side], "Broken", "the mate on the face that is gone")
    new_object = [item for item in m.model(ctx.api)["mates"] if item["name"] == top][0]["b"]["object"]
    h.ok(new_object != old_object, "the surviving mate is bound to the new geometry")
    h.ok(all(after[name] == "Solved" for name in after if name not in (top, side)), "the demo's mates are untouched")

    ctx.api.DeleteMate(top)
    ctx.api.DeleteMate(side)
    doc.Objects.Delete(System.Guid(made), True)
    yield 2
    h.equal(len(m.report(ctx.api)["components"]), 4, "four components again")


def look_from(ctx, camera, target):
    viewport = ctx.doc.Views.ActiveView.ActiveViewport
    viewport.SetCameraLocations(G.Point3d(*target), G.Point3d(*camera))
    ctx.doc.Views.Redraw()
    return viewport


def under(ctx, viewport, world, kind="Auto"):
    """What the picker finds under the screen position of a point of the world."""
    picker = h.not_none(h.plugin_type(ctx, "AssemblyMode.Core.Runtime.ReferencePicker"), "the picker type")
    screen = viewport.WorldToClient(G.Point3d(*world))
    arguments = System.Array[System.Object]([ctx.doc, viewport, int(round(screen.X)), int(round(screen.Y)), kind])
    return str(picker.GetMethod("Describe").Invoke(None, arguments)).split("|")


@SUITE.case("the picker's own hit test finds the face, the edge and the vertex under the cursor")
def hit_test(ctx):
    yield 2
    viewport = look_from(ctx, (150, -120, 200), (30, 25, 15))
    yield 3

    # Block:1 stands on (5..35, 10..40, 10..30); Pin:1's head covers its top around (20, 25).
    face = under(ctx, viewport, (10, 15, 30))
    h.equal(face[0:2] + face[3:4], ["Block:1", "Face", "plane"], "the middle of the Block's top face")
    # The top face, which the eye sees, and not the bottom face behind it.
    h.close(float(face[5].split(",")[2]), 30.0, 0.5, "the hit is on the top of the Block")
    edge = under(ctx, viewport, (20, 10, 30))
    h.equal(edge[0:2] + edge[3:4], ["Block:1", "Edge", "line"], "the middle of the Block's top front edge")
    vertex = under(ctx, viewport, (35, 10, 30))
    h.equal(vertex[0:2] + vertex[3:4], ["Block:1", "Vertex", "point"], "the Block's top front corner")

    # Restricted to faces, the same corner gives a face of the Block.
    as_face = under(ctx, viewport, (35, 10, 30), "Face")
    h.equal(as_face[0:2], ["Block:1", "Face"], "the corner, faces only")
    # The pin's head is nearer the eye than the Block's top below it.
    head = under(ctx, viewport, (20, 25, 34))
    h.equal(head[0:2] + head[3:4], ["Pin:1", "Face", "plane"], "the top of the pin's head")
    rim = under(ctx, viewport, (20, 17, 34), "Edge")
    h.equal(rim[0:2] + rim[3:4], ["Pin:1", "Edge", "circle"], "the rim of the pin's head")
    # A corner on the far side is hidden by the Block itself.
    hidden = under(ctx, viewport, (5, 40, 10), "Vertex")
    h.equal(hidden, [""], "a vertex behind the part is not picked")
    nothing = under(ctx, viewport, (400, 400, 0))
    h.equal(nothing, [""], "empty space")


@SUITE.case("AsmDrag turns a pin that can only spin, and leaves a grounded part alone")
def drag_command(ctx):
    doc = ctx.doc
    yield 2
    look_from(ctx, (20, 25, 600), (20, 25, 0))
    yield 3
    before = m.matrix(doc, S["Pin:1"])

    # Grab the rim of the pin's head on its +x side and pull it round to its +y side.
    dragged = ctx.run("_-AsmDrag 28,25,32 20,33,32")
    yield 3
    h.equal(dragged["result"], "Success", "AsmDrag: %s" % dragged["printed"])
    near(m.translation(doc, S["Pin:1"]), (20, 25, 0), POSE, "the pin stays in its hole")
    near(m.axis(doc, S["Pin:1"], 2), (0, 0, 1), POSE, "and upright")
    turned = m.to_world(doc, S["Pin:1"], *local_of(before, (28, 25, 32)))
    near((turned.X, turned.Y, turned.Z), (20, 33, 32), 1e-3, "the grabbed point went to where it was pulled")
    h.ok(all(status == "Solved" for status in m.statuses(ctx.api).values()), "every mate holds")

    ctx.run("_Undo")
    yield 4
    near(m.matrix(doc, S["Pin:1"]), before, 1e-9, "one undo puts the pin back")

    grounded = ctx.run("_-AsmDrag 40,40,10 60,40,10")
    yield 2
    h.equal(grounded["result"], "Failure", "a grounded component cannot be dragged")
    h.contains(grounded["printed"], "grounded", "and the command says so")
    near(m.translation(doc, S["Base:1"]), (0, 0, 0), 0.0, "the Base did not move")


def local_of(matrix_before, world):
    """A point of the world in a component's own coordinates, for a rigid placement given as sixteen numbers."""
    r = matrix_before
    d = (world[0] - r[3], world[1] - r[7], world[2] - r[11])
    return (r[0] * d[0] + r[4] * d[1] + r[8] * d[2],
            r[1] * d[0] + r[5] * d[1] + r[9] * d[2],
            r[2] * d[0] + r[6] * d[1] + r[10] * d[2])


@SUITE.case("a drag that is not dropped changes nothing in the model")
def drag_without_drop(ctx):
    doc = ctx.doc
    service = h.not_none(h.plugin_type(ctx, "AssemblyMode.Core.Runtime.AssemblyService"), "the service type")
    before = dict((name, m.matrix(doc, S[name])) for name in S)

    begin = System.Array[System.Object]([doc, System.Guid(S["Pin:1"]), G.Point3d(28, 25, 32), None])
    session = h.not_none(service.GetMethod("BeginDrag").Invoke(None, begin), "the drag session: %s" % begin[3])
    drag_to = [method for method in service.GetMethods() if method.Name == "DragTo" and len(method.GetParameters()) == 4][0]
    step = System.Array[System.Object]([doc, session, G.Point3d(20, 33, 32), True])
    h.ok(bool(drag_to.Invoke(None, step)), "the step solved")
    moves = session.GetType().GetMethod("Moves").Invoke(session, None)
    h.equal(int(moves.Count), 1, "the drag has moved one component so far")
    now = session.GetType().GetMethod("GrabNow").Invoke(session, None)
    near((now.X, now.Y, now.Z), (20, 33, 32), 1e-3, "the grabbed point follows the cursor")

    # Letting go without a click: the session is dropped and the model is as it was.
    for name in S:
        near(m.matrix(doc, S[name]), before[name], 0.0, name + " in the model")


def mate_commands_from_points(dash):
    """
    A case that runs each of the other mate commands with points typed on the
    command line: with "_-" in its scripted form, with "_" as it runs when typed.
    """
    def case(ctx):
        doc = ctx.doc
        first, first_name = spare_block(ctx, (200, 0, 0))
        second, second_name = spare_block(ctx, (260, 0, 0))
        h.ok(bool(ctx.api.Ground(first, True)), "the first spare block is grounded")
        yield 2
        count = len(m.model(ctx.api)["mates"])

        def on_second(x, y, z):
            return point_text(m.to_world(doc, second, x, y, z))

        def run(macro, expected_type):
            outcome = ctx.run(macro)
            h.equal(outcome["result"], "Success", "%s: %s" % (macro, outcome["printed"]))
            stored = m.model(ctx.api)["mates"]
            h.equal(len(stored), count + 1, macro + " added one mate")
            name = stored[-1]["name"]
            h.equal(stored[-1]["type"], expected_type, macro + " made this type")
            h.equal(m.mate(ctx.api, name)["status"], "Solved", name + " holds")
            return name

        # The first block's +x face is the plane x = 230; the second block's -x face starts opposite it.
        name = run(dash + "AsmAngle 230,15,10 %s 30" % on_second(0, 15, 10), "Angle")
        left = m.axis(doc, second, 0)
        h.close(-left[0], 0.8660254037844386, 1e-6, "the two normals are 30 degrees apart")
        h.ok(bool(ctx.api.DeleteMate(name)), "deleted " + name)
        yield 2

        name = run(dash + "AsmPerpendicular 230,15,10 " + on_second(0, 15, 10), "Perpendicular")
        h.close(m.axis(doc, second, 0)[0], 0.0, 1e-6, "the two normals are square to each other")
        ctx.api.DeleteMate(name)
        yield 2

        # The point is on the seam of the hole, which is an edge; Kind=Face takes the wall.
        name = run(dash + "AsmTangent _Kind=_Face 230,15,10 " + on_second(20.1, 15, 10), "Tangent")
        ctx.api.DeleteMate(name)
        yield 2

        name = run(dash + "AsmInsert _Kind=_Edge 215,20.1,20 %s 0" % on_second(15, 20.1, 20), "Insert")
        h.equal(m.component(ctx.api, second_name)["status"], "1 free", "an inserted part can still spin")
        ctx.api.DeleteMate(name)
        yield 2

        name = run(dash + "AsmMate 230,15,10 " + on_second(0, 15, 10), "Coincident")
        ctx.api.DeleteMate(name)
        yield 2
        name = run(dash + "AsmMate _Type=_Parallel 230,15,10 " + on_second(0, 15, 10), "Parallel")
        ctx.api.DeleteMate(name)
        yield 2

        name = run(dash + "AsmLock 230,15,10 " + on_second(15, 15, 20), "Lock")
        h.equal(m.component(ctx.api, second_name)["status"], "Fixed by mates", "a locked part has no freedom left")
        before = m.matrix(doc, second)
        m.move(doc, first, G.Transform.Translation(0, 0, 30))
        h.ok(bool(ctx.api.Settle()), "Settle solved the assembly")
        after = m.matrix(doc, second)
        near([after[3] - before[3], after[7] - before[7], after[11] - before[11]], [0, 0, 30], POSE, "the locked block rose with the first")
        near(after[0:3] + after[4:7] + after[8:11], before[0:3] + before[4:7] + before[8:11], POSE, "and kept its turn")
        ctx.api.DeleteMate(name)

        doc.Objects.Delete(System.Guid(first), True)
        doc.Objects.Delete(System.Guid(second), True)
        yield 2
        h.equal(len(m.report(ctx.api)["components"]), 4, "four components again")
        h.equal(len(m.model(ctx.api)["mates"]), count, "the mate count again")


    return case


SUITE.case("every other mate command completes from typed points")(mate_commands_from_points("_-"))
SUITE.case("the mate commands run the same typed, without the dash")(mate_commands_from_points("_"))


@SUITE.case("commands that ask questions answer them typed too, and making a component undoes and redoes")
def typed_forms(ctx):
    doc = ctx.doc
    yield 2
    count = len(m.model(ctx.api)["mates"])

    # Typed, AsmMakeComponent asks for the new block's name after the objects.
    box = G.Box(G.Plane.WorldXY, G.Interval(300, 320), G.Interval(0, 20), G.Interval(0, 20)).ToBrep()
    loose = m.add_solid(doc, box, "Gadget solid")
    select_only(ctx, loose)
    yield 2
    made = ctx.run("_AsmMakeComponent Gadget")
    yield 3
    h.equal(made["result"], "Success", "AsmMakeComponent, typed: %s" % made["printed"])
    h.not_none(m.component(ctx.api, "Gadget:1"), "the new component")
    h.ok(not m.exists(doc, loose), "the loose solid went into the block")

    ctx.run("_Undo")
    yield 4
    h.ok(m.component(ctx.api, "Gadget:1") is None, "undo took the component back")
    h.ok(m.exists(doc, loose), "and the loose solid is there again")
    ctx.run("_Redo")
    yield 4
    gadget = h.not_none(m.component(ctx.api, "Gadget:1"), "the component after redo")["id"]
    h.ok(not m.exists(doc, loose), "redo put the solid back into the block")
    doc.Objects.UnselectAll()

    # A mate, typed: the gadget's face 5 from the Base's end face.
    base_face = point_text(m.to_world(doc, S["Base:1"], 80, 40, 5))
    added = ctx.run("_AsmDistance _Align=_AntiAligned %s 300,10,10 5" % base_face)
    yield 3
    h.equal(added["result"], "Success", "AsmDistance, typed: %s" % added["printed"])
    stored = m.model(ctx.api)["mates"]
    h.equal(len(stored), count + 1, "one mate was added")
    name = stored[-1]["name"]
    h.equal((stored[-1]["type"], m.mate(ctx.api, name)["status"]), ("Distance", "Solved"), "the new mate")

    edited = ctx.run('_AsmEditMate "%s" _Value=12.5 _Enter' % name)
    yield 3
    h.equal(edited["result"], "Success", "AsmEditMate, typed: %s" % edited["printed"])
    h.equal(m.mate(ctx.api, name)["value"], 12.5, "the edited distance")

    ctx.run('_AsmSuppress "%s" _State=_On _Enter' % name)
    yield 3
    h.equal(m.mate(ctx.api, name)["status"], "Suppressed", "AsmSuppress, typed")
    ctx.run('_AsmSuppress "%s" _State=_Off _Enter' % name)
    yield 3
    h.equal(m.mate(ctx.api, name)["status"], "Solved", "AsmSuppress, typed, back on")

    options = ctx.run("_AsmOptions _AutoSolve=_On _Enter")
    yield 2
    h.equal(options["result"], "Success", "AsmOptions, typed: %s" % options["printed"])

    # A drag, typed: the gadget can slide along the Base's end face and turn on it, so
    # the point it is grabbed by follows a pull along that face all the way.
    face_before = m.to_world(doc, gadget, 300, 10, 10)
    grab = m.to_world(doc, gadget, 310, 10, 20)
    drop = G.Point3d(grab.X, grab.Y + 15, grab.Z)
    dragged = ctx.run("_AsmDrag %s %s" % (point_text(grab), point_text(drop)))
    yield 3
    h.equal(dragged["result"], "Success", "AsmDrag, typed: %s" % dragged["printed"])
    held = m.to_world(doc, gadget, 310, 10, 20)
    near((held.X, held.Y, held.Z), (drop.X, drop.Y, drop.Z), 1e-3, "the grabbed point is where it was dropped")
    h.close(m.to_world(doc, gadget, 300, 10, 10).X, face_before.X, 1e-6, "the mated face kept its distance from the Base")
    h.equal(m.mate(ctx.api, name)["status"], "Solved", "the mate holds after the drag")

    deleted = ctx.run('_AsmDeleteMate "%s" _Enter' % name)
    yield 3
    h.equal(deleted["result"], "Success", "AsmDeleteMate, typed: %s" % deleted["printed"])
    h.ok(m.mate(ctx.api, name) is None, "the mate is deleted")

    doc.Objects.Delete(System.Guid(gadget), True)
    yield 2
    h.equal(len(m.report(ctx.api)["components"]), 4, "four components again")
    h.equal(len(m.model(ctx.api)["mates"]), count, "the mate count again")


# ---- Tools ------------------------------------------------------------------

DEMO = ["Base:1", "Block:1", "Pin:1", "Pin:2"]


def box_center(doc, component_id):
    box = m.find(doc, component_id).Geometry.GetBoundingBox(True)
    return ((box.Min.X + box.Max.X) / 2.0, (box.Min.Y + box.Max.Y) / 2.0, (box.Min.Z + box.Max.Z) / 2.0)


def minus(a, b):
    return tuple(p - q for p, q in zip(a, b))


def on_layer(doc, path):
    """The objects on a layer given by its full path; an empty list when there is no such layer."""
    index = doc.Layers.FindByFullPath(path, -1)
    if index < 0:
        return []
    found = doc.Objects.FindByLayer(doc.Layers[index])
    return [] if found is None else list(found)


@SUITE.case("AsmDof prints each component's remaining freedom")
def freedom(ctx):
    yield 2
    listed = json.loads(str(ctx.api.Dof()))
    h.equal([(item["name"], item["status"]) for item in listed["components"]],
            [("Base:1", "Grounded"), ("Block:1", "Fixed by mates"), ("Pin:1", "1 free"), ("Pin:2", "1 free")],
            "each component's freedom")
    h.equal([item["freedom"] for item in listed["components"]], [0, 0, 1, 1], "the free movements of each")
    h.equal((listed["total"], listed["exploded"]), (2, False), "two spins are left in the whole assembly")
    h.equal([(item["name"], item["status"]) for item in listed["components"]],
            [(item["name"], item["status"]) for item in m.report(ctx.api)["components"]], "the report says the same")

    outcome = ctx.run("_AsmDof")
    h.equal(outcome["result"], "Success", "AsmDof: %s" % outcome["printed"])
    for line in ("Freedom: 4 components, 2 free movements in all.", "Base:1  Grounded", "Block:1  Fixed by mates",
                 "Pin:1  1 free", "Pin:2  1 free"):
        h.contains(outcome["printed"], line, "what AsmDof printed")


@SUITE.case("15 no interference in the demo; an overlapping Block:2 gives one pair of volume 1500")
def interference(ctx):
    doc = ctx.doc
    yield 2
    clean = json.loads(str(ctx.api.Interference()))
    h.equal(clean["components"], 4, "the components compared")
    h.equal(clean["pairs"], [], "the assembled demo has no interference")
    h.equal(clean["skipped"], 0, "every object of the demo is a closed solid")
    ctx.log("        %d pairs close enough to compare; touching: %r"
            % (clean["checked"], [(str(pair["a"]), str(pair["b"])) for pair in clean["touching"]]))

    # A free Block:2 that reaches 15 by 5 into Block:1 over its whole height of 20. It
    # stands on the Base's top without entering it, and clears both pins.
    definition = m.find(doc, S["Block:1"]).InstanceDefinition
    place = G.Transform.Translation(15, 25, 0) * m.xform(doc, S["Block:1"])
    spare = str(doc.Objects.AddInstanceObject(definition.Index, place))
    h.equal(str(ctx.api.MakeComponent(spare, "")).lower(), spare.lower(), "the overlapping block is a component")
    h.equal(str(m.find(doc, spare).Attributes.Name), "Block:2", "its name")
    yield 2

    found = json.loads(str(ctx.api.Interference()))
    h.equal([(pair["a"], pair["b"]) for pair in found["pairs"]], [("Block:1", "Block:2")], "the pairs that interfere")
    h.close(found["pairs"][0]["volume"], 1500.0, 1e-3, "the volume the two blocks share")
    h.equal(found["pairs"][0]["idB"].lower(), spare.lower(), "the pair carries the components' ids")
    h.equal(found["components"], 5, "the components compared")

    unit = str(doc.GetUnitSystemName(True, False, False, False))
    outcome = ctx.run("_AsmInterference")
    h.equal(outcome["result"], "Success", "AsmInterference: %s" % outcome["printed"])
    h.contains(outcome["printed"], "Block:1 and Block:2 overlap by 1500 cubic %s." % unit, "what AsmInterference printed")
    h.contains(outcome["printed"], "1 pair interferes.", "what AsmInterference printed")
    for line in outcome["printed"].splitlines():
        if line.strip() and not line.startswith("Command:"):
            ctx.log("        | " + line.rstrip())
    h.equal(on_layer(doc, "Assembly Mode::Interference"), [], "typed, the command adds nothing to the model")

    # Mark adds the overlap as a solid on a layer of its own; Clear deletes it again.
    marked = ctx.run("_-AsmInterference _Mark=_Yes _Enter")
    yield 2
    h.equal(marked["result"], "Success", "AsmInterference with Mark: %s" % marked["printed"])
    solids = on_layer(doc, "Assembly Mode::Interference")
    h.equal(len(solids), 1, "one overlap was added")
    h.equal(str(solids[0].Attributes.Name), "Block:1 and Block:2", "the overlap is named after its two components")
    box = solids[0].Geometry.GetBoundingBox(True)
    near(sorted([box.Max.X - box.Min.X, box.Max.Y - box.Min.Y, box.Max.Z - box.Min.Z]), [5, 15, 20], 1e-6,
         "the overlap is a box of 15 by 5 by 20")
    h.equal(len(m.report(ctx.api)["components"]), 5, "the overlap is not a component")

    cleared = ctx.run("_-AsmInterference _Clear")
    yield 2
    h.equal(cleared["result"], "Success", "AsmInterference Clear: %s" % cleared["printed"])
    h.equal(on_layer(doc, "Assembly Mode::Interference"), [], "Clear deleted the overlap")

    # With two components selected, only those two are compared.
    doc.Objects.UnselectAll()
    doc.Objects.Select(System.Guid(S["Base:1"]))
    doc.Objects.Select(System.Guid(S["Pin:2"]))
    chosen = ctx.run("_AsmInterference")
    h.contains(chosen["printed"], "Interference: 2 components", "the selected components are the ones compared")
    h.contains(chosen["printed"], "No components interfere.", "the Base and its pin do not interfere")
    doc.Objects.UnselectAll()

    doc.Objects.Delete(System.Guid(spare), True)
    yield 2
    h.equal(len(m.report(ctx.api)["components"]), 4, "four components again")
    h.equal(json.loads(str(ctx.api.Interference()))["pairs"], [], "and no interference again")


@SUITE.case("16 explode moves each free component from the center and pauses the mates; collapse puts all back")
def explode(ctx):
    doc = ctx.doc
    yield 2
    home = dict((name, m.matrix(doc, S[name])) for name in DEMO)
    centers = dict((name, box_center(doc, S[name])) for name in DEMO)
    # The assembly's center is the middle of the grounded Base's box.
    middle = centers["Base:1"]
    near(minus(centers["Block:1"], middle), (-20, 0, 15), 1e-6, "Block:1's center seen from the assembly's center")

    h.ok(bool(ctx.api.Explode(2.0)), "Explode: %s" % ctx.api.LastMessage)
    h.ok(bool(ctx.api.IsExploded), "the assembly is exploded")
    for name in DEMO:
        moved = minus(box_center(doc, S[name]), centers[name])
        expected = (0, 0, 0) if name == "Base:1" else minus(centers[name], middle)
        near(moved, expected, 1e-9, "how far %s moved" % name)
    near(minus(box_center(doc, S["Block:1"]), centers["Block:1"]), (-20, 0, 15), 1e-6, "Block:1 moved by its own offset")
    near(m.matrix(doc, S["Base:1"]), home["Base:1"], 0.0, "the grounded Base stayed")

    h.ok(all(status == "Paused" for status in m.statuses(ctx.api).values()),
         "every mate is paused: %r" % m.statuses(ctx.api))
    stored = m.model(ctx.api)["exploded"]
    h.equal(stored["factor"], 2.0, "the stored factor")
    h.equal(sorted(item["component"].lower() for item in stored["poses"]),
            sorted(S[name].lower() for name in DEMO if name != "Base:1"), "where the three free components stood is stored")
    h.equal(json.loads(str(ctx.api.Dof()))["exploded"], True, "the freedom report says the assembly is exploded")

    # While it is exploded nothing is solved: a part that is moved stays where it is put,
    # and no mate can be added.
    lifted = box_center(doc, S["Pin:1"])
    m.move(doc, S["Pin:1"], G.Transform.Translation(0, 0, 40))
    yield 6
    ctx.api.Settle()
    near(minus(box_center(doc, S["Pin:1"]), lifted), (0, 0, 40), 1e-9, "a part moved while exploded is not pulled back")
    refused = str(ctx.api.AddMate("Lock", "Base:1", "", "Pin:2", "", 0.0, ""))
    h.equal(refused, "", "no mate is added while the assembly is exploded")
    h.contains(str(ctx.api.LastMessage), "exploded", "the message says why")

    h.ok(bool(ctx.api.Collapse()), "Collapse: %s" % ctx.api.LastMessage)
    h.ok(not bool(ctx.api.IsExploded), "the assembly is collapsed")
    for name in DEMO:
        near(m.matrix(doc, S[name]), home[name], 1e-9, name + " after the collapse")
    h.ok(all(status == "Solved" for status in m.statuses(ctx.api).values()), "every mate holds again")
    h.ok(m.model(ctx.api)["exploded"] is None, "nothing of the explode is stored any more")

    h.ok(not bool(ctx.api.Collapse()), "an assembly that is not exploded does not collapse")
    h.ok(not bool(ctx.api.Explode(1.0)), "a factor of 1 is refused")
    h.ok(not bool(ctx.api.IsExploded), "and nothing was exploded by it")


@SUITE.case("AsmExplode explodes and collapses, and one undo takes an explode back")
def explode_command(ctx):
    doc = ctx.doc
    yield 2
    home = dict((name, m.matrix(doc, S[name])) for name in DEMO)
    block = box_center(doc, S["Block:1"])

    exploded = ctx.run("_-AsmExplode _State=_Explode _Factor=3 _Enter")
    yield 3
    h.equal(exploded["result"], "Success", "AsmExplode: %s" % exploded["printed"])
    h.equal(m.model(ctx.api)["exploded"]["factor"], 3.0, "the stored factor")
    near(minus(box_center(doc, S["Block:1"]), block), (-40, 0, 30), 1e-6, "a factor of 3 moves Block:1 twice its offset")

    ctx.run("_Undo")
    yield 4
    h.ok(not bool(ctx.api.IsExploded), "undo took the explode back")
    for name in DEMO:
        near(m.matrix(doc, S[name]), home[name], 1e-9, name + " after the undo")
    h.ok(all(status == "Solved" for status in m.statuses(ctx.api).values()), "every mate holds after the undo")

    ctx.run("_Redo")
    yield 4
    h.ok(bool(ctx.api.IsExploded), "redo exploded it again")
    near(minus(box_center(doc, S["Block:1"]), block), (-40, 0, 30), 1e-6, "Block:1 is out again")

    # Typed, the command turns round whatever the state is.
    toggled = ctx.run("_AsmExplode")
    yield 3
    h.equal(toggled["result"], "Success", "AsmExplode, typed: %s" % toggled["printed"])
    h.ok(not bool(ctx.api.IsExploded), "typed on an exploded assembly, it collapses")
    for name in DEMO:
        near(m.matrix(doc, S[name]), home[name], 1e-9, name + " after the collapse")

    nothing = ctx.run("_-AsmExplode _State=_Collapse _Enter")
    yield 2
    h.equal(nothing["result"], "Nothing", "collapsing a collapsed assembly does nothing")


@SUITE.case("17 the bill of materials counts Base 1, Block 1 and Pin 2, and its CSV has four lines")
def bill_of_materials(ctx):
    doc = ctx.doc
    yield 2
    listed = json.loads(str(ctx.api.Bom()))
    h.equal([(item["item"], item["part"], item["quantity"]) for item in listed["lines"]],
            [(1, "Base", 1), (2, "Block", 1), (3, "Pin", 2)], "the lines")
    h.equal(listed["total"], 4, "the components counted")
    h.equal([item["source"] for item in listed["lines"]], ["", "", ""], "no part is linked to a file")

    outcome = ctx.run("_AsmBom")
    h.equal(outcome["result"], "Success", "AsmBom: %s" % outcome["printed"])
    for line in ("Bill of materials: 3 parts, 4 components.", "Item  Part   Quantity", "1  Base          1",
                 "2  Block         1", "3  Pin           2"):
        h.contains(outcome["printed"], line, "what AsmBom printed")

    path = ctx.artifact_path("regression-bom-%s.csv" % ctx.runtime)
    if os.path.exists(path):
        os.remove(path)
    written = ctx.run('_-AsmBom _File "%s" _Enter' % path)
    yield 2
    h.equal(written["result"], "Success", "AsmBom to a file: %s" % written["printed"])
    h.ok(os.path.exists(path), "the CSV file was written")
    ctx.artifact(os.path.basename(path), "the demo assembly's bill of materials")
    text = h.read_text(path)
    h.ok(text.startswith("\xef\xbb\xbf"), "the file starts with the UTF-8 mark")
    lines = [line for line in text[3:].replace("\r\n", "\n").split("\n") if line]
    h.equal(len(lines), 4, "the CSV's lines")
    h.equal(lines, ["Item,Part,Quantity,Description,Source", "1,Base,1,,", "2,Block,1,,", "3,Pin,2,,"], "the CSV")

    # Output=File asks for the path once the options are done.
    os.remove(path)
    again = ctx.run('_-AsmBom _Output=_File _Enter "%s"' % path)
    yield 2
    h.equal(again["result"], "Success", "AsmBom with Output=File: %s" % again["printed"])
    h.ok(os.path.exists(path), "the CSV file was written again")

    missing = ctx.run('_-AsmBom _File "%s" _Enter' % os.path.join(ctx.artifacts_dir, "no-such-folder", "bom.csv"))
    yield 2
    h.equal(missing["result"], "Failure", "a folder that does not exist fails")
    h.contains(missing["printed"], "was not written", "and the command says so")


# ---- The documentation's own examples ---------------------------------------


def docs_page(ctx, name):
    return h.read_text(os.path.join(ctx.root, "docs", name)).replace("\r\n", "\n")


def fenced(text, language, after):
    """The lines of the first fenced block of a language that follows a given line of the page."""
    lines = text.split("\n")
    if after not in lines:
        return None
    inside = False
    block = []
    for line in lines[lines.index(after) + 1:]:
        if not inside:
            inside = line.strip() == "```" + language
            continue
        if line.strip() == "```":
            return block
        block.append(line)
    return None


def quick_start_parts(doc):
    """The three solids of the quick start, standing where its table puts them. Returns their ids by name."""
    tolerance_value = doc.ModelAbsoluteTolerance
    block = m.block_solid(tolerance_value)
    block.Translate(100, 0, 0)
    pin = m.pin_solid(tolerance_value)
    pin.Translate(160, 15, 0)
    return {"Base": m.add_solid(doc, m.base_solid(tolerance_value), "Base"),
            "Block": m.add_solid(doc, block, "Block"),
            "Pin": m.add_solid(doc, pin, "Pin")}


def box_of(doc, object_id):
    box = m.find(doc, object_id).Geometry.GetBoundingBox(True)
    return [box.Min.X, box.Min.Y, box.Min.Z, box.Max.X, box.Max.Y, box.Max.Z]


def check_quick_start(ctx):
    """The assembly both pages end with: where each part stands, and what holds it."""
    doc = ctx.doc
    report = m.report(ctx.api)
    h.equal([(item["name"], item["status"]) for item in report["components"]],
            [("Base:1", "Grounded"), ("Block:1", "Fixed by mates"), ("Pin:1", "1 free"), ("Pin:2", "1 free")],
            "the components")
    h.equal(sorted(m.statuses(ctx.api).items()),
            [(name, "Solved") for name in ("Coincident1", "Coincident2", "Concentric1", "Concentric2", "Insert1", "Parallel1")],
            "the mates")
    ids = dict((item["name"], item["id"]) for item in report["components"])
    near(box_of(doc, ids["Base:1"]), [0, 0, 0, 80, 50, 10], POSE, "where the Base stands")
    near(box_of(doc, ids["Block:1"]), [5, 10, 10, 35, 40, 30], POSE, "where the Block stands")
    near(box_of(doc, ids["Pin:1"]), [12, 17, 0, 28, 33, 34], POSE, "where the first pin stands")
    near(box_of(doc, ids["Pin:2"]), [52, 17, -20, 68, 33, 14], POSE, "where the second pin stands")


@SUITE.case("the quick start's macros, run as the page gives them, build its assembly")
def quick_start_macros(ctx):
    macros = h.not_none(fenced(docs_page(ctx, "quick-start.md"), "text", "## The same steps as macros"),
                        "the macros of the quick start page")
    macros = [line.strip() for line in macros if line.strip()]
    h.ok(len(macros) >= 9 and all(line.startswith("_") for line in macros), "the page lists macros: %r" % macros)

    ctx.doc.Modified = False
    ctx.run("_-New _None")
    yield 3
    doc = ctx.doc
    solids = quick_start_parts(doc)
    yield 2

    for macro in macros:
        words = macro.split()
        if words[0] == "_-AsmMakeComponent" and len(words) == 2 and words[1] in solids:
            # The page says: select the part, then run its line.
            doc.Objects.UnselectAll()
            doc.Objects.Select(System.Guid(solids[words[1]]))
        outcome = ctx.run(macro)
        yield 3
        h.equal(outcome["result"], "Success", "%s: %s" % (macro, outcome["printed"]))
        h.ok(not bool(Rhino.Commands.Command.InCommand()), "%s left no command waiting" % macro)

    check_quick_start(ctx)
    ctx.doc.Modified = False


@SUITE.case("the scripting page's example, run as it is, builds the same assembly and prints what the page says")
def scripting_example(ctx):
    page = docs_page(ctx, "scripting.md")
    code = h.not_none(fenced(page, "python", "## A complete example"), "the example of the scripting page")
    expected = h.not_none(fenced(page, "text", "It prints:"), "what the page says the example prints")

    ctx.doc.Modified = False
    ctx.run("_-New _None")
    yield 3

    import StringIO
    import sys
    printed = StringIO.StringIO()
    keep = sys.stdout
    sys.stdout = printed
    try:
        exec("\n".join(code) + "\n", {"__name__": "__main__"})
    finally:
        sys.stdout = keep
    yield 3

    h.equal([line for line in printed.getvalue().splitlines() if line.strip()], expected, "what the example printed")
    check_quick_start(ctx)
    ctx.doc.Modified = False
