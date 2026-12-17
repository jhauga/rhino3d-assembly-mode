namespace AssemblyMode.Core.Solver
{
  /// <summary>The numbers a solve runs with. The defaults are the ones the solver was tuned for.</summary>
  public sealed class SolveOptions
  {
    /// <summary>The model's absolute tolerance, a length. A constraint holds when its length error is at most a tenth of it.</summary>
    public double AbsoluteTolerance { get; set; } = 0.001;

    /// <summary>A constraint holds when its direction error is at most this.</summary>
    public double DirectionTolerance { get; set; } = 1e-6;

    /// <summary>The solver stops once the largest residual is below this.</summary>
    public double ResidualTolerance { get; set; } = 1e-10;

    /// <summary>The solver stops once a step is smaller than this.</summary>
    public double StepTolerance { get; set; } = 1e-14;

    /// <summary>A point where the gradient is shorter than this is treated as flat.</summary>
    public double GradientTolerance { get; set; } = 1e-9;

    /// <summary>The most steps one group may take.</summary>
    public int MaxIterations { get; set; } = 100;

    /// <summary>
    /// The most rounds that following the goals may take. A drag solves again on
    /// every mouse move, each time from where the last one ended, so it can set this
    /// low and still arrive.
    /// </summary>
    public int MaxGoalIterations { get; set; } = 100;

    /// <summary>The damping a group starts with.</summary>
    public double InitialDamping { get; set; } = 1e-3;

    /// <summary>The damping never falls below this, so rounding cannot grow into a step along a free direction.</summary>
    public double MinDamping { get; set; } = 1e-12;

    /// <summary>How many times one step may raise the damping and try again.</summary>
    public int MaxRetries { get; set; } = 12;

    /// <summary>The weight of a goal's residuals next to a constraint's.</summary>
    public double GoalWeight { get; set; } = 1e-3;

    /// <summary>Following the goals stops once a round brings them nearer by less than this.</summary>
    public double GoalStepTolerance { get; set; } = 1e-9;

    /// <summary>The most one body may turn in one round of following the goals, in radians.</summary>
    public double GoalTurnLimit { get; set; } = 0.35;

    /// <summary>The most one body may shift in one round of following the goals, in units of the group's length.</summary>
    public double GoalShiftLimit { get; set; } = 0.5;

    /// <summary>How many times a group may be nudged off a flat point.</summary>
    public int MaxKicks { get; set; } = 3;

    /// <summary>The angle of a nudge, in radians.</summary>
    public double KickAngle { get; set; } = 0.01;

    /// <summary>Whether to count the remaining freedom after a solve.</summary>
    public bool ComputeFreedom { get; set; } = true;

    /// <summary>A group with more unknowns than this gets no freedom count.</summary>
    public int MaxFreedomUnknowns { get; set; } = 600;

    /// <summary>A constraint's length error may be this much.</summary>
    public double LengthTolerance => 0.1 * AbsoluteTolerance;
  }
}
