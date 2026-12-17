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


def add_solid(doc, brep, name):
    """Adds a solid to the document under a name and returns its id as text."""
    attributes = Rhino.DocObjects.ObjectAttributes()
    attributes.Name = name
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
