using System;
using System.Collections.Generic;
using System.Text.Json;
using AssemblyMode.Core.Math;
using AssemblyMode.Core.Tools;
using Xunit;

namespace AssemblyMode.Core.Tests
{
  public class ExplodePlannerTests
  {
    static readonly Guid Base = Guid.NewGuid();
    static readonly Guid Block = Guid.NewGuid();
    static readonly Guid Pin = Guid.NewGuid();

    // The demo assembly: the Base box, the Block seated on it and a pin through both.
    static List<ExplodeBox> Demo(bool groundBase)
    {
      return new List<ExplodeBox>
      {
        new ExplodeBox(Base, new Vec3(0, 0, 0), new Vec3(80, 50, 10), groundBase),
        new ExplodeBox(Block, new Vec3(5, 10, 10), new Vec3(35, 40, 30), false),
        new ExplodeBox(Pin, new Vec3(12, 17, 0), new Vec3(28, 33, 34), false),
      };
    }

    [Fact]
    public void TheCenterIsTheGroundedComponentsBoxCenter()
    {
      Vec3 center;
      Assert.True(ExplodePlanner.TryAssemblyCenter(Demo(true), out center));
      TestHelp.Near(new Vec3(40, 25, 5), center, 1e-12);
    }

    [Fact]
    public void AFactorOfTwoMovesTheBlockByItsDistanceFromTheCenter()
    {
      Dictionary<Guid, Vec3> plan = ExplodePlanner.Plan(Demo(true), 2.0);
      TestHelp.Near(new Vec3(-20, 0, 15), plan[Block], 1e-12);
      // The pin's box center is (20, 25, 17).
      TestHelp.Near(new Vec3(-20, 0, 12), plan[Pin], 1e-12);
    }

    [Fact]
    public void AGroundedComponentIsNotInThePlan()
    {
      Dictionary<Guid, Vec3> plan = ExplodePlanner.Plan(Demo(true), 2.0);
      Assert.False(plan.ContainsKey(Base));
      Assert.Equal(2, plan.Count);
    }

    [Fact]
    public void TheOffsetGrowsWithTheFactor()
    {
      Dictionary<Guid, Vec3> plan = ExplodePlanner.Plan(Demo(true), 3.5);
      TestHelp.Near(new Vec3(-20, 0, 15) * 2.5, plan[Block], 1e-12);
      Dictionary<Guid, Vec3> still = ExplodePlanner.Plan(Demo(true), 1.0);
      TestHelp.Near(Vec3.Zero, still[Block], 0.0);
    }

    [Fact]
    public void WithNothingGroundedTheCenterIsTheBoxRoundEverything()
    {
      List<ExplodeBox> boxes = Demo(false);
      Vec3 center;
      Assert.True(ExplodePlanner.TryAssemblyCenter(boxes, out center));
      // The box round all three runs from (0, 0, 0) to (80, 50, 34).
      TestHelp.Near(new Vec3(40, 25, 17), center, 1e-12);

      Dictionary<Guid, Vec3> plan = ExplodePlanner.Plan(boxes, 2.0);
      Assert.Equal(3, plan.Count);
      TestHelp.Near(new Vec3(0, 0, -12), plan[Base], 1e-12);
      TestHelp.Near(new Vec3(-20, 0, 3), plan[Block], 1e-12);
    }

    [Fact]
    public void NoComponentsNoPlan()
    {
      Vec3 center;
      Assert.False(ExplodePlanner.TryAssemblyCenter(new List<ExplodeBox>(), out center));
      Assert.False(ExplodePlanner.TryAssemblyCenter(null, out center));
      Assert.Empty(ExplodePlanner.Plan(new List<ExplodeBox>(), 2.0));
    }

    [Fact]
    public void TheDefaultFactorIsTwo()
    {
      Assert.Equal(2.0, ExplodePlanner.DefaultFactor);
    }
  }

  public class BomBuilderTests
  {
    // Five components of three blocks, the pins not next to each other.
    static List<BomPart> Five()
    {
      return new List<BomPart>
      {
        new BomPart("b-1", "Base", "Mounting plate"),
        new BomPart("p-1", "Pin", null, "pin.3dm"),
        new BomPart("k-1", "Block"),
        new BomPart("p-1", "Pin", null, "pin.3dm"),
        new BomPart("p-1", "Pin", null, "pin.3dm"),
      };
    }

    [Fact]
    public void ComponentsAreGroupedAndCounted()
    {
      List<BomLine> lines = BomBuilder.Build(Five());
      Assert.Equal(3, lines.Count);
      Assert.Equal(new[] { 1, 3, 1 }, new[] { lines[0].Quantity, lines[1].Quantity, lines[2].Quantity });
      Assert.Equal(5, BomBuilder.Total(lines));
    }

    [Fact]
    public void LinesKeepTheOrderPartsFirstAppearIn()
    {
      List<BomLine> lines = BomBuilder.Build(Five());
      Assert.Equal(new[] { "Base", "Pin", "Block" }, new[] { lines[0].Part, lines[1].Part, lines[2].Part });
      Assert.Equal(new[] { 1, 2, 3 }, new[] { lines[0].Item, lines[1].Item, lines[2].Item });
    }

    [Fact]
    public void ALineCarriesThePartsDescriptionAndSource()
    {
      List<BomLine> lines = BomBuilder.Build(Five());
      Assert.Equal("Mounting plate", lines[0].Description);
      Assert.Equal(string.Empty, lines[0].Source);
      Assert.Equal("pin.3dm", lines[1].Source);
      Assert.Equal(string.Empty, lines[2].Description);
    }

    [Fact]
    public void TwoBlocksOfOneNameAreTwoParts()
    {
      var parts = new List<BomPart> { new BomPart("a", "Bracket"), new BomPart("b", "Bracket"), new BomPart("a", "Bracket") };
      List<BomLine> lines = BomBuilder.Build(parts);
      Assert.Equal(2, lines.Count);
      Assert.Equal(2, lines[0].Quantity);
      Assert.Equal(1, lines[1].Quantity);
    }

    [Fact]
    public void NothingGivesNoLines()
    {
      Assert.Empty(BomBuilder.Build(null));
      Assert.Empty(BomBuilder.Build(new List<BomPart>()));
      Assert.Equal(new[] { "Item  Part  Quantity" }, BomBuilder.TableLines(new List<BomLine>()).ToArray());
    }

    [Fact]
    public void TheTableLinesUpItsColumns()
    {
      var parts = new List<BomPart> { new BomPart("b", "Base"), new BomPart("k", "Block"), new BomPart("p", "Pin"), new BomPart("p", "Pin") };
      List<string> table = BomBuilder.TableLines(BomBuilder.Build(parts));
      Assert.Equal(new[]
      {
        "Item  Part   Quantity",
        "   1  Base          1",
        "   2  Block         1",
        "   3  Pin           2",
      }, table.ToArray());
    }

    [Fact]
    public void TheTableShowsAColumnThatAnyPartFills()
    {
      List<string> table = BomBuilder.TableLines(BomBuilder.Build(Five()));
      Assert.Equal("Item  Part   Quantity  Description     Source", table[0]);
      Assert.Equal("   1  Base          1  Mounting plate", table[1]);
      Assert.Equal("   2  Pin           3                  pin.3dm", table[2]);
    }

    [Fact]
    public void TheTabbedTextHasAHeadingAndOneLineAPart()
    {
      string text = BomBuilder.ToTabbed(BomBuilder.Build(Five()));
      string[] lines = text.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
      Assert.Equal(4, lines.Length);
      Assert.Equal("Item\tPart\tQuantity\tDescription\tSource", lines[0]);
      Assert.Equal("2\tPin\t3\t\tpin.3dm", lines[2]);
    }

    [Fact]
    public void TheCsvHasAHeadingAndOneLineAPart()
    {
      string text = BomBuilder.ToCsv(BomBuilder.Build(Five()));
      string[] lines = text.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
      Assert.Equal(4, lines.Length);
      Assert.Equal("Item,Part,Quantity,Description,Source", lines[0]);
      Assert.Equal("1,Base,1,Mounting plate,", lines[1]);
      Assert.EndsWith("\r\n", text);
    }

    [Fact]
    public void ThePartNameIsQuotedInTheCsvWhenItHoldsAComma()
    {
      var parts = new List<BomPart> { new BomPart("s", "Screw, M6 \"long\"") };
      string text = BomBuilder.ToCsv(BomBuilder.Build(parts));
      Assert.Contains("1,\"Screw, M6 \"\"long\"\"\",1,,", text);
    }

    [Fact]
    public void TheJsonListsTheLines()
    {
      using (JsonDocument document = JsonDocument.Parse(BomBuilder.ToJson(BomBuilder.Build(Five()))))
      {
        JsonElement root = document.RootElement;
        Assert.Equal(5, root.GetProperty("total").GetInt32());
        JsonElement lines = root.GetProperty("lines");
        Assert.Equal(3, lines.GetArrayLength());
        Assert.Equal("Pin", lines[1].GetProperty("part").GetString());
        Assert.Equal(3, lines[1].GetProperty("quantity").GetInt32());
        Assert.Equal("pin.3dm", lines[1].GetProperty("source").GetString());
      }
    }
  }

  public class CsvTests
  {
    [Theory]
    [InlineData("Base", "Base")]
    [InlineData("", "")]
    [InlineData(null, "")]
    [InlineData("12.5", "12.5")]
    [InlineData("two words", "two words")]
    public void APlainFieldIsLeftAsItIs(string value, string expected)
    {
      Assert.Equal(expected, Csv.Field(value));
    }

    [Theory]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
    [InlineData("\"", "\"\"\"\"")]
    [InlineData("two\nlines", "\"two\nlines\"")]
    [InlineData("two\r\nlines", "\"two\r\nlines\"")]
    [InlineData(" padded", "\" padded\"")]
    [InlineData("padded ", "\"padded \"")]
    public void AFieldWithACommaAQuoteOrALineBreakIsQuoted(string value, string expected)
    {
      Assert.Equal(expected, Csv.Field(value));
    }

    [Fact]
    public void ALineJoinsItsFieldsWithCommas()
    {
      Assert.Equal("1,\"Screw, M6\",4", Csv.Line(new[] { "1", "Screw, M6", "4" }));
      Assert.Equal(string.Empty, Csv.Line(new string[0]));
      Assert.Equal(",", Csv.Line(new[] { "", "" }));
    }

    [Fact]
    public void ADocumentEndsEveryLineTheSameWay()
    {
      string text = Csv.Document(new[] { new[] { "a", "b" }, new[] { "c", "d" } });
      Assert.Equal("a,b\r\nc,d\r\n", text);
      Assert.Equal(string.Empty, Csv.Document(new string[0][]));
    }
  }
}
