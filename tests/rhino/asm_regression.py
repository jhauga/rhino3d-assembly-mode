# -*- coding: utf-8 -*-
"""
Regression suite: the demo assembly end to end. The cases run in order on one
document and build on each other: components, mates, a refused mate, editing,
suppressing, deleting and undoing, saving and reopening, and the commands in
their scripted form.

The demo assembly, once solved:

    Base:1   grounded, at the identity
    Block:1  on the Base top, its hole on the Base hole at (20, 25), its x = 0
             face parallel to the Base's: no rotation, translation (5, 10, 10)
    Pin:1    inserted into the Block's hole: axis up through (20, 25), origin
             at (20, 25, 0); free to spin
    Pin:2    in the Base hole at (60, 25) with its head on the Base top: axis up,
             origin at (60, 25, -20); free to spin
"""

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
