using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using AssemblyMode.Core.Math;

namespace AssemblyMode.Core.Model
{
  /// <summary>How a read of stored model text ended.</summary>
  public enum ModelReadStatus
  {
    /// <summary>The text was read into a model.</summary>
    Ok,

    /// <summary>The text is JSON of a schema this version does not know. Nothing was read.</summary>
    UnknownSchema,

    /// <summary>The text is not JSON, or does not have the shape of a model. Nothing was read.</summary>
    Invalid,
  }

  /// <summary>
  /// The result of reading stored model text. When the status is not Ok there is no
  /// model, and <see cref="Text"/> holds the text exactly as it was given, so the
  /// caller can keep it and write it back untouched.
  /// </summary>
  public sealed class ModelReadResult
  {
    internal ModelReadResult(ModelReadStatus status, AssemblyModel model, string text, string message)
    {
      Status = status;
      Model = model;
      Text = text;
      Message = message;
    }

    public ModelReadStatus Status { get; }

    public AssemblyModel Model { get; }

    public string Text { get; }

    public string Message { get; }

    public bool Ok => Status == ModelReadStatus.Ok;
  }

  /// <summary>
  /// Writes an assembly model as JSON text and reads it back. The text is what the
  /// document stores, and what an undo step keeps of the model. Numbers are written
  /// so that they read back to the same doubles, and the same model always gives the
  /// same text.
  /// </summary>
  public static class ModelJson
  {
    // ---- Writing ----------------------------------------------------------------

    public static string Write(AssemblyModel model)
    {
      if (model == null) throw new ArgumentNullException(nameof(model));

      using (var stream = new MemoryStream())
      {
        using (var writer = new Utf8JsonWriter(stream))
        {
          writer.WriteStartObject();
          writer.WriteNumber("schema", AssemblyModel.CurrentSchema);
          writer.WriteBoolean("modeOn", model.ModeOn);

          writer.WriteStartObject("settings");
          writer.WriteBoolean("autoSolve", model.Settings.AutoSolve);
          writer.WriteString("highlight", Colour(model.Settings.Highlight));
          writer.WriteEndObject();

          writer.WriteStartArray("mates");
          foreach (Mate mate in model.Mates)
            WriteMate(writer, mate);
          writer.WriteEndArray();

          if (model.Exploded == null)
          {
            writer.WriteNull("exploded");
          }
          else
          {
            writer.WriteStartObject("exploded");
            WriteNumber(writer, "factor", model.Exploded.Factor);
            writer.WriteStartArray("poses");
            foreach (CollapsedPose entry in model.Exploded.Poses)
            {
              writer.WriteStartObject();
              writer.WriteString("component", Format(entry.Component));
              WriteQuat(writer, "rotation", entry.Pose.Rotation);
              WriteVec(writer, "translation", entry.Pose.Translation);
              writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
          }

          writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
      }
    }

    static void WriteMate(Utf8JsonWriter writer, Mate mate)
    {
      writer.WriteStartObject();
      writer.WriteString("id", Format(mate.Id));
      writer.WriteString("name", mate.Name);
      writer.WriteString("type", mate.Type.ToString());
      WriteRef(writer, "a", mate.A);
      WriteRef(writer, "b", mate.B);
      WriteNumber(writer, "value", mate.Value);
      writer.WriteString("align", mate.Align.ToString());
      writer.WriteBoolean("suppressed", mate.Suppressed);
      writer.WriteEndObject();
    }

    static void WriteRef(Utf8JsonWriter writer, string name, GeomRef reference)
    {
      writer.WriteStartObject(name);
      writer.WriteString("component", Format(reference.Component));
      writer.WriteStartArray("path");
      foreach (Guid id in reference.Path)
        writer.WriteStringValue(Format(id));
      writer.WriteEndArray();
      writer.WriteString("object", Format(reference.Object));
      writer.WriteString("kind", reference.Kind.ToString());
      writer.WriteNumber("index", reference.Index);

      if (reference.Signature == null)
      {
        writer.WriteNull("signature");
      }
      else
      {
        Entity entity = reference.Signature;
        writer.WriteStartObject("signature");
        writer.WriteString("type", entity.Type.ToString());
        WriteVec(writer, "origin", entity.Origin);
        WriteVec(writer, "direction", entity.Direction);
        WriteNumber(writer, "radius", entity.Radius);
        if (entity.Type == EntityType.Frame)
          WriteQuat(writer, "rotation", entity.Rotation);
        writer.WriteEndObject();
      }
      writer.WriteEndObject();
    }

    static void WriteVec(Utf8JsonWriter writer, string name, Vec3 value)
    {
      writer.WriteStartArray(name);
      writer.WriteNumberValue(Finite(value.X));
      writer.WriteNumberValue(Finite(value.Y));
      writer.WriteNumberValue(Finite(value.Z));
      writer.WriteEndArray();
    }

    static void WriteQuat(Utf8JsonWriter writer, string name, Quat value)
    {
      writer.WriteStartArray(name);
      writer.WriteNumberValue(Finite(value.W));
      writer.WriteNumberValue(Finite(value.X));
      writer.WriteNumberValue(Finite(value.Y));
      writer.WriteNumberValue(Finite(value.Z));
      writer.WriteEndArray();
    }

    static void WriteNumber(Utf8JsonWriter writer, string name, double value)
      => writer.WriteNumber(name, Finite(value));

    /// <summary>JSON has no word for a number that is not finite, so such a value is written as zero.</summary>
    static double Finite(double value) => double.IsNaN(value) || double.IsInfinity(value) ? 0.0 : value;

    static string Format(Guid id) => id.ToString("D");

    /// <summary>A colour in the one form the text uses, or the default when it cannot be read.</summary>
    static string Colour(string text)
    {
      int r, g, b;
      return ModelSettings.TryParseColor(text, out r, out g, out b)
        ? ModelSettings.FormatColor(r, g, b)
        : ModelSettings.DefaultHighlight;
    }

    // ---- Reading ----------------------------------------------------------------

    /// <summary>
    /// Reads model text. Text of another schema is refused as UnknownSchema and text
    /// that is not a model as Invalid; in both cases the result keeps the text.
    /// </summary>
    public static ModelReadResult Read(string text)
    {
      if (string.IsNullOrWhiteSpace(text))
        return new ModelReadResult(ModelReadStatus.Invalid, null, text, "There is no model text to read.");

      JsonDocument document;
      try
      {
        document = JsonDocument.Parse(text);
      }
      catch (JsonException ex)
      {
        return new ModelReadResult(ModelReadStatus.Invalid, null, text, "The stored model is not valid JSON: " + ex.Message);
      }

      using (document)
      {
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
          return new ModelReadResult(ModelReadStatus.Invalid, null, text, "The stored model is not a JSON object.");

        JsonElement schemaElement;
        int schema;
        if (!root.TryGetProperty("schema", out schemaElement)
            || schemaElement.ValueKind != JsonValueKind.Number
            || !schemaElement.TryGetInt32(out schema))
        {
          return new ModelReadResult(ModelReadStatus.UnknownSchema, null, text, "The stored model names no schema.");
        }
        if (schema != AssemblyModel.CurrentSchema)
        {
          return new ModelReadResult(ModelReadStatus.UnknownSchema, null, text,
            "The stored model has schema " + schema.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + "; this version reads schema "
            + AssemblyModel.CurrentSchema.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".");
        }

        try
        {
          return new ModelReadResult(ModelReadStatus.Ok, ReadModel(root), text, null);
        }
        catch (FormatException ex)
        {
          return new ModelReadResult(ModelReadStatus.Invalid, null, text, "The stored model could not be read: " + ex.Message);
        }
      }
    }

    static AssemblyModel ReadModel(JsonElement root)
    {
      var model = new AssemblyModel();

      JsonElement element;
      if (root.TryGetProperty("modeOn", out element))
        model.ModeOn = ReadBool(element, "modeOn");

      if (root.TryGetProperty("settings", out element) && element.ValueKind == JsonValueKind.Object)
      {
        JsonElement value;
        if (element.TryGetProperty("autoSolve", out value))
          model.Settings.AutoSolve = ReadBool(value, "autoSolve");
        if (element.TryGetProperty("highlight", out value) && value.ValueKind == JsonValueKind.String)
        {
          string colour = value.GetString();
          int r, g, b;
          if (ModelSettings.TryParseColor(colour, out r, out g, out b))
            model.Settings.Highlight = ModelSettings.FormatColor(r, g, b);
        }
      }

      if (root.TryGetProperty("mates", out element))
      {
        if (element.ValueKind != JsonValueKind.Array)
          throw new FormatException("mates is not a list.");
        foreach (JsonElement mateElement in element.EnumerateArray())
        {
          Mate mate = ReadMate(mateElement);
          if (model.FindMate(mate.Name) != null)
            throw new FormatException("two mates are named " + mate.Name + ".");
          if (model.FindMate(mate.Id) != null)
            throw new FormatException("two mates share one id.");
          model.AddMate(mate);
        }
      }

      if (root.TryGetProperty("exploded", out element) && element.ValueKind == JsonValueKind.Object)
      {
        double factor = ReadNumber(Required(element, "factor"), "factor");
        var poses = new List<CollapsedPose>();
        JsonElement posesElement;
        if (element.TryGetProperty("poses", out posesElement))
        {
          if (posesElement.ValueKind != JsonValueKind.Array)
            throw new FormatException("exploded poses is not a list.");
          foreach (JsonElement entry in posesElement.EnumerateArray())
          {
            Guid component = ReadGuid(Required(entry, "component"), "component");
            Quat rotation = ReadQuat(Required(entry, "rotation"), "rotation");
            Vec3 translation = ReadVec(Required(entry, "translation"), "translation");
            poses.Add(new CollapsedPose(component, new Pose(rotation, translation)));
          }
        }
        model.Exploded = new ExplodedState(factor, poses);
      }

      return model;
    }

    static Mate ReadMate(JsonElement element)
    {
      if (element.ValueKind != JsonValueKind.Object)
        throw new FormatException("a mate is not an object.");

      Guid id = ReadGuid(Required(element, "id"), "id");
      string name = ReadString(Required(element, "name"), "name");
      if (string.IsNullOrWhiteSpace(name))
        throw new FormatException("a mate has no name.");
      MateType type = ReadEnum<MateType>(Required(element, "type"), "type");
      GeomRef a = ReadRef(Required(element, "a"), "a");
      GeomRef b = ReadRef(Required(element, "b"), "b");

      var mate = new Mate(id, name, type, a, b);
      JsonElement value;
      if (element.TryGetProperty("value", out value))
        mate.Value = ReadNumber(value, "value");
      if (element.TryGetProperty("align", out value))
        mate.Align = ReadEnum<Align>(value, "align");
      if (element.TryGetProperty("suppressed", out value))
        mate.Suppressed = ReadBool(value, "suppressed");
      return mate;
    }

    static GeomRef ReadRef(JsonElement element, string name)
    {
      if (element.ValueKind != JsonValueKind.Object)
        throw new FormatException(name + " is not an object.");

      Guid component = ReadGuid(Required(element, "component"), "component");
      var path = new List<Guid>();
      JsonElement value;
      if (element.TryGetProperty("path", out value))
      {
        if (value.ValueKind != JsonValueKind.Array)
          throw new FormatException("path is not a list.");
        foreach (JsonElement id in value.EnumerateArray())
          path.Add(ReadGuid(id, "path"));
      }
      Guid objectId = element.TryGetProperty("object", out value) ? ReadGuid(value, "object") : Guid.Empty;
      RefKind kind = ReadEnum<RefKind>(Required(element, "kind"), "kind");
      int index = 0;
      if (element.TryGetProperty("index", out value))
      {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out index))
          throw new FormatException("index is not a whole number.");
      }

      Entity signature = null;
      if (element.TryGetProperty("signature", out value) && value.ValueKind == JsonValueKind.Object)
        signature = ReadEntity(value);

      return new GeomRef(component, path, objectId, kind, index, signature);
    }

    static Entity ReadEntity(JsonElement element)
    {
      EntityType type = ReadEnum<EntityType>(Required(element, "type"), "type");
      Vec3 origin = ReadVec(Required(element, "origin"), "origin");
      JsonElement value;
      Vec3 direction = element.TryGetProperty("direction", out value) ? ReadVec(value, "direction") : Vec3.Zero;
      double radius = element.TryGetProperty("radius", out value) ? ReadNumber(value, "radius") : 0.0;

      Quat rotation = element.TryGetProperty("rotation", out value) ? ReadQuat(value, "rotation") : Quat.Identity;
      return Entity.Restore(type, origin, direction, radius, rotation);
    }

    // ---- Small readers ----------------------------------------------------------

    static JsonElement Required(JsonElement parent, string name)
    {
      JsonElement value;
      if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(name, out value))
        throw new FormatException(name + " is missing.");
      return value;
    }

    static bool ReadBool(JsonElement element, string name)
    {
      if (element.ValueKind == JsonValueKind.True) return true;
      if (element.ValueKind == JsonValueKind.False) return false;
      throw new FormatException(name + " is not true or false.");
    }

    static double ReadNumber(JsonElement element, string name)
    {
      double value;
      if (element.ValueKind != JsonValueKind.Number || !element.TryGetDouble(out value)
          || double.IsNaN(value) || double.IsInfinity(value))
        throw new FormatException(name + " is not a number.");
      return value;
    }

    static string ReadString(JsonElement element, string name)
    {
      if (element.ValueKind != JsonValueKind.String)
        throw new FormatException(name + " is not text.");
      return element.GetString();
    }

    static Guid ReadGuid(JsonElement element, string name)
    {
      Guid id;
      if (element.ValueKind != JsonValueKind.String || !Guid.TryParse(element.GetString(), out id))
        throw new FormatException(name + " is not an id.");
      return id;
    }

    static T ReadEnum<T>(JsonElement element, string name) where T : struct
    {
      T value;
      string text = element.ValueKind == JsonValueKind.String ? element.GetString() : null;
      // A number in quotes would parse as an enum value, so only names are taken.
      if (string.IsNullOrEmpty(text) || char.IsDigit(text[0]) || text[0] == '-' || text[0] == '+'
          || !Enum.TryParse(text, true, out value) || !Enum.IsDefined(typeof(T), value))
        throw new FormatException(name + " has the unknown value " + (text ?? "(none)") + ".");
      return value;
    }

    static Vec3 ReadVec(JsonElement element, string name)
    {
      if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() != 3)
        throw new FormatException(name + " is not three numbers.");
      return new Vec3(ReadNumber(element[0], name), ReadNumber(element[1], name), ReadNumber(element[2], name));
    }

    static Quat ReadQuat(JsonElement element, string name)
    {
      if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() != 4)
        throw new FormatException(name + " is not four numbers.");
      return new Quat(ReadNumber(element[0], name), ReadNumber(element[1], name),
                      ReadNumber(element[2], name), ReadNumber(element[3], name));
    }
  }
}
