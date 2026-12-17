using System;
using System.Collections.Generic;
using System.Globalization;
using AssemblyMode.Core.Math;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace AssemblyMode.Core.Runtime
{
  /// <summary>One component as the document holds it right now.</summary>
  internal sealed class ComponentInfo
  {
    public Guid Id;
    public string Name;
    public InstanceObject Object;
    public InstanceDefinition Definition;
    public bool Grounded;

    /// <summary>False when the instance is scaled, sheared or mirrored. Such a component is never moved.</summary>
    public bool Rigid;

    public Transform Xform;

    /// <summary>The placement of a rigid component. The identity for one that is not rigid.</summary>
    public Pose Pose;

    public string DefinitionName => Definition == null ? string.Empty : Definition.Name;
  }

  /// <summary>
  /// The components of a document. A component is a top-level block instance in
  /// model space that carries the user string AssemblyMode.Component = 1; a grounded
  /// one also carries AssemblyMode.Grounded = 1. Both live on the object, so Rhino
  /// saves, undoes and copies them itself, and nothing here keeps a list.
  /// </summary>
  internal static class ComponentTable
  {
    public const string ComponentKey = "AssemblyMode.Component";
    public const string GroundedKey = "AssemblyMode.Grounded";
    const string Yes = "1";

    public static bool IsComponent(RhinoObject obj)
    {
      var instance = obj as InstanceObject;
      if (instance == null || instance.IsDeleted || instance.IsReference)
        return false;
      if (instance.Attributes.Space != ActiveSpace.ModelSpace)
        return false;
      return instance.Attributes.GetUserString(ComponentKey) == Yes;
    }

    /// <summary>Every component, ordered by name the way a person would sort them (Pin:2 before Pin:10).</summary>
    public static List<ComponentInfo> List(RhinoDoc doc)
    {
      var list = new List<ComponentInfo>();
      if (doc == null)
        return list;

      foreach (RhinoObject obj in doc.Objects.FindByObjectType(ObjectType.InstanceReference))
      {
        if (IsComponent(obj))
          list.Add(Describe((InstanceObject)obj));
      }
      list.Sort((a, b) => CompareNames(a.Name, b.Name));
      return list;
    }

    public static ComponentInfo Find(RhinoDoc doc, Guid id)
    {
      if (doc == null || id == Guid.Empty)
        return null;
      RhinoObject obj = doc.Objects.FindId(id);
      return IsComponent(obj) ? Describe((InstanceObject)obj) : null;
    }

    /// <summary>The component with this id written as text, or with this name. Null when there is none, or more than one of that name.</summary>
    public static ComponentInfo FindByIdOrName(RhinoDoc doc, string text)
    {
      if (doc == null || string.IsNullOrWhiteSpace(text))
        return null;
      string wanted = text.Trim();

      Guid id;
      if (Guid.TryParse(wanted, out id))
        return Find(doc, id);

      ComponentInfo found = null;
      foreach (ComponentInfo info in List(doc))
      {
        if (!string.Equals(info.Name, wanted, StringComparison.OrdinalIgnoreCase))
          continue;
        if (found != null)
          return null;
        found = info;
      }
      return found;
    }

    static ComponentInfo Describe(InstanceObject instance)
    {
      var info = new ComponentInfo
      {
        Id = instance.Id,
        Name = string.IsNullOrEmpty(instance.Attributes.Name) ? instance.Id.ToString("D") : instance.Attributes.Name,
        Object = instance,
        Definition = instance.InstanceDefinition,
        Grounded = instance.Attributes.GetUserString(GroundedKey) == Yes,
        Xform = instance.InstanceXform,
      };
      Pose pose;
      info.Rigid = PoseBridge.TryGetPose(info.Xform, out pose);
      info.Pose = info.Rigid ? pose : Pose.Identity;
      return info;
    }

    /// <summary>
    /// The name for a new component of a definition: the definition's name, a colon
    /// and the first number no object in the document uses with it (Bracket:1, Bracket:2).
    /// </summary>
    public static string NextName(RhinoDoc doc, string definitionName)
    {
      string stem = string.IsNullOrWhiteSpace(definitionName) ? "Part" : definitionName.Trim();
      var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      foreach (RhinoObject obj in doc.Objects.FindByObjectType(ObjectType.InstanceReference))
      {
        if (!obj.IsDeleted && !string.IsNullOrEmpty(obj.Attributes.Name))
          used.Add(obj.Attributes.Name);
      }
      for (int n = 1; ; n++)
      {
        string candidate = stem + ":" + n.ToString(CultureInfo.InvariantCulture);
        if (!used.Contains(candidate))
          return candidate;
      }
    }

    /// <summary>Marks a block instance as a component, or takes the mark away. Returns false when nothing changed.</summary>
    public static bool SetComponent(RhinoDoc doc, InstanceObject instance, bool isComponent)
      => SetFlag(doc, instance, ComponentKey, isComponent);

    public static bool SetGrounded(RhinoDoc doc, InstanceObject instance, bool grounded)
      => SetFlag(doc, instance, GroundedKey, grounded);

    static bool SetFlag(RhinoDoc doc, InstanceObject instance, string key, bool on)
    {
      bool has = instance.Attributes.GetUserString(key) == Yes;
      if (has == on)
        return false;
      ObjectAttributes attributes = instance.Attributes.Duplicate();
      if (on)
        attributes.SetUserString(key, Yes);
      else
        attributes.DeleteUserString(key);
      return doc.Objects.ModifyAttributes(instance, attributes, true);
    }

    /// <summary>Compares two names so that a trailing number counts as a number.</summary>
    public static int CompareNames(string a, string b)
    {
      string stemA, stemB;
      long numberA, numberB;
      Split(a, out stemA, out numberA);
      Split(b, out stemB, out numberB);
      int byStem = string.Compare(stemA, stemB, StringComparison.OrdinalIgnoreCase);
      if (byStem != 0)
        return byStem;
      int byNumber = numberA.CompareTo(numberB);
      return byNumber != 0 ? byNumber : string.Compare(a, b, StringComparison.Ordinal);
    }

    static void Split(string name, out string stem, out long number)
    {
      name = name ?? string.Empty;
      int end = name.Length;
      while (end > 0 && name[end - 1] >= '0' && name[end - 1] <= '9')
        end--;
      stem = name.Substring(0, end);
      number = -1;
      if (end < name.Length && name.Length - end <= 18)
        long.TryParse(name.Substring(end), NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }
  }
}
