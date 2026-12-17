using System;
using System.Collections.Generic;
using System.Linq;
using AssemblyMode.Core.Math;
using AssemblyMode.Core.Model;
using Xunit;

namespace AssemblyMode.Core.Tests
{
  public class MateNamesTests
  {
    [Fact]
    public void TheFirstNameOfATypeEndsInOne()
    {
      Assert.Equal("Coincident1", MateNames.Next(MateType.Coincident, new string[0]));
      Assert.Equal("Distance1", MateNames.Next(MateType.Distance, null));
    }

    [Fact]
    public void NamesCountUpPerType()
    {
      var names = new List<string>();
      foreach (MateType type in new[] { MateType.Coincident, MateType.Coincident, MateType.Distance, MateType.Coincident, MateType.Distance })
        names.Add(MateNames.Next(type, names));

      Assert.Equal(new[] { "Coincident1", "Coincident2", "Distance1", "Coincident3", "Distance2" }, names);
      Assert.Equal(names.Count, names.Distinct(MateNames.Comparer).Count());
    }

    [Fact]
    public void TheNextNumberIsOneMoreThanTheHighestInUse()
    {
      Assert.Equal("Coincident6", MateNames.Next(MateType.Coincident, new[] { "Coincident1", "Coincident5" }));
      // A name that was freed below the highest is not taken again.
      Assert.Equal("Coincident3", MateNames.Next(MateType.Coincident, new[] { "Coincident2" }));
    }

    [Fact]
    public void OnlyNamesOfTheSameTypeCount()
    {
      string[] names = { "Distance1", "Distance2", "Concentric9", "Coincident", "Coincident2b", "My mate", "coincident4" };

      // Case is ignored, and a name that is not the type's word plus a number is skipped.
      Assert.Equal("Coincident5", MateNames.Next(MateType.Coincident, names));
      Assert.Equal("Distance3", MateNames.Next(MateType.Distance, names));
      Assert.Equal("Concentric10", MateNames.Next(MateType.Concentric, names));
      Assert.Equal("Lock1", MateNames.Next(MateType.Lock, names));
    }

    [Fact]
    public void EveryTypeHasAName()
    {
      foreach (MateType type in Enum.GetValues(typeof(MateType)).Cast<MateType>())
        Assert.Equal(type + "1", MateNames.Next(type, null));
    }

    [Fact]
    public void FreeAndValidNames()
    {
      string[] names = { "Coincident1", "Distance1" };

      Assert.True(MateNames.IsFree("Coincident2", names));
      Assert.False(MateNames.IsFree("coincident1", names));
      Assert.False(MateNames.IsFree("  ", names));
      Assert.True(MateNames.IsFree("Anything", null));

      Assert.True(MateNames.IsValid("Coincident1"));
      Assert.True(MateNames.IsValid("Pin to hole_2.a-b"));
      Assert.False(MateNames.IsValid(""));
      Assert.False(MateNames.IsValid(" padded "));
      Assert.False(MateNames.IsValid("quote\"inside"));
      Assert.False(MateNames.IsValid("a=b"));
    }
  }

  public class AssemblyModelTests
  {
    static readonly Guid Base = new Guid("11111111-1111-4111-8111-111111111111");
    static readonly Guid Block = new Guid("22222222-2222-4222-8222-222222222222");
    static readonly Guid Pin = new Guid("33333333-3333-4333-8333-333333333333");

    static Mate NewMate(AssemblyModel model, MateType type, Guid a, Guid b)
      => new Mate(Guid.NewGuid(), model.NextMateName(type), type,
                  GeomRef.Frame(a, RefKind.PlaneXY), GeomRef.Frame(b, RefKind.PlaneXY));

    [Fact]
    public void ANewModelHasNothingToSave()
    {
      var model = new AssemblyModel();

      Assert.False(model.ModeOn);
      Assert.True(model.Settings.AutoSolve);
      Assert.Equal(ModelSettings.DefaultHighlight, model.Settings.Highlight);
      Assert.Empty(model.Mates);
      Assert.False(model.IsExploded);
      Assert.False(model.HasContent);
    }

    [Fact]
    public void AnythingSetGivesTheModelContent()
    {
      Assert.True(new AssemblyModel { ModeOn = true }.HasContent);

      var withSetting = new AssemblyModel();
      withSetting.Settings.AutoSolve = false;
      Assert.True(withSetting.HasContent);

      var exploded = new AssemblyModel { Exploded = new ExplodedState(2.0, null) };
      Assert.True(exploded.IsExploded);
      Assert.True(exploded.HasContent);

      var withMate = new AssemblyModel();
      withMate.AddMate(NewMate(withMate, MateType.Coincident, Base, Block));
      Assert.True(withMate.HasContent);
    }

    [Fact]
    public void MatesAreNamedUniquelyAndCountUpPerType()
    {
      var model = new AssemblyModel();
      model.AddMate(NewMate(model, MateType.Coincident, Base, Block));
      model.AddMate(NewMate(model, MateType.Coincident, Base, Pin));
      model.AddMate(NewMate(model, MateType.Distance, Block, Pin));

      Assert.Equal(new[] { "Coincident1", "Coincident2", "Distance1" }, model.Mates.Select(m => m.Name).ToArray());
      Assert.Equal("Coincident3", model.NextMateName(MateType.Coincident));
      Assert.Equal("Distance2", model.NextMateName(MateType.Distance));
      Assert.Equal("Insert1", model.NextMateName(MateType.Insert));
    }

    [Fact]
    public void ANameOrAnIdInUseIsRefused()
    {
      var model = new AssemblyModel();
      Mate first = NewMate(model, MateType.Coincident, Base, Block);
      model.AddMate(first);

      var sameName = new Mate(Guid.NewGuid(), "COINCIDENT1", MateType.Coincident, first.A, first.B);
      var sameId = new Mate(first.Id, "Other", MateType.Coincident, first.A, first.B);

      Assert.Throws<ArgumentException>(() => model.AddMate(sameName));
      Assert.Throws<ArgumentException>(() => model.AddMate(sameId));
      Assert.Throws<ArgumentNullException>(() => model.AddMate(null));
      Assert.Single(model.Mates);
    }

    [Fact]
    public void MatesAreFoundByNameWithoutRegardToCase()
    {
      var model = new AssemblyModel();
      Mate mate = NewMate(model, MateType.Concentric, Base, Block);
      model.AddMate(mate);

      Assert.Same(mate, model.FindMate("concentric1"));
      Assert.Same(mate, model.FindMate("  Concentric1 "));
      Assert.Same(mate, model.FindMate(mate.Id));
      Assert.Null(model.FindMate("Concentric2"));
      Assert.Null(model.FindMate(""));
      Assert.Null(model.FindMate(Guid.NewGuid()));
    }

    [Fact]
    public void MatesOfAComponentAndRemoval()
    {
      var model = new AssemblyModel();
      model.AddMate(NewMate(model, MateType.Coincident, Base, Block));
      model.AddMate(NewMate(model, MateType.Concentric, Base, Block));
      model.AddMate(NewMate(model, MateType.Insert, Block, Pin));
      model.AddMate(NewMate(model, MateType.Distance, Base, Pin));

      Assert.Equal(new[] { "Coincident1", "Concentric1", "Insert1" }, model.MatesOf(Block).Select(m => m.Name).ToArray());
      Assert.Equal(2, model.MatesOf(Pin).Count);

      Assert.True(model.RemoveMate("concentric1"));
      Assert.False(model.RemoveMate("Concentric1"));
      Assert.Equal(3, model.Mates.Count);

      Assert.Equal(2, model.RemoveMatesOf(Block));
      Assert.Equal(new[] { "Distance1" }, model.Mates.Select(m => m.Name).ToArray());
    }

    [Fact]
    public void AMateKnowsItsComponentsAndWhetherItTakesAValue()
    {
      var model = new AssemblyModel();
      Mate distance = NewMate(model, MateType.Distance, Base, Block);
      var toWorld = new Mate(Guid.NewGuid(), "Coincident1", MateType.Coincident,
                             GeomRef.World(RefKind.PlaneXY), GeomRef.Frame(Pin, RefKind.PlaneXY));

      Assert.True(distance.Involves(Base));
      Assert.True(distance.Involves(Block));
      Assert.False(distance.Involves(Pin));
      Assert.True(toWorld.A.IsWorld);
      Assert.False(toWorld.B.IsWorld);
      Assert.True(distance.HasValue);
      Assert.False(toWorld.HasValue);
      Assert.Throws<ArgumentException>(() => new Mate(Guid.NewGuid(), " ", MateType.Lock, toWorld.A, toWorld.B));
    }

    [Fact]
    public void ACloneSharesNothingWithTheModel()
    {
      var model = new AssemblyModel { ModeOn = true };
      model.AddMate(NewMate(model, MateType.Distance, Base, Block));
      model.Mates[0].Value = 5.0;
      model.Exploded = new ExplodedState(2.0, new[] { new CollapsedPose(Block, Pose.FromTranslation(new Vec3(5.0, 10.0, 10.0))) });

      AssemblyModel copy = model.Clone();
      copy.Mates[0].Value = 12.5;
      copy.Mates[0].Suppressed = true;
      copy.Settings.AutoSolve = false;
      copy.Exploded.Poses.Clear();
      copy.RemoveMate("Distance1");

      Assert.Equal(5.0, model.Mates[0].Value);
      Assert.False(model.Mates[0].Suppressed);
      Assert.True(model.Settings.AutoSolve);
      Assert.Single(model.Exploded.Poses);
      Assert.Single(model.Mates);
      Assert.Equal(ModelJson.Write(model), ModelJson.Write(model.Clone()));
    }

    [Fact]
    public void TheExplodedStateFindsAComponentsPose()
    {
      var state = new ExplodedState(2.0, new[] { new CollapsedPose(Block, Pose.FromTranslation(new Vec3(5.0, 10.0, 10.0))) });
      Pose pose;

      Assert.True(state.TryGetPose(Block, out pose));
      Assert.Equal(new Vec3(5.0, 10.0, 10.0), pose.Translation);
      Assert.False(state.TryGetPose(Pin, out pose));
    }

    [Fact]
    public void ReferencesCompareByValue()
    {
      Guid solid = Guid.NewGuid();
      Guid nested = Guid.NewGuid();
      Entity plane = Entity.Plane(new Vec3(0.0, 0.0, 10.0), Vec3.UnitZ);
      GeomRef a = GeomRef.Sub(Base, new[] { nested }, solid, RefKind.Face, 5, plane);
      GeomRef same = GeomRef.Sub(Base, new[] { nested }, solid, RefKind.Face, 5, Entity.Plane(new Vec3(0.0, 0.0, 10.0), Vec3.UnitZ));

      Assert.Equal(a, same);
      Assert.Equal(a.GetHashCode(), same.GetHashCode());
      Assert.NotEqual(a, GeomRef.Sub(Base, null, solid, RefKind.Face, 5, plane));
      Assert.NotEqual(a, a.Rebound(6, plane));
      Assert.Equal(6, a.Rebound(6, plane).Index);
      Assert.Equal(nested, a.Rebound(6, plane).Path.Single());
      Assert.Null(a.WithSignature(null).Signature);
      Assert.Throws<ArgumentException>(() => GeomRef.Sub(Base, null, solid, RefKind.Origin, 0, null));
      Assert.Throws<ArgumentException>(() => GeomRef.Frame(Base, RefKind.Face));
      Assert.Throws<ArgumentException>(() => GeomRef.World(RefKind.Edge));
      Assert.Throws<ArgumentException>(() => GeomRef.Body(Base, plane));
    }

    [Fact]
    public void ColoursAreReadAndWrittenAsHex()
    {
      int r, g, b;

      Assert.True(ModelSettings.TryParseColor("#e8590c", out r, out g, out b));
      Assert.Equal(new[] { 232, 89, 12 }, new[] { r, g, b });
      Assert.True(ModelSettings.TryParseColor("FFAA00", out r, out g, out b));
      Assert.Equal(new[] { 255, 170, 0 }, new[] { r, g, b });
      Assert.False(ModelSettings.TryParseColor("orange", out r, out g, out b));
      Assert.False(ModelSettings.TryParseColor("#fff", out r, out g, out b));
      Assert.False(ModelSettings.TryParseColor(null, out r, out g, out b));
      Assert.Equal("#e8590c", ModelSettings.FormatColor(232, 89, 12));
      Assert.Equal("#ff0000", ModelSettings.FormatColor(300, -5, 0));
    }
  }
}
