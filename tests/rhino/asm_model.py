# -*- coding: utf-8 -*-
"""
The demo parts and the helpers the in-Rhino suites share.

Three parts, in millimeters, each a closed solid modeled at its own origin:

    Base   a box from (0, 0, 0) to (80, 50, 10) with two vertical through holes
           of radius 5.1 centered at (20, 25) and (60, 25)
    Block  a box from (0, 0, 0) to (30, 30, 20) with a vertical through hole of
           radius 5.1 centered at (15, 15)
    Pin    a shank of radius 5 from z = 0 to z = 30 with a head of radius 8 from
           z = 30 to z = 34, joined into one solid

Written for IronPython 2.7, so ASCII only.
"""

import json
import math

import System
import Rhino

G = Rhino.Geometry


# ---- Solids -----------------------------------------------------------------


def _box(x, y, z):
    return G.Box(G.Plane.WorldXY, G.Interval(0, x), G.Interval(0, y), G.Interval(0, z)).ToBrep()


def _cylinder(x, y, z0, z1, radius):
    circle = G.Circle(G.Plane(G.Point3d(x, y, z0), G.Vector3d.ZAxis), radius)
    return G.Cylinder(circle, z1 - z0).ToBrep(True, True)


def _drill(solid, holes, depth, tolerance):
    cutters = [_cylinder(x, y, -5.0, depth + 5.0, 5.1) for x, y in holes]
    result = G.Brep.CreateBooleanDifference([solid], cutters, tolerance)
    if result is None or len(result) != 1:
        raise RuntimeError("the holes could not be cut")
    return result[0]


def base_solid(tolerance):
    return _drill(_box(80, 50, 10), [(20.0, 25.0), (60.0, 25.0)], 10.0, tolerance)


def block_solid(tolerance):
    return _drill(_box(30, 30, 20), [(15.0, 15.0)], 20.0, tolerance)


def pin_solid(tolerance):
    result = G.Brep.CreateBooleanUnion([_cylinder(0, 0, 0, 30, 5.0), _cylinder(0, 0, 30, 34, 8.0)], tolerance)
    if result is None or len(result) != 1:
        raise RuntimeError("the pin could not be joined")
    return result[0]


def add_solid(doc, brep, name, colour=None):
    """
    Adds a solid to the document under a name and returns its id as text. A colour,
    given as (red, green, blue), is the object's own and stays with it in a block.
    """
    attributes = Rhino.DocObjects.ObjectAttributes()
    attributes.Name = name
    if colour is not None:
        attributes.ObjectColor = System.Drawing.Color.FromArgb(colour[0], colour[1], colour[2])
        attributes.ColorSource = Rhino.DocObjects.ObjectColorSource.ColorFromObject
    return str(doc.Objects.AddBrep(brep, attributes))


# ---- Objects and placements -------------------------------------------------


def find(doc, object_id):
    return doc.Objects.FindId(System.Guid(str(object_id)))


def exists(doc, object_id):
    obj = find(doc, object_id)
    return obj is not None and not bool(obj.IsDeleted)


def xform(doc, component_id):
    return find(doc, component_id).InstanceXform


def matrix(doc, component_id):
    """The component's transform as sixteen numbers, row by row."""
    x = xform(doc, component_id)
    return [float(x[r, c]) for r in range(4) for c in range(4)]


def translation(doc, component_id):
    m = matrix(doc, component_id)
    return (m[3], m[7], m[11])


def axis(doc, component_id, column):
    """Where the component's x (0), y (1) or z (2) axis points in the world."""
    m = matrix(doc, component_id)
    return (m[column], m[4 + column], m[8 + column])


def to_world(doc, component_id, x, y, z):
    """A point given in the component's coordinates, in the world."""
    point = G.Point3d(x, y, z)
    point.Transform(xform(doc, component_id))
    return point


def at(kind, point):
    """A reference by point, such as face:20.0,25.0,5.0, with every digit kept."""
    return "%s:%s,%s,%s" % (kind, repr(float(point.X)), repr(float(point.Y)), repr(float(point.Z)))


def local(doc, component_id, kind, x, y, z):
    """A reference to what lies at a point given in the component's own coordinates."""
    return at(kind, to_world(doc, component_id, x, y, z))


def move(doc, component_id, transform):
    doc.Objects.Transform(System.Guid(str(component_id)), transform, True)


def knocked(degrees, axis_vector, shift):
    """A turn about an axis through the origin, then a shift."""
    turn = G.Transform.Rotation(math.radians(degrees), G.Vector3d(*axis_vector), G.Point3d.Origin)
    return G.Transform.Translation(G.Vector3d(*shift)) * turn


def largest_difference(a, b):
    return max(abs(p - q) for p, q in zip(a, b))


# ---- Reports ----------------------------------------------------------------


def report(api):
    return json.loads(str(api.LastReport))


def mate(api, name):
    for item in report(api)["mates"]:
        if item["name"] == name:
            return item
    return None


def component(api, name):
    for item in report(api)["components"]:
        if item["name"] == name:
            return item
    return None


def component_by_id(api, component_id):
    wanted = str(component_id).lower()
    for item in report(api)["components"]:
        if item["id"].lower() == wanted:
            return item
    return None


def statuses(api):
    return dict((item["name"], item["status"]) for item in report(api)["mates"])


def model(api):
    return json.loads(str(api.ModelJson))


# ---- The demo assembly ------------------------------------------------------

# The parts' colours in pictures: two slates for the solids and a warm one for the pins.
BASE_COLOUR = (91, 125, 163)
BLOCK_COLOUR = (169, 193, 220)
PIN_COLOUR = (232, 89, 12)


def _made(api, value, what):
    text = str(value)
    if len(text) == 0:
        raise RuntimeError("%s failed: %s" % (what, api.LastMessage))
    return text


def build_demo(api, doc):
    """
    Builds the demo assembly in the document and returns the components' ids by
    name: Base:1 grounded, Block:1 seated on it by three mates, Pin:1 inserted
    into the Block and Pin:2 seated in the Base's second hole. Six mates:
    Coincident1, Concentric1, Parallel1, Insert1, Concentric2 and Coincident2.
    """
    tolerance = doc.ModelAbsoluteTolerance
    ids = {}
    ids["Base:1"] = _made(api, api.MakeComponent(add_solid(doc, base_solid(tolerance), "Base solid", BASE_COLOUR), "Base"), "Base")
    ids["Block:1"] = _made(api, api.MakeComponent(add_solid(doc, block_solid(tolerance), "Block solid", BLOCK_COLOUR), "Block"), "Block")
    ids["Pin:1"] = _made(api, api.MakeComponent(add_solid(doc, pin_solid(tolerance), "Pin solid", PIN_COLOUR), "Pin"), "Pin")
    definition = find(doc, ids["Pin:1"]).InstanceDefinition
    loose = str(doc.Objects.AddInstanceObject(definition.Index, G.Transform.Translation(150, 0, 0)))
    ids["Pin:2"] = _made(api, api.MakeComponent(loose, ""), "the second pin")

    # Every free part starts off its seat, so the mates have work to do.
    move(doc, ids["Block:1"], knocked(25, (1, 1, 1), (70, -30, 40)))
    move(doc, ids["Pin:1"], knocked(30, (1, 0, 0), (60, 10, 50)))
    move(doc, ids["Pin:2"], knocked(-40, (0, 1, 0), (-30, 80, 20)))

    def mate(kind, a, ref_a, b, ref_b, align):
        _made(api, api.AddMate(kind, a, ref_a, b, ref_b, 0.0, align), "%s between %s and %s" % (kind, a, b))

    block, pin, second = ids["Block:1"], ids["Pin:1"], ids["Pin:2"]
    mate("Coincident", "Base:1", "face:40,40,10", "Block:1", local(doc, block, "face", 22, 8, 0), "AntiAligned")
    mate("Concentric", "Base:1", "face:25.1,25,5", "Block:1", local(doc, block, "face", 20.1, 15, 10), "")
    mate("Parallel", "Base:1", "face:0,40,5", "Block:1", local(doc, block, "face", 0, 22, 10), "Aligned")
    mate("Insert", "Block:1", "edge:20,30.1,30", "Pin:1", local(doc, pin, "edge", 0, 5, 30), "AntiAligned")
    mate("Concentric", "Base:1", "face:65.1,25,5", "Pin:2", local(doc, second, "face", 0, 5, 15), "")
    mate("Coincident", "Base:1", "face:40,40,10", "Pin:2", local(doc, second, "face", 0, 6.5, 30), "AntiAligned")
    return ids


def add_spare_block(api, doc, block_id, shift):
    """Another instance of the Block's block, made a component. Returns its id and its name."""
    definition = find(doc, block_id).InstanceDefinition
    spare = str(doc.Objects.AddInstanceObject(definition.Index, G.Transform.Translation(*shift)))
    _made(api, api.MakeComponent(spare, ""), "the spare block")
    return spare, str(find(doc, spare).Attributes.Name)
