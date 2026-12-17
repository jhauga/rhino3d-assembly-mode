using System;
using System.Globalization;
using System.Linq;
using AssemblyMode.Core.Math;
using AssemblyMode.Core.Model;
using Xunit;

namespace AssemblyMode.Core.Tests
{
  public class ModelJsonTests
  {
    static readonly Guid Base = new Guid("11111111-1111-4111-8111-111111111111");
    static readonly Guid Block = new Guid("22222222-2222-4222-8222-222222222222");
    static readonly Guid Pin = new Guid("33333333-3333-4333-8333-333333333333");
    static readonly Guid Solid = new Guid("44444444-4444-4444-8444-444444444444");
    static readonly Guid Nested = new Guid("55555555-5555-4555-8555-555555555555");

    static Guid MateId(int n) => new Guid("aaaaaaaa-aaaa-4aaa-8aaa-" + n.ToString("x12", CultureInfo.InvariantCulture));

    static GeomRef Face(Guid component, int index, Entity signature)
      => GeomRef.Sub(component, null, Solid, RefKind.Face, index, signature);

    /// <summary>A model that holds one mate of every type, with every kind of reference.</summary>
    static AssemblyModel EveryMateType()
    {
      var model = new AssemblyModel { ModeOn = true };
      model.Settings.AutoSolve = false;
      model.Settings.Highlight = "#3366cc";

      Vec3 skew = new Vec3(1.0, 2.0, 3.0).Normalized();
      Entity top = Entity.Plane(new Vec3(0.0, 0.0, 10.0), Vec3.UnitZ);
      Entity bottom = Entity.Plane(Vec3.Zero, -Vec3.UnitZ);
      Entity hole = Entity.Cylinder(new Vec3(20.0, 25.0, 0.0), Vec3.UnitZ, 5.1);
      Entity bore = Entity.Cylinder(new Vec3(15.0, 15.0, 0.0), Vec3.UnitZ, 5.1);
      Entity rim = Entity.Circle(new Vec3(15.0, 15.0, 20.0), Vec3.UnitZ, 5.1);
      Entity shoulder = Entity.Circle(new Vec3(0.0, 0.0, 30.0), -Vec3.UnitZ, 5.0);
      Entity slanted = Entity.Plane(new Vec3(0.1, 0.2, 0.3), skew);
      Entity edge = Entity.Line(new Vec3(0.0, 0.0, 0.0), skew);
      Entity corner = Entity.Point(new Vec3(30.0, 30.0, 20.0));
      Entity ball = Entity.Sphere(new Vec3(1.5, -2.5, 3.25), 4.0);

      model.AddMate(new Mate(MateId(1), "Coincident1", MateType.Coincident, Face(Base, 5, top), Face(Block, 0, bottom))
      { Align = Align.AntiAligned });
      model.AddMate(new Mate(MateId(2), "Concentric1", MateType.Concentric, Face(Base, 7, hole), Face(Block, 6, bore))
      { Align = Align.Aligned });
      model.AddMate(new Mate(MateId(3), "Distance1", MateType.Distance, Face(Base, 5, top), Face(Block, 0, bottom))
      { Value = 12.5, Align = Align.AntiAligned, Suppressed = true });
      model.AddMate(new Mate(MateId(4), "Angle1", MateType.Angle, Face(Base, 2, slanted),
        GeomRef.Sub(Block, new[] { Nested }, Solid, RefKind.Edge, 3, edge))
      { Value = 30.0 });
      model.AddMate(new Mate(MateId(5), "Parallel1", MateType.Parallel, GeomRef.Frame(Base, RefKind.PlaneYZ), GeomRef.World(RefKind.PlaneYZ))
      { Align = Align.Aligned });
      model.AddMate(new Mate(MateId(6), "Perpendicular1", MateType.Perpendicular, GeomRef.Frame(Block, RefKind.AxisZ), GeomRef.World(RefKind.AxisX)));
      model.AddMate(new Mate(MateId(7), "Tangent1", MateType.Tangent, Face(Base, 5, top), Face(Pin, 1, ball))
      { Align = Align.AntiAligned });
      model.AddMate(new Mate(MateId(8), "Insert1", MateType.Insert,
        GeomRef.Sub(Pin, null, Solid, RefKind.Edge, 4, shoulder),
        GeomRef.Sub(Block, null, Solid, RefKind.Edge, 9, rim))
      { Value = -0.75, Align = Align.AntiAligned });
      model.AddMate(new Mate(MateId(9), "Lock1", MateType.Lock, GeomRef.Body(Base),
        GeomRef.Body(Pin, Entity.Frame(new Vec3(60.0, 25.0, -20.0), Quat.FromAxisAngle(skew, 0.7)))));
      model.AddMate(new Mate(MateId(10), "Coincident2", MateType.Coincident,
        GeomRef.Sub(Block, null, Solid, RefKind.Vertex, 6, corner), GeomRef.World(RefKind.Origin)));

      model.Exploded = new ExplodedState(2.0, new[]
      {
        new CollapsedPose(Block, new Pose(Quat.Identity, new Vec3(5.0, 10.0, 10.0))),
        new CollapsedPose(Pin, new Pose(Quat.FromAxisAngle(skew, 1.1), new Vec3(20.0, 25.0, 0.0))),
      });
      return model;
    }

    [Fact]
    public void AModelWithEveryMateTypeSurvivesWriteAndRead()
    {
      AssemblyModel model = EveryMateType();
      string text = ModelJson.Write(model);

      ModelReadResult result = ModelJson.Read(text);

      Assert.True(result.Ok, result.Message);
      AssemblyModel back = result.Model;

      // Every mate type is there.
      foreach (MateType type in Enum.GetValues(typeof(MateType)).Cast<MateType>())
        Assert.Contains(back.Mates, m => m.Type == type);

      // Every field of every mate is unchanged, to the last bit.
      Assert.Equal(model.Mates.Count, back.Mates.Count);
      for (int i = 0; i < model.Mates.Count; i++)
      {
        Mate expected = model.Mates[i];
        Mate actual = back.Mates[i];
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.Name, actual.Name);
        Assert.Equal(expected.Type, actual.Type);
        Assert.Equal(expected.A, actual.A);
        Assert.Equal(expected.B, actual.B);
        Assert.Equal(expected.Value, actual.Value);
        Assert.Equal(expected.Align, actual.Align);
        Assert.Equal(expected.Suppressed, actual.Suppressed);
      }

      Assert.True(back.ModeOn);
      Assert.False(back.Settings.AutoSolve);
      Assert.Equal("#3366cc", back.Settings.Highlight);

      Assert.NotNull(back.Exploded);
      Assert.Equal(2.0, back.Exploded.Factor);
      Assert.Equal(2, back.Exploded.Poses.Count);
      for (int i = 0; i < 2; i++)
      {
        Assert.Equal(model.Exploded.Poses[i].Component, back.Exploded.Poses[i].Component);
        Assert.Equal(model.Exploded.Poses[i].Pose, back.Exploded.Poses[i].Pose);
      }

      // And writing it again gives the same text.
      Assert.Equal(text, ModelJson.Write(back));
    }

    [Fact]
    public void AnEmptyModelWritesTheKnownText()
    {
      string text = ModelJson.Write(new AssemblyModel());

      Assert.Equal(
        @"{""schema"":1,""modeOn"":false,""settings"":{""autoSolve"":true,""highlight"":""#e8590c""},""mates"":[],""exploded"":null}",
        text);

      ModelReadResult result = ModelJson.Read(text);
      Assert.True(result.Ok);
      Assert.False(result.Model.ModeOn);
      Assert.True(result.Model.Settings.AutoSolve);
      Assert.Empty(result.Model.Mates);
      Assert.Null(result.Model.Exploded);
      Assert.False(result.Model.HasContent);
    }

    [Fact]
    public void TheSameModelAlwaysGivesTheSameText()
    {
      Assert.Equal(ModelJson.Write(EveryMateType()), ModelJson.Write(EveryMateType()));
    }

    [Fact]
    public void TheTextIsTheSameInEveryCulture()
    {
      string expected = ModelJson.Write(EveryMateType());
      CultureInfo before = CultureInfo.CurrentCulture;
      try
      {
        // A culture that writes the decimal separator as a comma.
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        string text = ModelJson.Write(EveryMateType());

        Assert.Equal(expected, text);
        Assert.True(ModelJson.Read(text).Ok);
        Assert.Equal(12.5, ModelJson.Read(text).Model.FindMate("Distance1").Value);
      }
      finally
      {
        CultureInfo.CurrentCulture = before;
      }
    }

    [Fact]
    public void ANumberThatIsNotFiniteIsWrittenAsZero()
    {
      var model = new AssemblyModel();
      model.AddMate(new Mate(MateId(1), "Distance1", MateType.Distance, GeomRef.World(RefKind.PlaneXY), GeomRef.Frame(Block, RefKind.PlaneXY))
      { Value = double.NaN });

      ModelReadResult result = ModelJson.Read(ModelJson.Write(model));

      Assert.True(result.Ok, result.Message);
      Assert.Equal(0.0, result.Model.Mates[0].Value);
    }

    [Theory]
    [InlineData(@"{""schema"":2,""mates"":[]}")]
    [InlineData(@"{""schema"":0}")]
    [InlineData(@"{""schema"":""1""}")]
    [InlineData(@"{""mates"":[]}")]
    public void AnUnknownSchemaIsRefusedAndItsTextKept(string text)
    {
      ModelReadResult result = ModelJson.Read(text);

      Assert.Equal(ModelReadStatus.UnknownSchema, result.Status);
      Assert.False(result.Ok);
      Assert.Null(result.Model);
      Assert.Equal(text, result.Text);
      Assert.False(string.IsNullOrWhiteSpace(result.Message));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[1,2,3]")]
    [InlineData(@"{""schema"":1,""mates"":7}")]
    [InlineData(@"{""schema"":1,""mates"":[{""id"":""x""}]}")]
    [InlineData(@"{""schema"":1,""modeOn"":""yes""}")]
    public void TextThatIsNotAModelIsInvalidAndKept(string text)
    {
      ModelReadResult result = ModelJson.Read(text);

      Assert.Equal(ModelReadStatus.Invalid, result.Status);
      Assert.Null(result.Model);
      Assert.Equal(text, result.Text);
      Assert.False(string.IsNullOrWhiteSpace(result.Message));
    }

    [Fact]
    public void AnUnknownMateTypeIsInvalid()
    {
      string text = ModelJson.Write(EveryMateType()).Replace(@"""type"":""Tangent""", @"""type"":""Hinge""");

      ModelReadResult result = ModelJson.Read(text);

      Assert.Equal(ModelReadStatus.Invalid, result.Status);
      Assert.Contains("Hinge", result.Message);
      Assert.Equal(text, result.Text);
    }

    [Fact]
    public void ANumberInPlaceOfANameIsInvalid()
    {
      string text = ModelJson.Write(EveryMateType()).Replace(@"""type"":""Tangent""", @"""type"":""6""");

      Assert.Equal(ModelReadStatus.Invalid, ModelJson.Read(text).Status);
    }

    [Fact]
    public void TwoMatesWithOneNameAreInvalid()
    {
      string text = ModelJson.Write(EveryMateType()).Replace(@"""name"":""Coincident2""", @"""name"":""coincident1""");

      ModelReadResult result = ModelJson.Read(text);

      Assert.Equal(ModelReadStatus.Invalid, result.Status);
    }

    [Fact]
    public void MissingOptionalFieldsTakeTheirDefaults()
    {
      string text = @"{""schema"":1,""mates"":[{""id"":""aaaaaaaa-aaaa-4aaa-8aaa-000000000001"",""name"":""Parallel1"",""type"":""parallel"","
                  + @"""a"":{""component"":""00000000-0000-0000-0000-000000000000"",""kind"":""PlaneXY""},"
                  + @"""b"":{""component"":""22222222-2222-4222-8222-222222222222"",""kind"":""PlaneXY""}}]}";

      ModelReadResult result = ModelJson.Read(text);

      Assert.True(result.Ok, result.Message);
      Mate mate = result.Model.Mates.Single();
      Assert.Equal(MateType.Parallel, mate.Type);
      Assert.True(mate.A.IsWorld);
      Assert.Equal(Block, mate.B.Component);
      Assert.Equal(0.0, mate.Value);
      Assert.Equal(Align.Aligned, mate.Align);
      Assert.False(mate.Suppressed);
      Assert.Empty(mate.A.Path);
      Assert.Null(mate.A.Signature);
      Assert.True(result.Model.Settings.AutoSolve);
    }

    [Fact]
    public void AStoredDirectionThatIsNotUnitIsBroughtToLengthOne()
    {
      string text = @"{""schema"":1,""mates"":[{""id"":""aaaaaaaa-aaaa-4aaa-8aaa-000000000001"",""name"":""Coincident1"",""type"":""Coincident"","
                  + @"""a"":{""component"":""11111111-1111-4111-8111-111111111111"",""object"":""44444444-4444-4444-8444-444444444444"",""kind"":""Face"",""index"":5,"
                  + @"""signature"":{""type"":""Plane"",""origin"":[0,0,10],""direction"":[0,0,4],""radius"":0}},"
                  + @"""b"":{""component"":""00000000-0000-0000-0000-000000000000"",""kind"":""PlaneXY""}}]}";

      ModelReadResult result = ModelJson.Read(text);

      Assert.True(result.Ok, result.Message);
      Assert.Equal(Vec3.UnitZ, result.Model.Mates[0].A.Signature.Direction);
      Assert.Equal(5, result.Model.Mates[0].A.Index);
    }

    [Fact]
    public void TheHighlightColourIsWrittenInOneForm()
    {
      var model = new AssemblyModel();
      model.Settings.Highlight = "FFAA00";

      string text = ModelJson.Write(model);

      Assert.Contains(@"""highlight"":""#ffaa00""", text);

      model.Settings.Highlight = "orange";
      Assert.Contains(@"""highlight"":""#e8590c""", ModelJson.Write(model));
    }
  }
}
