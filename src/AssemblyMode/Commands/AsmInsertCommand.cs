using AssemblyMode.Core.Model;

namespace AssemblyMode.Commands
{
  /// <summary>
  /// Seats a round edge in another: the two share one axis and their planes meet,
  /// as a pin's shoulder on the rim of a hole. Asks for the offset between the
  /// planes. Scripted: <c>_-AsmInsert 20,30.1,30 20,30,60 0</c>.
  /// </summary>
  public class AsmInsertCommand : MateCommandBase
  {
    public override string EnglishName => "AsmInsert";

    protected override MateType? FixedType => MateType.Insert;
  }
}
