using System;
using System.Collections.Generic;
using AssemblyMode.Core.Math;
using AssemblyMode.Core.Model;

namespace AssemblyMode.Core.Solver
{
  /// <summary>
  /// The equations of one group: its residuals and their Jacobian at the placements
  /// its bodies stand in.
  ///
  /// Each free body has six unknowns: a translation step in units of the group's
  /// characteristic length, and a small rotation vector in the world frame. The body
  /// turns about its pivot, the middle of its own mate anchors, and not about its
  /// origin: a block's base point can lie far from its geometry, and turning about a
  /// distant point would swing the part instead of turning it.
  ///
  /// The Jacobian is exact. A residual depends on a body only through the anchor and
  /// the direction of that body's entity, and how those two move with the six
  /// unknowns is plain kinematics, so each block is the residual's gradients chained
  /// with it. A direction that a mate does not feel therefore has a slope of exactly
  /// zero, which is what lets a part that is free to slide or spin stay where it is.
  /// </summary>
  internal sealed class GroupSystem
  {
    /// <summary>One constraint or one goal: a block of residual rows on one or two bodies.</summary>
    sealed class Term
    {
      public Constraint Constraint;
      public Goal Goal;
      public int ConstraintIndex = -1;
      public int BodyA = -1;        // index into the pose array, or -1 for the world
      public int BodyB = -1;        // the same; -1 too for a goal, which has one body
      public int LocalA = -1;       // the body's number among the group's free bodies, or -1
      public int LocalB = -1;
      public int Row;
      public int Count;
      public double[] BlockA;       // Count rows by six columns, row-major; null when the body is not free
      public double[] BlockB;
      public bool IsGoal => Goal != null;
      public int ColumnA => 6 * LocalA;
      public int ColumnB => 6 * LocalB;
    }

    readonly Pose[] _poses;
    readonly int[] _free;
    readonly Vec3[] _pivots;
    readonly List<Term> _terms = new List<Term>();
    readonly double _goalWeight;
    readonly Vec3[] _gO1 = new Vec3[7];
    readonly Vec3[] _gD1 = new Vec3[7];
    readonly Vec3[] _gO2 = new Vec3[7];
    readonly Vec3[] _gD2 = new Vec3[7];
    int _rows;

    /// <param name="poses">The working placements of every body. This group moves only its own.</param>
    /// <param name="free">The indices of the group's free bodies in <paramref name="poses"/>.</param>
    public GroupSystem(Pose[] poses, IReadOnlyList<int> free, SolveOptions options)
    {
      _poses = poses;
      _free = new int[free.Count];
      for (int i = 0; i < free.Count; i++)
        _free[i] = free[i];
      _pivots = new Vec3[_free.Length];
      _goalWeight = options.GoalWeight;
      Length = 1.0;
    }

    /// <summary>The group's characteristic length. Set by <see cref="Measure"/>.</summary>
    public double Length { get; private set; }

    public int Unknowns => 6 * _free.Length;

    public int Rows => _rows;

    public int FreeCount => _free.Length;

    /// <summary>The index in the pose array of the group's free body number <paramref name="local"/>.</summary>
    public int BodyIndex(int local) => _free[local];

    Pose PoseOf(int bodyIndex) => bodyIndex < 0 ? Pose.Identity : _poses[bodyIndex];

    Vec3 PivotOf(int local) => _poses[_free[local]].Apply(_pivots[local]);

    public void AddConstraint(Constraint constraint, int constraintIndex, int bodyA, int bodyB)
    {
      Attach(new Term
      {
        Constraint = constraint,
        ConstraintIndex = constraintIndex,
        BodyA = bodyA,
        BodyB = bodyB,
        Count = Residuals.Count(constraint.Form),
      });
    }

    public void AddGoal(Goal goal, int body)
    {
      Attach(new Term
      {
        Goal = goal,
        BodyA = body,
        Count = goal is PoseGoal ? 6 : 3,
      });
    }

    void Attach(Term term)
    {
      term.Row = _rows;
      _rows += term.Count;
      term.LocalA = term.BodyA < 0 ? -1 : Array.IndexOf(_free, term.BodyA);
      term.LocalB = term.BodyB < 0 ? -1 : Array.IndexOf(_free, term.BodyB);
      if (term.LocalA >= 0)
        term.BlockA = new double[term.Count * 6];
      // Both ends on one body: its slopes are summed into the one block.
      if (term.LocalB >= 0 && term.LocalB != term.LocalA)
        term.BlockB = new double[term.Count * 6];
      _terms.Add(term);
    }

    /// <summary>
    /// Sets the characteristic length and the pivots from where the group stands now.
    /// The length is the largest extent of the box around the entity anchors and the
    /// goal points, or 1 when that is below 1e-9. A body's pivot is the middle of its
    /// own mate anchors, kept in the body's coordinates so that it moves with the body;
    /// a body with no mate turns about the point a goal holds it by, or about its
    /// origin. Call it once, after the last term
    /// is added and before the first residual is taken.
    /// </summary>
    public void Measure()
    {
      bool any = false;
      Vec3 low = Vec3.Zero;
      Vec3 high = Vec3.Zero;
      var sums = new Vec3[_free.Length];
      var counts = new int[_free.Length];

      Action<Vec3, int> include = (point, local) =>
      {
        if (!point.IsFinite)
          return;
        if (local >= 0)
        {
          sums[local] += point;
          counts[local]++;
        }
        if (!any)
        {
          low = point;
          high = point;
          any = true;
          return;
        }
        low = new Vec3(System.Math.Min(low.X, point.X), System.Math.Min(low.Y, point.Y), System.Math.Min(low.Z, point.Z));
        high = new Vec3(System.Math.Max(high.X, point.X), System.Math.Max(high.Y, point.Y), System.Math.Max(high.Z, point.Z));
      };

      foreach (Term term in _terms)
      {
        if (term.Constraint != null)
        {
          include(PoseOf(term.BodyA).Apply(term.Constraint.FirstEntity.Origin), term.LocalA);
          include(PoseOf(term.BodyB).Apply(term.Constraint.SecondEntity.Origin), term.LocalB);
          continue;
        }

        // A goal's points size the group but do not move a pivot: a part that turns
        // on its mates turns about them, wherever it is grabbed.
        var pointGoal = term.Goal as PointGoal;
        if (pointGoal != null)
        {
          include(PoseOf(term.BodyA).Apply(pointGoal.LocalPoint), -1);
          include(pointGoal.Target, -1);
        }
        var poseGoal = term.Goal as PoseGoal;
        if (poseGoal != null)
        {
          include(PoseOf(term.BodyA).Translation, -1);
          include(poseGoal.Target.Translation, -1);
        }
      }

      // A body with a goal and no mate turns about the point it is held by.
      foreach (Term term in _terms)
      {
        var grabbed = term.Goal as PointGoal;
        if (grabbed != null && term.LocalA >= 0 && counts[term.LocalA] == 0)
        {
          sums[term.LocalA] = PoseOf(term.BodyA).Apply(grabbed.LocalPoint);
          counts[term.LocalA] = 1;
        }
      }

      Vec3 size = high - low;
      double extent = any ? System.Math.Max(size.X, System.Math.Max(size.Y, size.Z)) : 0.0;
      Length = extent < 1e-9 ? 1.0 : extent;

      for (int local = 0; local < _free.Length; local++)
      {
        _pivots[local] = counts[local] == 0
          ? Vec3.Zero
          : _poses[_free[local]].Inverse().Apply(sums[local] / counts[local]);
      }
    }

    // ---- Residuals --------------------------------------------------------------

    void EvaluateTerm(Term term, double[] into, int offset)
    {
      if (term.Constraint != null)
      {
        Residuals.Evaluate(term.Constraint, PoseOf(term.BodyA), PoseOf(term.BodyB), Length, into, offset);
        return;
      }

      Pose pose = PoseOf(term.BodyA);
      double scale = _goalWeight / Length;
      var pointGoal = term.Goal as PointGoal;
      if (pointGoal != null)
      {
        Put(into, offset, (pose.Apply(pointGoal.LocalPoint) - pointGoal.Target) * scale);
        return;
      }

      var poseGoal = (PoseGoal)term.Goal;
      Put(into, offset, (pose.Rotation * poseGoal.Target.Rotation.Conjugate).Log() * _goalWeight);
      Put(into, offset + 3, (pose.Translation - poseGoal.Target.Translation) * scale);
    }

    static void Put(double[] into, int offset, Vec3 value)
    {
      into[offset] = value.X;
      into[offset + 1] = value.Y;
      into[offset + 2] = value.Z;
    }

    /// <summary>
    /// Fills <paramref name="r"/> with the residuals at the current placements. The rows
    /// of the goals are left at zero when <paramref name="withGoals"/> is false.
    /// </summary>
    public void Residual(double[] r, bool withGoals)
    {
      Array.Clear(r, 0, r.Length);
      foreach (Term term in _terms)
      {
        if (term.IsGoal && !withGoals)
          continue;
        EvaluateTerm(term, r, term.Row);
      }
    }

    /// <summary>The largest absolute residual of the constraints in <paramref name="r"/>.</summary>
    public double MaxConstraintResidual(double[] r)
    {
      double max = 0.0;
      foreach (Term term in _terms)
      {
        if (term.IsGoal)
          continue;
        for (int i = 0; i < term.Count; i++)
          max = System.Math.Max(max, System.Math.Abs(r[term.Row + i]));
      }
      return max;
    }

    /// <summary>
    /// True when every constraint holds for the residuals <paramref name="r"/>: each
    /// length error and each direction error is within its tolerance.
    /// </summary>
    public bool Holds(double[] r, SolveOptions options)
    {
      foreach (Term term in _terms)
      {
        if (term.IsGoal)
          continue;
        for (int i = 0; i < term.Count; i++)
        {
          double value = System.Math.Abs(r[term.Row + i]);
          bool within = Residuals.IsLength(term.Constraint.Form, i)
            ? value * Length <= options.LengthTolerance
            : value <= options.DirectionTolerance;
          if (!within)
            return false;
        }
      }
      return true;
    }

    /// <summary>The largest absolute residual of the goals in <paramref name="r"/>, with the goal weight taken out.</summary>
    public double MaxGoalResidual(double[] r)
    {
      double max = 0.0;
      foreach (Term term in _terms)
      {
        if (!term.IsGoal)
          continue;
        for (int i = 0; i < term.Count; i++)
          max = System.Math.Max(max, System.Math.Abs(r[term.Row + i]));
      }
      return _goalWeight > 0.0 ? max / _goalWeight : max;
    }

    /// <summary>
    /// How far the goals are from being met: the length of all the goal residuals in
    /// <paramref name="r"/> taken together, with the goal weight taken out. The largest
    /// one alone would not do: a goal that cannot be met in one direction would hide
    /// all progress in the others.
    /// </summary>
    public double GoalMiss(double[] r)
    {
      double sum = 0.0;
      foreach (Term term in _terms)
      {
        if (!term.IsGoal)
          continue;
        for (int i = 0; i < term.Count; i++)
          sum += r[term.Row + i] * r[term.Row + i];
      }
      double length = System.Math.Sqrt(sum);
      return _goalWeight > 0.0 ? length / _goalWeight : length;
    }

    public static double SumOfSquares(double[] r)
    {
      double sum = 0.0;
      for (int i = 0; i < r.Length; i++)
        sum += r[i] * r[i];
      return sum;
    }

    // ---- Jacobian ---------------------------------------------------------------

    /// <summary>Works out the Jacobian at the current placements and keeps it in blocks, one per term and body.</summary>
    public void Differentiate(bool withGoals)
    {
      foreach (Term term in _terms)
      {
        if (term.BlockA != null)
          Array.Clear(term.BlockA, 0, term.BlockA.Length);
        if (term.BlockB != null)
          Array.Clear(term.BlockB, 0, term.BlockB.Length);

        if (term.IsGoal)
        {
          if (withGoals)
            DifferentiateGoal(term);
        }
        else if (term.Constraint.Form == MateForm.Lock)
        {
          DifferentiateLock(term);
        }
        else
        {
          DifferentiateConstraint(term);
        }
      }
    }

    void DifferentiateConstraint(Term term)
    {
      Constraint constraint = term.Constraint;
      Pose first = PoseOf(term.BodyA);
      Pose second = PoseOf(term.BodyB);
      Vec3 o1 = first.Apply(constraint.FirstEntity.Origin);
      Vec3 o2 = second.Apply(constraint.SecondEntity.Origin);
      Vec3 d1 = first.Rotate(constraint.FirstEntity.Direction);
      Vec3 d2 = second.Rotate(constraint.SecondEntity.Direction);

      Residuals.Gradients(constraint, o1, d1, o2, d2, Length, _gO1, _gD1, _gO2, _gD2);

      if (term.LocalA >= 0)
        Chain(term.BlockA, term.Count, _gO1, _gD1, o1, d1, PivotOf(term.LocalA));
      if (term.LocalB >= 0)
        Chain(term.BlockB ?? term.BlockA, term.Count, _gO2, _gD2, o2, d2, PivotOf(term.LocalB));
    }

    /// <summary>
    /// Adds to a block the slopes of each residual with respect to one body's six
    /// unknowns. A translation step dt moves the anchor by Length dt; a rotation w
    /// about the pivot moves it by w x (anchor - pivot) and turns the direction by
    /// w x direction.
    /// </summary>
    void Chain(double[] block, int count, Vec3[] gO, Vec3[] gD, Vec3 anchor, Vec3 direction, Vec3 pivot)
    {
      Vec3 arm = anchor - pivot;
      for (int i = 0; i < count; i++)
      {
        Vec3 shift = gO[i] * Length;
        Vec3 turn = Vec3.Cross(arm, gO[i]) + Vec3.Cross(direction, gD[i]);
        int at = i * 6;
        block[at] += shift.X;
        block[at + 1] += shift.Y;
        block[at + 2] += shift.Z;
        block[at + 3] += turn.X;
        block[at + 4] += turn.Y;
        block[at + 5] += turn.Z;
      }
    }

    void DifferentiateLock(Term term)
    {
      Pose frame1 = PoseOf(term.BodyA) * term.Constraint.FirstEntity.AsPose();
      Pose frame2 = PoseOf(term.BodyB) * term.Constraint.SecondEntity.AsPose();
      Vec3 turn = (frame2.Rotation * frame1.Rotation.Conjugate).Log();
      double inverse = 1.0 / Length;

      // Turning the second body by w adds J(turn) w to the rotation rows; turning the
      // first body takes J(-turn) w away, J being the inverse left Jacobian of rotations.
      if (term.LocalA >= 0)
      {
        AddRotationRows(term.BlockA, 0, InverseLeftJacobian(-turn), -1.0);
        AddPointRows(term.BlockA, 3, frame1.Translation - PivotOf(term.LocalA), -inverse);
      }
      if (term.LocalB >= 0)
      {
        double[] block = term.BlockB ?? term.BlockA;
        AddRotationRows(block, 0, InverseLeftJacobian(turn), 1.0);
        AddPointRows(block, 3, frame2.Translation - PivotOf(term.LocalB), inverse);
      }
    }

    void DifferentiateGoal(Term term)
    {
      if (term.LocalA < 0)
        return;
      Pose pose = PoseOf(term.BodyA);
      Vec3 pivot = PivotOf(term.LocalA);
      double scale = _goalWeight / Length;

      var pointGoal = term.Goal as PointGoal;
      if (pointGoal != null)
      {
        AddPointRows(term.BlockA, 0, pose.Apply(pointGoal.LocalPoint) - pivot, scale);
        return;
      }

      var poseGoal = (PoseGoal)term.Goal;
      Vec3 turn = (pose.Rotation * poseGoal.Target.Rotation.Conjugate).Log();
      AddRotationRows(term.BlockA, 0, InverseLeftJacobian(turn), _goalWeight);
      AddPointRows(term.BlockA, 3, pose.Translation - pivot, scale);
    }

    /// <summary>Three rows that follow a point of the body: residual i is the point's coordinate i times <paramref name="scale"/>.</summary>
    void AddPointRows(double[] block, int row, Vec3 arm, double scale)
    {
      for (int i = 0; i < 3; i++)
      {
        Vec3 axis = i == 0 ? Vec3.UnitX : (i == 1 ? Vec3.UnitY : Vec3.UnitZ);
        Vec3 turn = Vec3.Cross(arm, axis) * scale;
        int at = (row + i) * 6;
        block[at + i] += scale * Length;
        block[at + 3] += turn.X;
        block[at + 4] += turn.Y;
        block[at + 5] += turn.Z;
      }
    }

    /// <summary>Three rows whose rotation columns are a 3 by 3 matrix times <paramref name="scale"/>.</summary>
    static void AddRotationRows(double[] block, int row, double[] matrix, double scale)
    {
      for (int i = 0; i < 3; i++)
        for (int j = 0; j < 3; j++)
          block[(row + i) * 6 + 3 + j] += matrix[i * 3 + j] * scale;
    }

    /// <summary>
    /// The matrix J for which log(exp(w) exp(phi)) is phi + J w to first order in w:
    /// I - [phi]x / 2 + c [phi]x^2 with c = 1 / t^2 - cot(t / 2) / (2 t), t the length
    /// of phi. Row-major.
    /// </summary>
    static double[] InverseLeftJacobian(Vec3 phi)
    {
      double t = phi.Length;
      double c = t < 1e-4
        ? 1.0 / 12.0 + t * t / 720.0
        : 1.0 / (t * t) - System.Math.Cos(0.5 * t) / (2.0 * t * System.Math.Sin(0.5 * t));

      double x = phi.X, y = phi.Y, z = phi.Z;
      // [phi]x and its square.
      double[] k = { 0.0, -z, y, z, 0.0, -x, -y, x, 0.0 };
      double[] kk =
      {
        -(y * y + z * z), x * y, x * z,
        x * y, -(x * x + z * z), y * z,
        x * z, y * z, -(x * x + y * y),
      };

      var result = new double[9];
      for (int i = 0; i < 9; i++)
        result[i] = (i % 4 == 0 ? 1.0 : 0.0) - 0.5 * k[i] + c * kk[i];
      return result;
    }

    /// <summary>
    /// From the blocks of the last <see cref="Differentiate"/> and the residuals
    /// <paramref name="r"/>: the gradient J^T r, and J^T J when <paramref name="normal"/>
    /// is given.
    /// </summary>
    public void Assemble(double[] r, bool withGoals, double[] gradient, Matrix normal)
    {
      Array.Clear(gradient, 0, gradient.Length);

      foreach (Term term in _terms)
      {
        if (term.IsGoal && !withGoals)
          continue;

        Accumulate(term, term.BlockA, term.ColumnA, r, gradient);
        Accumulate(term, term.BlockB, term.ColumnB, r, gradient);

        if (normal == null)
          continue;
        Products(term, term.BlockA, term.ColumnA, term.BlockA, term.ColumnA, normal);
        Products(term, term.BlockB, term.ColumnB, term.BlockB, term.ColumnB, normal);
        Products(term, term.BlockA, term.ColumnA, term.BlockB, term.ColumnB, normal);
        Products(term, term.BlockB, term.ColumnB, term.BlockA, term.ColumnA, normal);
      }
    }

    static void Accumulate(Term term, double[] block, int column, double[] r, double[] gradient)
    {
      if (block == null)
        return;
      for (int i = 0; i < term.Count; i++)
      {
        double residual = r[term.Row + i];
        if (residual == 0.0)
          continue;
        for (int k = 0; k < 6; k++)
          gradient[column + k] += block[i * 6 + k] * residual;
      }
    }

    static void Products(Term term, double[] left, int leftColumn, double[] right, int rightColumn, Matrix normal)
    {
      if (left == null || right == null)
        return;
      for (int a = 0; a < 6; a++)
      {
        for (int b = 0; b < 6; b++)
        {
          double sum = 0.0;
          for (int i = 0; i < term.Count; i++)
            sum += left[i * 6 + a] * right[i * 6 + b];
          if (sum != 0.0)
            normal[leftColumn + a, rightColumn + b] += sum;
        }
      }
    }

    /// <summary>The whole Jacobian as one matrix, a row per residual and six columns per free body.</summary>
    public Matrix Dense(bool withGoals)
    {
      Differentiate(withGoals);
      var dense = new Matrix(_rows, Unknowns);
      foreach (Term term in _terms)
      {
        if (term.IsGoal && !withGoals)
          continue;
        Copy(term, term.BlockA, term.ColumnA, dense);
        Copy(term, term.BlockB, term.ColumnB, dense);
      }
      return dense;
    }

    static void Copy(Term term, double[] block, int column, Matrix dense)
    {
      if (block == null)
        return;
      for (int i = 0; i < term.Count; i++)
        for (int k = 0; k < 6; k++)
          dense[term.Row + i, column + k] = block[i * 6 + k];
    }

    // ---- Moving -----------------------------------------------------------------

    /// <summary>
    /// Moves every free body by its six numbers of <paramref name="dx"/>: a turn about
    /// the body's pivot and a shift.
    /// </summary>
    public void Step(double[] dx)
    {
      for (int local = 0; local < _free.Length; local++)
      {
        int c = 6 * local;
        var shift = new Vec3(dx[c], dx[c + 1], dx[c + 2]) * Length;
        var rotation = new Vec3(dx[c + 3], dx[c + 4], dx[c + 5]);
        Move(local, shift, rotation);
      }
    }

    /// <summary>Turns every free body about its pivot by a rotation vector given in the world frame.</summary>
    public void Turn(Vec3 rotationVector)
    {
      for (int local = 0; local < _free.Length; local++)
        Move(local, Vec3.Zero, rotationVector);
    }

    void Move(int local, Vec3 shift, Vec3 rotationVector)
    {
      int body = _free[local];
      Pose pose = _poses[body];
      if (rotationVector.X == 0.0 && rotationVector.Y == 0.0 && rotationVector.Z == 0.0)
      {
        // No turn: the rotation is kept as it is, to the bit.
        _poses[body] = new Pose(pose.Rotation, pose.Translation + shift);
        return;
      }
      Vec3 pivot = pose.Apply(_pivots[local]);
      Quat turn = Quat.Exp(rotationVector);
      _poses[body] = new Pose((turn * pose.Rotation).Normalized(), pivot + turn.Rotate(pose.Translation - pivot) + shift);
    }

    public Pose[] Save()
    {
      var saved = new Pose[_free.Length];
      for (int i = 0; i < _free.Length; i++)
        saved[i] = _poses[_free[i]];
      return saved;
    }

    public void Restore(Pose[] saved)
    {
      for (int i = 0; i < _free.Length; i++)
        _poses[_free[i]] = saved[i];
    }

    // ---- Reporting --------------------------------------------------------------

    /// <summary>
    /// Fills the errors of each of the group's constraints at the current placements
    /// and says whether it holds.
    /// </summary>
    public void Judge(IList<ConstraintResult> results, SolveOptions options)
    {
      var buffer = new double[7];
      foreach (Term term in _terms)
      {
        if (term.IsGoal)
          continue;

        EvaluateTerm(term, buffer, 0);
        double lengthError = 0.0;
        double directionError = 0.0;
        double largest = 0.0;
        for (int i = 0; i < term.Count; i++)
        {
          double value = System.Math.Abs(buffer[i]);
          largest = System.Math.Max(largest, value);
          if (Residuals.IsLength(term.Constraint.Form, i))
            lengthError = System.Math.Max(lengthError, value * Length);
          else
            directionError = System.Math.Max(directionError, value);
        }

        ConstraintResult result = results[term.ConstraintIndex];
        result.LengthError = lengthError;
        result.DirectionError = directionError;
        result.Residual = largest;
        result.Satisfied = lengthError <= options.LengthTolerance && directionError <= options.DirectionTolerance
                        && !double.IsNaN(largest);
      }
    }

    /// <summary>The Jacobian of the constraints alone at the current placements, as J^T J.</summary>
    public Matrix ConstraintNormal()
    {
      Differentiate(false);
      var normal = new Matrix(Unknowns, Unknowns);
      var gradient = new double[Unknowns];
      Assemble(new double[_rows], false, gradient, normal);
      return normal;
    }
  }
}
