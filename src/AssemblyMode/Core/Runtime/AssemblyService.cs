using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AssemblyMode.Core.Math;
using AssemblyMode.Core.Model;
using AssemblyMode.Core.Solver;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace AssemblyMode.Core.Runtime
{
  /// <summary>
  /// The one entry point for every change to an assembly. Commands and the scripting
  /// object both call it. It turns the document into solver input (bodies and
  /// constraints), calls the solver, and writes the solved placements back as
  /// transforms of block instances, in one undo step.
  /// </summary>
  internal static class AssemblyService
  {
    /// <summary>The document as the solver sees it.</summary>
    sealed class Prepared
    {
      public List<ComponentInfo> Components;
      public Dictionary<Guid, ComponentInfo> ById;
      public List<Body> Bodies = new List<Body>();
      public List<Constraint> Constraints = new List<Constraint>();
      public List<Mate> ConstraintMates = new List<Mate>();

      /// <summary>The mates left out of solving, with the reason: Suppressed, Missing, Broken or Paused.</summary>
      public Dictionary<string, MateStatus> Preset = new Dictionary<string, MateStatus>(MateNames.Comparer);

      public int IndexOf(string mateName)
      {
        for (int i = 0; i < ConstraintMates.Count; i++)
        {
          if (MateNames.Comparer.Equals(ConstraintMates[i].Name, mateName))
            return i;
        }
        return -1;
      }
    }

    // ---- The mode ---------------------------------------------------------------

    /// <summary>Turns assembly mode on or off for the document. Returns false when it already was.</summary>
    public static bool SetMode(RhinoDoc doc, bool on)
    {
      AssemblyDoc state = AssemblyDoc.For(doc);
      if (state.Model.ModeOn == on)
        return false;
      using (UndoScope.Begin(doc, "Assembly Mode"))
      {
        UndoBridge.Record(doc, state);
        state.Model.ModeOn = on;
      }
      state.RaiseChanged();
      return true;
    }

    // ---- Components -------------------------------------------------------------

    /// <summary>
    /// Makes a component in place. Loose objects become a new block whose base point
    /// is the world origin, so nothing moves; block instances are marked as they are.
    /// The first component of a document is grounded.
    /// </summary>
    public static bool MakeComponent(RhinoDoc doc, IEnumerable<Guid> objectIds, string name, out List<Guid> made, out string message)
    {
      made = new List<Guid>();
      message = null;

      var objects = new List<RhinoObject>();
      foreach (Guid id in objectIds ?? new Guid[0])
      {
        RhinoObject obj = doc.Objects.FindId(id);
        if (obj != null && !obj.IsDeleted && !obj.IsReference && obj.Attributes.Space == ActiveSpace.ModelSpace)
          objects.Add(obj);
      }
      if (objects.Count == 0)
      {
        message = "Nothing to make a component from.";
        return false;
      }

      AssemblyDoc state = AssemblyDoc.For(doc);
      bool first = ComponentTable.List(doc).Count == 0;
      var notes = new List<string>();

      using (UndoScope.Begin(doc, "Assembly Mode make component"))
      {
        bool allInstances = objects.All(o => o is InstanceObject);
        if (allInstances && string.IsNullOrWhiteSpace(name))
        {
          foreach (InstanceObject instance in objects.Cast<InstanceObject>())
          {
            if (ComponentTable.IsComponent(instance))
              continue;
            ObjectAttributes attributes = instance.Attributes.Duplicate();
            if (string.IsNullOrEmpty(attributes.Name))
              attributes.Name = ComponentTable.NextName(doc, instance.InstanceDefinition.Name);
            attributes.SetUserString(ComponentTable.ComponentKey, "1");
            if (first)
              attributes.SetUserString(ComponentTable.GroundedKey, "1");
            doc.Objects.ModifyAttributes(instance, attributes, true);
            made.Add(instance.Id);
            notes.Add(attributes.Name + (first ? " is a component, and grounded because it is the first." : " is a component."));
            first = false;
          }
          if (made.Count == 0)
          {
            message = "The selected blocks are components already.";
            return false;
          }
        }
        else
        {
          string definitionName = FreeDefinitionName(doc, string.IsNullOrWhiteSpace(name) ? DefaultName(objects) : name.Trim());
          var geometry = new List<GeometryBase>();
          var attributes = new List<ObjectAttributes>();
          foreach (RhinoObject obj in objects)
          {
            geometry.Add(obj.Geometry.Duplicate());
            attributes.Add(obj.Attributes.Duplicate());
          }

          int index = doc.InstanceDefinitions.Add(definitionName, string.Empty, Point3d.Origin, geometry, attributes);
          if (index < 0)
          {
            message = "The block " + definitionName + " could not be made.";
            return false;
          }

          var own = new ObjectAttributes();
          own.LayerIndex = objects[0].Attributes.LayerIndex;
          own.Name = ComponentTable.NextName(doc, definitionName);
          own.SetUserString(ComponentTable.ComponentKey, "1");
          if (first)
            own.SetUserString(ComponentTable.GroundedKey, "1");

          Guid id = doc.Objects.AddInstanceObject(index, Transform.Identity, own);
          if (id == Guid.Empty)
          {
            message = "The component could not be added.";
            return false;
          }
          foreach (RhinoObject obj in objects)
            doc.Objects.Delete(obj, true);

          made.Add(id);
          notes.Add(own.Name + (first ? " is a component, and grounded because it is the first." : " is a component."));
        }
      }

      state.Cache.Clear();
      state.LastReport = null;
      state.RaiseChanged();
      doc.Views.Redraw();
      message = string.Join(" ", notes);
      return true;
    }

    /// <summary>
    /// Adds a part file as a component at a placement. The file becomes a block,
    /// embedded and linked when <paramref name="link"/> is true, so that the model
    /// opens without the file and can follow it when it changes. A block of the same
    /// name that came from the same file is used again.
    /// </summary>
    public static bool Place(RhinoDoc doc, string path, bool link, string name, Transform at, out Guid componentId, out string message)
    {
      componentId = Guid.Empty;
      message = null;
      AssemblyDoc state = AssemblyDoc.For(doc);

      string fullPath;
      try
      {
        fullPath = Path.GetFullPath(path ?? string.Empty);
      }
      catch (Exception)
      {
        message = "That is not a file path: " + path;
        return false;
      }

      string wanted = string.IsNullOrWhiteSpace(name) ? Path.GetFileNameWithoutExtension(fullPath) : name.Trim();
      var notes = new List<string>();

      using (UndoScope.Begin(doc, "Assembly Mode place"))
      {
        InstanceDefinition definition = doc.InstanceDefinitions.Find(wanted);
        bool reuse = definition != null && !definition.IsDeleted
                  && string.Equals(definition.SourceArchive ?? string.Empty, fullPath, StringComparison.OrdinalIgnoreCase);
        int index;

        if (reuse)
        {
          index = definition.Index;
        }
        else
        {
          List<GeometryBase> geometry;
          List<ObjectAttributes> attributes;
          int skipped;
          if (!PartFile.TryRead(fullPath, doc, out geometry, out attributes, out skipped, out message))
            return false;
          if (skipped > 0)
            notes.Add(skipped + " objects of the part file are blocks, annotations or lights and were left out.");

          string definitionName = FreeDefinitionName(doc, wanted);
          index = doc.InstanceDefinitions.Add(definitionName, string.Empty, Point3d.Origin, geometry, attributes);
          if (index < 0)
          {
            message = "The block " + definitionName + " could not be made.";
            return false;
          }
          if (link)
          {
            bool linked = doc.InstanceDefinitions.ModifySourceArchive(index, Rhino.FileIO.FileReference.CreateFromFullPath(fullPath), InstanceDefinitionUpdateType.LinkedAndEmbedded, true);
            if (!linked)
              notes.Add("The block could not be linked to its file, so it is embedded only.");
          }
          definition = doc.InstanceDefinitions[index];
        }

        bool first = ComponentTable.List(doc).Count == 0;
        var own = new ObjectAttributes();
        own.Name = ComponentTable.NextName(doc, definition.Name);
        own.SetUserString(ComponentTable.ComponentKey, "1");
        if (first)
          own.SetUserString(ComponentTable.GroundedKey, "1");

        componentId = doc.Objects.AddInstanceObject(index, at, own);
        if (componentId == Guid.Empty)
        {
          message = "The component could not be added.";
          return false;
        }
        notes.Insert(0, own.Name + (first ? " is placed, and grounded because it is the first component." : " is placed."));
      }

      state.Cache.Clear();
      state.LastReport = null;
      state.RaiseChanged();
      doc.Views.Redraw();
      message = string.Join(" ", notes);
      return true;
    }

    /// <summary>Takes components out of the assembly: the mark goes and so do their mates. The blocks stay.</summary>
    public static int Remove(RhinoDoc doc, IEnumerable<Guid> componentIds, out string message)
    {
      AssemblyDoc state = AssemblyDoc.For(doc);
      int removed = 0;
      int mates = 0;

      using (UndoScope.Begin(doc, "Assembly Mode remove"))
      {
        UndoBridge.Record(doc, state);
        foreach (Guid id in componentIds ?? new Guid[0])
        {
          ComponentInfo component = ComponentTable.Find(doc, id);
          if (component == null)
            continue;
          ObjectAttributes attributes = component.Object.Attributes.Duplicate();
          attributes.DeleteUserString(ComponentTable.ComponentKey);
          attributes.DeleteUserString(ComponentTable.GroundedKey);
          doc.Objects.ModifyAttributes(component.Object, attributes, true);
          mates += state.Model.RemoveMatesOf(id);
          removed++;
        }
      }

      state.LastReport = null;
      state.RaiseChanged();
      message = removed == 0
        ? "None of the selected objects is a component."
        : removed + (removed == 1 ? " component" : " components") + " removed from the assembly, with "
          + mates + (mates == 1 ? " mate." : " mates.");
      return removed;
    }

    /// <summary>Grounds or frees a component. The solver never moves a grounded one.</summary>
    public static bool Ground(RhinoDoc doc, Guid componentId, bool grounded, out string message)
    {
      ComponentInfo component = ComponentTable.Find(doc, componentId);
      if (component == null)
      {
        message = "That object is not a component.";
        return false;
      }

      AssemblyDoc state = AssemblyDoc.For(doc);
      bool changed;
      using (UndoScope.Begin(doc, "Assembly Mode ground"))
        changed = ComponentTable.SetGrounded(doc, component.Object, grounded);

      state.LastReport = null;
      state.RaiseChanged();
      message = component.Name + (grounded ? " is grounded." : " is free to move.") + (changed ? string.Empty : " It already was.");
      return true;
    }

    // ---- Mates ------------------------------------------------------------------

    /// <summary>
    /// Adds a mate between two references and solves. A null <paramref name="type"/>
    /// takes the mate the pair suggests, and a null <paramref name="align"/> the
    /// type's own default. A mate that cannot hold together with the ones already
    /// there is not added: nothing moves, and the message names the mates in its way.
    /// </summary>
    public static bool AddMate(RhinoDoc doc, MateType? type, GeomRef a, GeomRef b, double value, AlignChoice? align,
                               out string name, out string message)
    {
      name = string.Empty;
      message = null;
      AssemblyDoc state = AssemblyDoc.For(doc);
      AssemblyModel model = state.Model;

      if (a == null || b == null)
      {
        message = "A mate needs two references.";
        return false;
      }
      if (model.IsExploded)
      {
        message = "The assembly is exploded; collapse it before adding a mate.";
        return false;
      }
      if (a.Component == b.Component)
      {
        message = "A mate needs two different components, or one component and the world.";
        return false;
      }

      ComponentInfo componentA = a.IsWorld ? null : ComponentTable.Find(doc, a.Component);
      ComponentInfo componentB = b.IsWorld ? null : ComponentTable.Find(doc, b.Component);
      if ((!a.IsWorld && componentA == null) || (!b.IsWorld && componentB == null))
      {
        message = "A mate needs components; make the objects components first.";
        return false;
      }

      // A lock relates the two components as wholes: B keeps A's frame as it is now.
      if (type == MateType.Lock || (a.Kind == RefKind.Body && b.Kind == RefKind.Body))
      {
        if ((componentA != null && !componentA.Rigid) || (componentB != null && !componentB.Rigid))
        {
          message = "A component that is scaled or mirrored cannot be locked.";
          return false;
        }
        Pose poseA = componentA == null ? Pose.Identity : componentA.Pose;
        Pose poseB = componentB == null ? Pose.Identity : componentB.Pose;
        type = MateType.Lock;
        a = componentA == null ? GeomRef.World(RefKind.Body) : GeomRef.Body(componentA.Id);
        b = new GeomRef(b.Component, null, Guid.Empty, RefKind.Body, 0, Entity.Frame(poseB.Inverse() * poseA));
      }

      Entity entityA, entityB;
      GeomRef boundA, boundB;
      if (!ReferenceResolver.TryResolve(doc, state, componentA, a, out entityA, out boundA)
          || !ReferenceResolver.TryResolve(doc, state, componentB, b, out entityB, out boundB))
      {
        message = "One of the references does not stand for geometry that can be mated.";
        return false;
      }

      // What the solver works with: a component that is not rigid stays where it is,
      // so its entity is taken into the world once and its body stands at the identity.
      Entity solverA = ForSolver(componentA, entityA);
      Entity solverB = ForSolver(componentB, entityB);
      if (solverA == null || solverB == null)
      {
        message = "A reference on a stretched component cannot be mated.";
        return false;
      }

      MateType settledType;
      if (type.HasValue)
      {
        settledType = type.Value;
      }
      else
      {
        MateType? suggested = MateRules.Suggest(solverA, solverB);
        if (!suggested.HasValue)
        {
          message = "No mate fits a " + entityA.Word + " and a " + entityB.Word + ".";
          return false;
        }
        settledType = suggested.Value;
      }

      MateShape shape;
      if (!MateRules.TryResolve(settledType, solverA, solverB, out shape, out message))
        return false;

      Pose solverPoseA = SolverPose(componentA);
      Pose solverPoseB = SolverPose(componentB);
      AlignChoice choice = align ?? MateRules.DefaultAlign(shape.Form);
      Align settledAlign = MateRules.SettleAlign(shape, choice,
        shape.Swapped ? solverPoseB : solverPoseA, shape.Swapped ? solverPoseA : solverPoseB);

      var mate = new Mate(Guid.NewGuid(), model.NextMateName(settledType), settledType,
                          boundA.WithSignature(entityA), boundB.WithSignature(entityB))
      {
        Align = settledAlign,
      };
      if (mate.HasValue)
        mate.Value = value;

      // Try it on a copy of the model first.
      AssemblyModel trial = model.Clone();
      trial.AddMate(mate.Clone());
      Prepared prepared = Prepare(doc, state, trial);
      int index = prepared.IndexOf(mate.Name);
      if (index < 0)
      {
        message = "The mate could not be built from these references.";
        return false;
      }

      PrePositionNewMate(prepared, index, componentA, componentB);

      SolveResult result = Run(doc, prepared, null);
      ConstraintResult verdict = result.Constraints[index];
      GroupResult group = result.Groups[verdict.Group];
      if (group.Status != SolveStatus.Solved)
      {
        var others = new List<string>();
        foreach (int c in group.Constraints)
        {
          if (c != index && !result.Constraints[c].Satisfied)
            others.Add(prepared.Constraints[c].Name);
        }
        message = others.Count > 0
          ? mate.Name + " was not added: it cannot hold together with " + string.Join(", ", others) + ". Nothing moved."
          : mate.Name + " was not added: it could not be solved from where the components are. Nothing moved.";
        SolveReport refused = Check(doc);
        refused.Message = message;
        state.LastReport = refused;
        return false;
      }

      List<string> moved;
      using (UndoScope.Begin(doc, "Assembly Mode mate"))
      {
        UndoBridge.Record(doc, state);
        model.AddMate(mate);
        moved = Write(doc, state, prepared, result);
      }

      name = mate.Name;
      message = mate.Name + " added.";
      Finish(doc, state, prepared, result, moved, message);
      return true;
    }

    /// <summary>
    /// Changes a mate's value, its alignment, or both, and solves. A change that the
    /// other mates do not allow is refused and nothing moves.
    /// </summary>
    public static bool EditMate(RhinoDoc doc, string mateName, double? value, Align? align, bool flip, out string message)
    {
      AssemblyDoc state = AssemblyDoc.For(doc);
      Mate mate = state.Model.FindMate(mateName);
      if (mate == null)
      {
        message = "There is no mate named " + mateName + ".";
        return false;
      }

      AssemblyModel trial = state.Model.Clone();
      Mate edited = trial.FindMate(mate.Name);
      if (value.HasValue && edited.HasValue)
        edited.Value = value.Value;
      if (align.HasValue)
        edited.Align = align.Value;
      if (flip)
      {
        // A distance flips to the other side; everything else turns its alignment round.
        if (edited.Type == MateType.Distance || edited.Type == MateType.Insert)
          edited.Value = -edited.Value;
        else
          edited.Align = edited.Align.Flipped();
      }

      Prepared prepared = Prepare(doc, state, trial);
      SolveResult result = Run(doc, prepared, null);
      int index = prepared.IndexOf(mate.Name);
      if (index >= 0)
      {
        GroupResult group = result.Groups[result.Constraints[index].Group];
        if (group.Status != SolveStatus.Solved)
        {
          var others = new List<string>();
          foreach (int c in group.Constraints)
          {
            if (c != index && !result.Constraints[c].Satisfied)
              others.Add(prepared.Constraints[c].Name);
          }
          message = others.Count > 0
            ? mate.Name + " was not changed: with that it cannot hold together with " + string.Join(", ", others) + ". Nothing moved."
            : mate.Name + " was not changed: it could not be solved with that. Nothing moved.";
          SolveReport refused = Check(doc);
          refused.Message = message;
          state.LastReport = refused;
          return false;
        }
      }

      List<string> moved;
      using (UndoScope.Begin(doc, "Assembly Mode edit mate"))
      {
        UndoBridge.Record(doc, state);
        mate.Value = edited.Value;
        mate.Align = edited.Align;
        moved = Write(doc, state, prepared, result);
      }
      message = mate.Name + " changed.";
      Finish(doc, state, prepared, result, moved, message);
      return true;
    }

    /// <summary>Suppresses a mate or brings it back, and solves.</summary>
    public static bool Suppress(RhinoDoc doc, string mateName, bool suppressed, out string message)
    {
      AssemblyDoc state = AssemblyDoc.For(doc);
      Mate mate = state.Model.FindMate(mateName);
      if (mate == null)
      {
        message = "There is no mate named " + mateName + ".";
        return false;
      }
      if (mate.Suppressed == suppressed)
      {
        message = mate.Name + (suppressed ? " is suppressed already." : " is not suppressed.");
        return true;
      }

      using (UndoScope.Begin(doc, "Assembly Mode suppress"))
      {
        UndoBridge.Record(doc, state);
        mate.Suppressed = suppressed;
        SolveInside(doc, state);
      }
      message = mate.Name + (suppressed ? " suppressed." : " restored.");
      state.LastReport.Message = message;
      return true;
    }

    /// <summary>Deletes a mate.</summary>
    public static bool DeleteMate(RhinoDoc doc, string mateName, out string message)
    {
      AssemblyDoc state = AssemblyDoc.For(doc);
      Mate mate = state.Model.FindMate(mateName);
      if (mate == null)
      {
        message = "There is no mate named " + mateName + ".";
        return false;
      }

      string name = mate.Name;
      using (UndoScope.Begin(doc, "Assembly Mode delete mate"))
      {
        UndoBridge.Record(doc, state);
        state.Model.RemoveMate(name);
        SolveInside(doc, state);
      }
      message = name + " deleted.";
      state.LastReport.Message = message;
      return true;
    }

    // ---- Solving ----------------------------------------------------------------

    /// <summary>
    /// Solves the whole assembly and writes the result. Groups that solve move;
    /// a group that does not keeps its placements, and its mates show Conflict.
    /// </summary>
    public static SolveReport Solve(RhinoDoc doc)
    {
      AssemblyDoc state = AssemblyDoc.For(doc);
      using (UndoScope.Begin(doc, "Assembly Mode solve"))
        SolveInside(doc, state);
      return state.LastReport;
    }

    /// <summary>
    /// Looks at the assembly without moving anything: which mates hold where the
    /// components stand now, and how much freedom each component has left.
    /// </summary>
    public static SolveReport Check(RhinoDoc doc)
    {
      AssemblyDoc state = AssemblyDoc.For(doc);
      Prepared prepared = Prepare(doc, state, state.Model);

      // With every body held, the solver has nothing to move and only judges.
      var held = prepared.Bodies.Select(body => new Body(body.Id, body.Pose, true)).ToList();
      SolveResult result = MateSolver.Solve(held, prepared.Constraints, null, Options(doc));
      SolveReport report = Report(doc, state, state.Model, prepared, result, new List<string>(), prepared.Bodies);
      state.LastReport = report;
      return report;
    }

    /// <summary>The last report, or a fresh look when the assembly changed since.</summary>
    public static SolveReport CurrentReport(RhinoDoc doc)
    {
      AssemblyDoc state = AssemblyDoc.For(doc);
      return state.LastReport ?? Check(doc);
    }

    static void SolveInside(RhinoDoc doc, AssemblyDoc state)
    {
      Prepared prepared = Prepare(doc, state, state.Model);
      SolveResult result = Run(doc, prepared, null);
      List<string> moved = Write(doc, state, prepared, result);
      Finish(doc, state, prepared, result, moved, string.Empty);
    }

    static void Finish(RhinoDoc doc, AssemblyDoc state, Prepared prepared, SolveResult result, List<string> moved, string message)
    {
      // The freedom is counted at the placements the components have now.
      var bodies = new List<Body>();
      foreach (Body body in prepared.Bodies)
      {
        BodyResult solved = result.Body(body.Id);
        bool kept = solved.Group >= 0 && result.Groups[solved.Group].Status == SolveStatus.Solved;
        bodies.Add(new Body(body.Id, kept ? solved.Pose : prepared.ById[body.Id].Pose, body.Fixed));
      }

      SolveReport report = Report(doc, state, state.Model, prepared, result, moved, bodies);
      report.Message = message ?? string.Empty;
      state.LastReport = report;
      state.RaiseChanged();
      if (moved.Count > 0)
        doc.Views.Redraw();
    }

    static SolveOptions Options(RhinoDoc doc)
      => new SolveOptions { AbsoluteTolerance = doc.ModelAbsoluteTolerance, ComputeFreedom = false };

    static SolveResult Run(RhinoDoc doc, Prepared prepared, IReadOnlyList<Goal> goals)
      => MateSolver.Solve(prepared.Bodies, prepared.Constraints, goals, Options(doc));

    // ---- From the document to the solver ----------------------------------------

    static Pose SolverPose(ComponentInfo component)
      => component == null || !component.Rigid ? Pose.Identity : component.Pose;

    static Entity ForSolver(ComponentInfo component, Entity entity)
      => component != null && !component.Rigid ? PoseBridge.Carry(entity, component.Xform) : entity;

    static Prepared Prepare(RhinoDoc doc, AssemblyDoc state, AssemblyModel model)
    {
      var prepared = new Prepared { Components = ComponentTable.List(doc) };
      prepared.ById = prepared.Components.ToDictionary(c => c.Id);

      foreach (ComponentInfo component in prepared.Components)
        prepared.Bodies.Add(new Body(component.Id, SolverPose(component), component.Grounded || !component.Rigid));

      foreach (Mate mate in model.Mates)
      {
        if (mate.Suppressed)
        {
          prepared.Preset[mate.Name] = MateStatus.Suppressed;
          continue;
        }
        if (model.IsExploded)
        {
          prepared.Preset[mate.Name] = MateStatus.Paused;
          continue;
        }

        ComponentInfo componentA = null;
        ComponentInfo componentB = null;
        if ((!mate.A.IsWorld && !prepared.ById.TryGetValue(mate.A.Component, out componentA))
            || (!mate.B.IsWorld && !prepared.ById.TryGetValue(mate.B.Component, out componentB)))
        {
          prepared.Preset[mate.Name] = MateStatus.Missing;
          continue;
        }

        Entity entityA, entityB;
        GeomRef boundA, boundB;
        if (!ReferenceResolver.TryResolve(doc, state, componentA, mate.A, out entityA, out boundA)
            || !ReferenceResolver.TryResolve(doc, state, componentB, mate.B, out entityB, out boundB))
        {
          prepared.Preset[mate.Name] = MateStatus.Broken;
          continue;
        }
        // A reference that was found again by its signature is kept at its new index.
        if (!ReferenceEquals(boundA, mate.A)) mate.A = boundA;
        if (!ReferenceEquals(boundB, mate.B)) mate.B = boundB;

        entityA = ForSolver(componentA, entityA);
        entityB = ForSolver(componentB, entityB);
        Constraint constraint;
        string reason;
        if (entityA == null || entityB == null || !Constraint.TryFromMate(mate, entityA, entityB, out constraint, out reason))
        {
          prepared.Preset[mate.Name] = MateStatus.Broken;
          continue;
        }

        prepared.Constraints.Add(constraint);
        prepared.ConstraintMates.Add(mate);
      }
      return prepared;
    }

    /// <summary>
    /// Turns the component a new mate will move so that its direction lines up with
    /// the target. Only a free component with no other mate is turned, since any
    /// other is held where it is: B when that is one, otherwise A.
    /// </summary>
    static void PrePositionNewMate(Prepared prepared, int index, ComponentInfo componentA, ComponentInfo componentB)
    {
      Constraint constraint = prepared.Constraints[index];
      ComponentInfo moving = null;
      if (IsFree(componentB) && !HasOtherMate(prepared, index, componentB.Id))
        moving = componentB;
      else if (IsFree(componentA) && !HasOtherMate(prepared, index, componentA.Id))
        moving = componentA;
      if (moving == null)
        return;

      Pose first = PoseOfBody(prepared, constraint.First);
      Pose second = PoseOfBody(prepared, constraint.Second);
      Pose moved;
      if (!PrePosition.TryApply(constraint, first, second, constraint.Second == moving.Id, out moved))
        return;

      for (int i = 0; i < prepared.Bodies.Count; i++)
      {
        if (prepared.Bodies[i].Id == moving.Id)
          prepared.Bodies[i] = new Body(moving.Id, moved, false);
      }
    }

    static bool IsFree(ComponentInfo component) => component != null && component.Rigid && !component.Grounded;

    static bool HasOtherMate(Prepared prepared, int index, Guid component)
    {
      for (int i = 0; i < prepared.Constraints.Count; i++)
      {
        if (i != index && prepared.Constraints[i].Touches(component))
          return true;
      }
      return false;
    }

    static Pose PoseOfBody(Prepared prepared, Guid id)
    {
      if (id == Body.WorldId)
        return Pose.Identity;
      foreach (Body body in prepared.Bodies)
      {
        if (body.Id == id)
          return body.Pose;
      }
      return Pose.Identity;
    }

    // ---- From the solver to the document ----------------------------------------

    /// <summary>
    /// Moves the components of every group that solved to their new placements and
    /// returns their names. A placement goes in as the transform that takes the
    /// instance from where it is to where it should be, which keeps the object's id.
    /// </summary>
    static List<string> Write(RhinoDoc doc, AssemblyDoc state, Prepared prepared, SolveResult result)
    {
      var moved = new List<string>();
      state.Writing = true;
      try
      {
        foreach (ComponentInfo component in prepared.Components)
        {
          if (!IsFree(component))
            continue;
          BodyResult body = result.Body(component.Id);
          if (body == null || body.Group < 0 || result.Groups[body.Group].Status != SolveStatus.Solved)
            continue;
          if (body.Pose.Equals(component.Pose))
            continue;

          Transform back;
          if (!component.Xform.TryGetInverse(out back))
            continue;
          Transform delta = PoseBridge.ToTransform(body.Pose) * back;
          if (doc.Objects.Transform(component.Id, delta, true) != Guid.Empty)
            moved.Add(component.Name);
        }
      }
      finally
      {
        state.Writing = false;
      }
      return moved;
    }

    static SolveReport Report(RhinoDoc doc, AssemblyDoc state, AssemblyModel model, Prepared prepared, SolveResult result,
                              List<string> moved, List<Body> bodiesNow)
    {
      var report = new SolveReport
      {
        Status = result.Status.ToString(),
        Iterations = result.Iterations,
        MaxResidual = result.MaxResidual,
        Milliseconds = result.Milliseconds,
      };
      report.Moved.AddRange(moved);

      foreach (Mate mate in model.Mates)
      {
        var entry = new MateReport
        {
          Name = mate.Name,
          Type = mate.Type,
          Value = mate.Value,
          Align = mate.Align,
          A = Describe(prepared, mate.A),
          B = Describe(prepared, mate.B),
        };
        MateStatus preset;
        int index = prepared.IndexOf(mate.Name);
        if (prepared.Preset.TryGetValue(mate.Name, out preset))
        {
          entry.Status = preset;
        }
        else if (index >= 0)
        {
          entry.Status = result.Constraints[index].Satisfied ? MateStatus.Solved : MateStatus.Conflict;
          entry.Residual = result.Constraints[index].Residual;
        }
        else
        {
          entry.Status = MateStatus.Broken;
        }
        report.Mates.Add(entry);
      }

      FreedomReport freedom = DofAnalysis.Analyze(bodiesNow, prepared.Constraints, Options(doc));
      report.Freedom = freedom.Total;
      foreach (ComponentInfo component in prepared.Components)
      {
        report.Components.Add(new ComponentReport
        {
          Name = component.Name,
          Id = component.Id,
          Definition = component.DefinitionName,
          Grounded = component.Grounded,
          Rigid = component.Rigid,
          Freedom = freedom.Of(component.Id),
        });
      }
      return report;
    }

    /// <summary>A reference in words: the component's name and what was picked on it.</summary>
    static string Describe(Prepared prepared, GeomRef reference)
    {
      string owner;
      if (reference.IsWorld)
      {
        owner = "World";
      }
      else
      {
        ComponentInfo component;
        owner = prepared.ById.TryGetValue(reference.Component, out component) ? component.Name : "(missing)";
      }

      if (reference.Kind == RefKind.Body)
        return owner;
      if (reference.Kind.IsFrame())
        return owner + " " + reference.Kind;
      return owner + " " + (reference.Signature == null ? reference.Kind.ToString().ToLowerInvariant() : reference.Signature.Word);
    }

    // ---- Names ------------------------------------------------------------------

    static string DefaultName(List<RhinoObject> objects)
    {
      if (objects.Count == 1 && !string.IsNullOrWhiteSpace(objects[0].Attributes.Name))
        return objects[0].Attributes.Name.Trim();
      return "Part";
    }

    /// <summary>A block name no definition uses yet: the wanted one, or it with a number.</summary>
    static string FreeDefinitionName(RhinoDoc doc, string wanted)
    {
      string stem = string.IsNullOrWhiteSpace(wanted) ? "Part" : wanted.Trim();
      InstanceDefinition existing = doc.InstanceDefinitions.Find(stem);
      if (existing == null || existing.IsDeleted)
        return stem;
      for (int n = 2; ; n++)
      {
        string candidate = stem + " " + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        existing = doc.InstanceDefinitions.Find(candidate);
        if (existing == null || existing.IsDeleted)
          return candidate;
      }
    }
  }
}
