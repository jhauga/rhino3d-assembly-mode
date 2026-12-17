using System;
using System.Collections.Generic;
using System.IO;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;

namespace AssemblyMode.Core.Runtime
{
  /// <summary>Reads the geometry of a part file so that it can become a block definition.</summary>
  internal static class PartFile
  {
    /// <summary>
    /// The geometry of a .3dm file, scaled into the document's units, with the name and
    /// the colour of each object. Blocks inside the part file are not followed; their
    /// count comes back in <paramref name="skipped"/>.
    /// </summary>
    public static bool TryRead(string path, RhinoDoc doc, out List<GeometryBase> geometry,
                               out List<ObjectAttributes> attributes, out int skipped, out string message)
    {
      geometry = new List<GeometryBase>();
      attributes = new List<ObjectAttributes>();
      skipped = 0;
      message = null;

      if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
      {
        message = "The part file was not found: " + path;
        return false;
      }

      File3dm file;
      try
      {
        file = File3dm.Read(path);
      }
      catch (Exception ex)
      {
        message = "The part file could not be read: " + ex.Message;
        return false;
      }
      if (file == null)
      {
        message = "The part file could not be read: " + path;
        return false;
      }

      using (file)
      {
        double scale = RhinoMath.UnitScale(file.Settings.ModelUnitSystem, doc.ModelUnitSystem);
        Transform toDocument = Transform.Scale(Point3d.Origin, scale);

        foreach (File3dmObject item in file.Objects)
        {
          GeometryBase source = item.Geometry;
          if (source == null)
            continue;
          if (source is InstanceReferenceGeometry || source is AnnotationBase || source is Light)
          {
            skipped++;
            continue;
          }

          GeometryBase copy = source.Duplicate();
          if (System.Math.Abs(scale - 1.0) > 1e-12)
            copy.Transform(toDocument);

          var own = new ObjectAttributes();
          own.Name = item.Attributes.Name;
          if (item.Attributes.ColorSource == ObjectColorSource.ColorFromObject)
          {
            own.ObjectColor = item.Attributes.ObjectColor;
            own.ColorSource = ObjectColorSource.ColorFromObject;
          }
          geometry.Add(copy);
          attributes.Add(own);
        }
      }

      if (geometry.Count == 0)
      {
        message = "The part file holds no geometry: " + path;
        return false;
      }
      return true;
    }
  }
}
