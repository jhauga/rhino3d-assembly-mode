using AssemblyMode.Core.Model;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Locks two components together as they stand. Two components are picked, not
  /// two entities, and they then move as one. Scripted: <c>_-AsmLock 40,40,10
  /// 27,18,25</c>.
  /// </summary>
  public class AsmLockCommand : MateCommandBase
  {
    public override string EnglishName => "AsmLock";

    protected override MateType? FixedType => MateType.Lock;
  }
}
