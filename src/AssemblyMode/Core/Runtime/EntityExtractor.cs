using AssemblyMode.Core.Model;
using Rhino.Geometry;

namespace AssemblyMode.Core.Runtime
{
  /// <summary>
  /// Turns a face, an edge or a vertex into the entity a mate can use: a plane, a
  /// cylinder, a sphere, a line, a circle or a point. A freeform face or edge has
  /// none of these and gives null.
  /// </summary>
  internal static class EntityExtractor
  {
    /// <summary>How many faces, edges or vertices an object offers.</summary>
    public static int Count(FlatObject flat, RefKind kind)
    {
      if (flat == null)
        return 0;

      if (flat.Brep != null)
      {
        switch (kind)
        {
          case RefKind.Face: return flat.Brep.Faces.Count;
          case RefKind.Edge: return flat.Brep.Edges.Count;
          case RefKind.Vertex: return flat.Brep.Vertices.Count;
          default: return 0;
        }
      }
      if (flat.Geometry is Curve)
        return kind == RefKind.Edge ? 1 : 0;
      if (flat.Geometry is Point)
        return kind == RefKind.Vertex ? 1 : 0;
      var mesh = flat.Geometry as Mesh;
      if (mesh != null)
        return kind == RefKind.Vertex ? mesh.Vertices.Count : 0;
      return 0;
    }

    /// <summary>
    /// The entity of one face, edge or vertex, in the component's coordinates. Null
    /// when the index is out of range or the geometry cannot be mated.
    /// </summary>
    public static Entity Extract(FlatObject flat, RefKind kind, int index, double tolerance)
    {
      Entity own = ExtractOwn(flat, kind, index, tolerance);
      return own == null ? null : PoseBridge.Carry(own, flat.ToComponent);
    }

    /// <summary>The same in the object's own coordinates.</summary>
    public static Entity ExtractOwn(FlatObject flat, RefKind kind, int index, double tolerance)
    {
      if (flat == null || index < 0 || index >= Count(flat, kind))
        return null;

      if (flat.Brep != null)
      {
        switch (kind)
        {
          case RefKind.Face: return Face(flat.Brep, index, tolerance);
          case RefKind.Edge: return Edge(flat.Brep, index, tolerance);
          default: return Entity.Point(PoseBridge.ToVec(flat.Brep.Vertices[index].Location));
        }
      }

      var curve = flat.Geometry as Curve;
      if (curve != null)
        return OfCurve(curve, tolerance, Vector3d.Unset);

      var point = flat.Geometry as Point;
      if (point != null)
        return Entity.Point(PoseBridge.ToVec(point.Location));

      var mesh = flat.Geometry as Mesh;
      if (mesh != null)
        return Entity.Point(PoseBridge.ToVec(mesh.Vertices.Point3dAt(index)));

      return null;
    }

    /// <summary>
    /// A planar face is a plane whose normal points out of the solid; a cylindrical
    /// face is a cylinder; a spherical one a sphere; a cone or a torus gives its axis.
    /// </summary>
    static Entity Face(Brep brep, int index, double tolerance)
    {
      BrepFace face = brep.Faces[index];
      Point3d middle = face.GetBoundingBox(true).Center;

      Plane plane;
      if (face.TryGetPlane(out plane, tolerance))
      {
        Vector3d normal = face.NormalAt(face.Domain(0).Mid, face.Domain(1).Mid);
        if (!normal.Unitize())
          normal = plane.Normal;
        if (face.OrientationIsReversed)
          normal.Reverse();
        return Entity.Plane(PoseBridge.ToVec(plane.ClosestPoint(middle)), PoseBridge.ToVec(normal));
      }

      Cylinder cylinder;
      if (face.TryGetCylinder(out cylinder, tolerance))
      {
        Vector3d axis = cylinder.Axis;
        if (axis.Unitize())
          return Entity.Cylinder(PoseBridge.ToVec(OnAxis(cylinder.Center, axis, middle)), PoseBridge.ToVec(axis), cylinder.Radius);
      }

      Sphere sphere;
      if (face.TryGetSphere(out sphere, tolerance))
        return Entity.Sphere(PoseBridge.ToVec(sphere.Center), sphere.Radius);

      Cone cone;
      if (face.TryGetCone(out cone, tolerance))
      {
        Vector3d axis = cone.Axis;
        if (axis.Unitize())
          return Entity.Line(PoseBridge.ToVec(OnAxis(cone.ApexPoint, axis, middle)), PoseBridge.ToVec(axis));
      }

      Torus torus;
      if (face.TryGetTorus(out torus, tolerance))
      {
        Vector3d axis = torus.Plane.Normal;
        if (axis.Unitize())
          return Entity.Line(PoseBridge.ToVec(torus.Plane.Origin), PoseBridge.ToVec(axis));
      }

      return null;
    }

    /// <summary>
    /// A straight edge is a line from its start toward its end. A circular edge is a
    /// circle whose normal takes the sense of the outward normal of a planar face
    /// next to it, so that the two rims of a pin and a hole oppose each other when the
    /// pin sits in the hole.
    /// </summary>
    static Entity Edge(Brep brep, int index, double tolerance)
    {
      BrepEdge edge = brep.Edges[index];
      Vector3d preferred = Vector3d.Unset;

      foreach (int faceIndex in edge.AdjacentFaces())
      {
        BrepFace face = brep.Faces[faceIndex];
        Plane plane;
        if (!face.TryGetPlane(out plane, tolerance))
          continue;
        Vector3d normal = face.NormalAt(face.Domain(0).Mid, face.Domain(1).Mid);
        if (!normal.Unitize())
          continue;
        if (face.OrientationIsReversed)
          normal.Reverse();
        preferred = normal;
        break;
      }

      return OfCurve(edge, tolerance, preferred);
    }

    static Entity OfCurve(Curve curve, double tolerance, Vector3d preferredNormal)
    {
      if (curve.IsLinear(tolerance))
      {
        Vector3d direction = curve.PointAtEnd - curve.PointAtStart;
        return direction.Unitize()
          ? Entity.Line(PoseBridge.ToVec(curve.PointAtStart), PoseBridge.ToVec(direction))
          : null;
      }

      Point3d center;
      Vector3d normal;
      double radius;
      Circle circle;
      Arc arc;
      if (curve.TryGetCircle(out circle, tolerance))
      {
        center = circle.Center;
        normal = circle.Normal;
        radius = circle.Radius;
      }
      else if (curve.TryGetArc(out arc, tolerance))
      {
        center = arc.Center;
        normal = arc.Plane.Normal;
        radius = arc.Radius;
      }
      else
      {
        return null;
      }

      if (!normal.Unitize())
        return null;

      if (preferredNormal.IsValid && System.Math.Abs(normal * preferredNormal) > 0.999)
      {
        // The planar neighbour lies in the circle's plane: face the way it faces.
        if (normal * preferredNormal < 0.0)
          normal.Reverse();
      }
      else
      {
        // No such neighbour: any sense would do, so take one that does not depend on
        // how the curve happens to run.
        double lead = System.Math.Abs(normal.Z) > 1e-9 ? normal.Z : (System.Math.Abs(normal.Y) > 1e-9 ? normal.Y : normal.X);
        if (lead < 0.0)
          normal.Reverse();
      }

      return Entity.Circle(PoseBridge.ToVec(center), PoseBridge.ToVec(normal), radius);
    }

    /// <summary>The point of an axis nearest to a point, so that the anchor sits beside the face and not somewhere far along the axis.</summary>
    static Point3d OnAxis(Point3d onAxis, Vector3d unitAxis, Point3d near)
      => onAxis + unitAxis * ((near - onAxis) * unitAxis);
  }
}
