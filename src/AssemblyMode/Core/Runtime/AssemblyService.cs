using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AssemblyMode.Core.Math;
using AssemblyMode.Core.Model;
using AssemblyMode.Core.Solver;
using AssemblyMode.Core.Tools;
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
    internal sealed class Prepared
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
      => AddMate(doc, type, a, b, value, align, false, out name, out message);

    /// <summary>
    /// The same, with <paramref name="flip"/>: the mate is made the other way round. A
    /// distance goes to the other side; any other mate takes the opposite alignment.
    /// </summary>
    public static bool AddMate(RhinoDoc doc, MateType? type, GeomRef a, GeomRef b, double value, AlignChoice? align, bool flip,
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

      if (flip)
      {
        if (settledType == MateType.Distance || settledType == MateType.Insert)
          value = -value;
        else
          settledAlign = settledAlign.Flipped();
      }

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
        state.RaiseChanged();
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
          state.RaiseChanged();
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

    // ---- After Rhino's own tools -----------------------------------------------

    /// <summary>
    /// Solves at once for the components that Rhino's own tools moved since the last
    /// solve. Each of them is asked to stay where the user put it, so the moved part
    /// leads and the parts mated to it follow. A grounded component that was moved
    /// keeps its new place: grounded means the solver will not move it, not that the
    /// user cannot. A group that does not solve is left as it is and its mates show
    /// Conflict. Does nothing when nothing was moved or auto-solve is off.
    /// </summary>
    public static SolveReport Settle(RhinoDoc doc)
    {
      AssemblyDoc state = AssemblyDoc.For(doc);
      AutoSolveWatcher.Claim(doc);
      var movedByUser = new List<Guid>(state.Dirty);
      state.Dirty.Clear();

      AssemblyModel model = state.Model;
      if (movedByUser.Count == 0 || !model.ModeOn || !model.Settings.AutoSolve || model.IsExploded)
        return CurrentReport(doc);

      Prepared prepared = Prepare(doc, state, model);
      var goals = new List<Goal>();
      foreach (Guid id in movedByUser)
      {
        ComponentInfo component;
        if (prepared.ById.TryGetValue(id, out component) && IsFree(component))
          goals.Add(new PoseGoal(id, component.Pose));
      }

      SolveResult result = Run(doc, prepared, goals);
      List<string> moved;
      using (UndoScope.Begin(doc, "Assembly Mode solve"))
        moved = Write(doc, state, prepared, result);
      Finish(doc, state, prepared, result, moved, string.Empty);
      return state.LastReport;
    }

    // ---- Dragging ---------------------------------------------------------------

    /// <summary>
    /// One drag of a component: the assembly as it was when the drag began, the point
    /// that was grabbed, and where every component stands as the drag goes on.
    /// Nothing in the document changes until the drag is committed.
    /// </summary>
    internal sealed class DragSession
    {
      internal Prepared Assembly;
      public Guid Component;
      public Vec3 LocalGrab;
      public readonly Dictionary<Guid, Pose> Current = new Dictionary<Guid, Pose>();

      /// <summary>The model's absolute tolerance.</summary>
      public double Tolerance = 0.001;

      /// <summary>False when the last step found no placement that satisfies the mates.</summary>
      public bool Solved = true;

      /// <summary>
      /// The components the drag has moved so far, each with the transform from where
      /// it stands in the document to where the drag has it.
      /// </summary>
      public List<KeyValuePair<ComponentInfo, Transform>> Moves()
      {
        var moves = new List<KeyValuePair<ComponentInfo, Transform>>();
        foreach (ComponentInfo component in Assembly.Components)
        {
          Pose pose;
          Transform back;
          if (!IsFree(component) || !Current.TryGetValue(component.Id, out pose) || SamePlace(pose, component.Pose, Tolerance))
            continue;
          if (!component.Xform.TryGetInverse(out back))
            continue;
          moves.Add(new KeyValuePair<ComponentInfo, Transform>(component, PoseBridge.ToTransform(pose) * back));
        }
        return moves;
      }

      /// <summary>Takes the drag back to where it began.</summary>
      public void Reset()
      {
        foreach (Body body in Assembly.Bodies)
          Current[body.Id] = body.Pose;
        Solved = true;
      }

      /// <summary>Where the grabbed point is now, in the world.</summary>
      public Point3d GrabNow()
      {
        Pose pose;
        return Current.TryGetValue(Component, out pose) ? PoseBridge.ToPoint(pose.Apply(LocalGrab)) : Point3d.Unset;
      }
    }

    /// <summary>
    /// Begins a drag of a component by a point of the world on it. Returns null, with
    /// the reason, for a component that cannot be dragged.
    /// </summary>
    public static DragSession BeginDrag(RhinoDoc doc, Guid componentId, Point3d grabWorld, out string message)
    {
      message = null;
      AssemblyDoc state = AssemblyDoc.For(doc);
      ComponentInfo component = ComponentTable.Find(doc, componentId);
      if (component == null)
      {
        message = "That object is not a component.";
        return null;
      }
      if (!component.Rigid)
      {
        message = component.Name + " is scaled or mirrored and cannot be dragged.";
        return null;
      }
      if (component.Grounded)
      {
        message = component.Name + " is grounded and cannot be dragged. Free it with AsmGround first.";
        return null;
      }
      if (state.Model.IsExploded)
      {
        message = "The assembly is exploded; collapse it before dragging.";
        return null;
      }

      var session = new DragSession
      {
        Assembly = Prepare(doc, state, state.Model),
        Component = component.Id,
        LocalGrab = component.Pose.Inverse().Apply(PoseBridge.ToVec(grabWorld)),
        Tolerance = doc.ModelAbsoluteTolerance,
      };
      foreach (Body body in session.Assembly.Bodies)
        session.Current[body.Id] = body.Pose;
      return session;
    }

    /// <summary>
    /// One step of a drag: the grabbed point is asked to go to <paramref name="target"/>
    /// and the assembly is solved from where the last step left it. The component
    /// goes as far toward the target as its mates allow.
    /// </summary>
    public static bool DragTo(RhinoDoc doc, DragSession session, Point3d target)
      => DragTo(doc, session, target, false);

    /// <summary>
    /// The same; with <paramref name="thorough"/> the step is solved all the way, as
    /// the last step of a drag is, and as a drag given by two typed points has to be.
    /// </summary>
    public static bool DragTo(RhinoDoc doc, DragSession session, Point3d target, bool thorough)
    {
      if (session == null)
        return false;

      var bodies = new List<Body>();
      foreach (Body body in session.Assembly.Bodies)
        bodies.Add(new Body(body.Id, session.Current[body.Id], body.Fixed));

      SolveOptions options = Options(doc);
      // Every mouse move starts where the last one ended, so a few steps are enough.
      if (!thorough)
        options.MaxGoalIterations = 12;
      var goals = new Goal[] { new PointGoal(session.Component, session.LocalGrab, PoseBridge.ToVec(target)) };
      SolveResult result = MateSolver.Solve(bodies, session.Assembly.Constraints, goals, options);

      BodyResult dragged = result.Body(session.Component);
      session.Solved = dragged != null && (dragged.Group < 0 || result.Groups[dragged.Group].Status == SolveStatus.Solved);
      foreach (BodyResult body in result.Bodies)
      {
        if (body.Group >= 0 && result.Groups[body.Group].Status == SolveStatus.Solved)
          session.Current[body.Id] = body.Pose;
      }
      return session.Solved;
    }

    /// <summary>Ends a drag by moving the components to where the drag has them, in one undo step.</summary>
    public static bool EndDrag(RhinoDoc doc, DragSession session, out string message)
    {
      message = null;
      if (session == null)
        return false;

      AssemblyDoc state = AssemblyDoc.For(doc);
      List<string> moved;
      using (UndoScope.Begin(doc, "Assembly Mode drag"))
        moved = WriteTargets(doc, state, session.Assembly, session.Current);

      state.Dirty.Clear();
      SolveReport report = Check(doc);
      report.Moved.AddRange(moved);
      message = moved.Count == 0 ? "Nothing moved." : string.Join(", ", moved) + (moved.Count == 1 ? " moved." : " moved.");
      report.Message = message;
      state.RaiseChanged();
      if (moved.Count > 0)
        doc.Views.Redraw();
      return moved.Count > 0;
    }

    // ---- Explode and collapse ---------------------------------------------------

    /// <summary>
    /// Spreads the components apart: each free one moves straight away from the
    /// assembly's center, by its distance from it times the factor less one. Where
    /// each stood is kept in the model, and saved with it, for the collapse. While
    /// the assembly is exploded no mate is solved and every mate shows Paused.
    /// Exploding an exploded assembly starts again from where the components stood.
    /// </summary>
    public static bool Explode(RhinoDoc doc, double factor, out string message)
    {
      AssemblyDoc state = AssemblyDoc.For(doc);
      if (double.IsNaN(factor) || double.IsInfinity(factor) || factor <= 1.0)
      {
        message = "The explode factor is a number above 1, such as 2.";
        return false;
      }

      int moved = 0;
      using (UndoScope.Begin(doc, "Assembly Mode explode"))
      {
        UndoBridge.Record(doc, state);
        if (state.Model.IsExploded)
          PutBack(doc, state);

        List<ComponentInfo> components = ComponentTable.List(doc);
        var boxes = new List<ExplodeBox>();
        foreach (ComponentInfo component in components)
        {
          BoundingBox box = component.Object.Geometry.GetBoundingBox(true);
          if (box.IsValid)
            boxes.Add(new ExplodeBox(component.Id, PoseBridge.ToVec(box.Min), PoseBridge.ToVec(box.Max), !IsFree(component)));
        }

        Dictionary<Guid, Vec3> plan = ExplodePlanner.Plan(boxes, factor);
        if (plan.Count > 0)
        {
          var stood = new List<CollapsedPose>();
          state.Writing = true;
          try
          {
            foreach (ComponentInfo component in components)
            {
              Vec3 offset;
              if (!plan.TryGetValue(component.Id, out offset))
                continue;
              stood.Add(new CollapsedPose(component.Id, component.Pose));
              if (offset.Length <= 1e-4 * doc.ModelAbsoluteTolerance)
                continue;
              if (doc.Objects.Transform(component.Id, Transform.Translation(PoseBridge.ToVector(offset)), true) != Guid.Empty)
                moved++;
            }
          }
          finally
          {
            state.Writing = false;
          }
          state.Model.Exploded = new ExplodedState(factor, stood);
        }
      }

      state.Dirty.Clear();
      Check(doc);
      state.RaiseChanged();
      doc.Views.Redraw();

      if (!state.Model.IsExploded)
      {
        message = "There is no free component to move apart.";
        return false;
      }
      message = "Exploded by a factor of " + factor.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
              + ": " + Count(moved, "component") + " moved. The mates are paused until the assembly is collapsed.";
      return true;
    }

    /// <summary>
    /// Brings an exploded assembly back: every component returns to where it stood
    /// before the explode, and the mates are solved again.
    /// </summary>
    public static bool Collapse(RhinoDoc doc, out string message)
    {
      AssemblyDoc state = AssemblyDoc.For(doc);
      if (!state.Model.IsExploded)
      {
        message = "The assembly is not exploded.";
        return false;
      }

      using (UndoScope.Begin(doc, "Assembly Mode collapse"))
      {
        UndoBridge.Record(doc, state);
        PutBack(doc, state);
        SolveInside(doc, state);
      }
      state.Dirty.Clear();
      doc.Views.Redraw();

      SolveReport report = state.LastReport;
      message = report != null && report.Solved
        ? "Collapsed. Every mate holds."
        : "Collapsed. Some mates do not hold; AsmSolve lists them.";
      return true;
    }

    /// <summary>Moves every component back to where it stood before the explode and forgets the explode.</summary>
    static void PutBack(RhinoDoc doc, AssemblyDoc state)
    {
      ExplodedState exploded = state.Model.Exploded;
      state.Model.Exploded = null;
      if (exploded == null)
        return;

      var prepared = new Prepared { Components = ComponentTable.List(doc) };
      var targets = new Dictionary<Guid, Pose>();
      foreach (CollapsedPose entry in exploded.Poses)
        targets[entry.Component] = entry.Pose;
      WriteTargets(doc, state, prepared, targets);
    }

    static string Count(int number, string noun)
      => number.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + noun + (number == 1 ? string.Empty : "s");

    // ---- Bill of materials ------------------------------------------------------

    /// <summary>
    /// The bill of materials: one line per block that has components, with how many
    /// there are, the block's description, and the name of the file it is linked to.
    /// </summary>
    public static List<BomLine> Bom(RhinoDoc doc)
    {
      var parts = new List<BomPart>();
      foreach (ComponentInfo component in ComponentTable.List(doc))
      {
        InstanceDefinition definition = component.Definition;
        if (definition == null)
        {
          parts.Add(new BomPart(component.Id.ToString("D"), component.Name));
          continue;
        }

        string source = string.Empty;
        if (definition.UpdateType != InstanceDefinitionUpdateType.Static && !string.IsNullOrWhiteSpace(definition.SourceArchive))
          source = Path.GetFileName(definition.SourceArchive);
        parts.Add(new BomPart(definition.Id.ToString("D"), definition.Name, definition.Description, source));
      }
      return BomBuilder.Build(parts);
    }

    // ---- Settings ---------------------------------------------------------------

    /// <summary>
    /// Sets whether the mates are solved again after Rhino's own tools move a
    /// component, and the colour of the entity under the cursor while picking. A null
    /// leaves a setting as it is. The colour is #rrggbb.
    /// </summary>
    public static bool SetOptions(RhinoDoc doc, bool? autoSolve, string highlight, out string message)
    {
      AssemblyDoc state = AssemblyDoc.For(doc);
      string colour = null;
      if (!string.IsNullOrWhiteSpace(highlight))
      {
        int r, g, b;
        if (!ModelSettings.TryParseColor(highlight, out r, out g, out b))
        {
          message = "The highlight colour is written as #rrggbb, such as #e8590c.";
          return false;
        }
        colour = ModelSettings.FormatColor(r, g, b);
      }

      using (UndoScope.Begin(doc, "Assembly Mode options"))
      {
        UndoBridge.Record(doc, state);
        if (autoSolve.HasValue)
          state.Model.Settings.AutoSolve = autoSolve.Value;
        if (colour != null)
          state.Model.Settings.Highlight = colour;
      }
      state.RaiseChanged();
      message = "Solve after moves is " + (state.Model.Settings.AutoSolve ? "on" : "off")
              + "; the highlight colour is " + state.Model.Settings.Highlight + ".";
      return true;
    }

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

    /// <summary>
    /// True when two placements differ by less than the solver can tell apart: a ten
    /// thousandth of the model's tolerance, and a billionth of a radian. A solve that
    /// passes through goals brings a part that its mates hold back to where it was,
    /// give or take that much; that is not a move, and it is not written as one.
    /// </summary>
    static bool SamePlace(Pose a, Pose b, double absoluteTolerance) => a.EpsilonEquals(b, 1e-4 * absoluteTolerance, 1e-9);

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
      var targets = new Dictionary<Guid, Pose>();
      foreach (ComponentInfo component in prepared.Components)
      {
        BodyResult body = result.Body(component.Id);
        if (body != null && body.Group >= 0 && result.Groups[body.Group].Status == SolveStatus.Solved)
          targets[component.Id] = body.Pose;
      }
      return WriteTargets(doc, state, prepared, targets);
    }

    /// <summary>Moves each free component that has a target to it, and returns the names of those that moved.</summary>
    static List<string> WriteTargets(RhinoDoc doc, AssemblyDoc state, Prepared prepared, Dictionary<Guid, Pose> targets)
    {
      var moved = new List<string>();
      state.Writing = true;
      try
      {
        foreach (ComponentInfo component in prepared.Components)
        {
          Pose target;
          if (!IsFree(component) || !targets.TryGetValue(component.Id, out target))
            continue;
          if (SamePlace(target, component.Pose, doc.ModelAbsoluteTolerance))
            continue;

          Transform back;
          if (!component.Xform.TryGetInverse(out back))
            continue;
          Transform delta = PoseBridge.ToTransform(target) * back;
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
          ComponentA = mate.A.Component,
          ComponentB = mate.B.Component,
          OwnerA = Owner(prepared, mate.A),
          OwnerB = Owner(prepared, mate.B),
          HasValue = mate.HasValue,
        };
        MateStatus preset;
        int index = prepared.IndexOf(mate.Name);
        if (prepared.Preset.TryGetValue(mate.Name, out preset))
        {
          entry.Status = preset;
          // Left out of solving, so its form is not known here; only a lock and an
          // angle are sure to have no alignment to set.
          entry.UsesAlign = mate.Type != MateType.Lock && mate.Type != MateType.Angle;
        }
        else if (index >= 0)
        {
          entry.Status = result.Constraints[index].Satisfied ? MateStatus.Solved : MateStatus.Conflict;
          entry.Residual = result.Constraints[index].Residual;
          MateForm form = prepared.Constraints[index].Form;
          entry.UsesAlign = MateRules.UsesAlignment(form) || MateRules.UsesSide(form);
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
      string owner = Owner(prepared, reference);

      if (reference.Kind == RefKind.Body)
        return owner;
      if (reference.Kind.IsFrame())
        return owner + " " + reference.Kind;
      return owner + " " + (reference.Signature == null ? reference.Kind.ToString().ToLowerInvariant() : reference.Signature.Word);
    }

    /// <summary>The name of the component a reference is on, or World.</summary>
    static string Owner(Prepared prepared, GeomRef reference)
    {
      if (reference.IsWorld)
        return "World";
      ComponentInfo component;
      return prepared.ById.TryGetValue(reference.Component, out component) ? component.Name : "(missing)";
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
