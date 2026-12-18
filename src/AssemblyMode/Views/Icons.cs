using System;
using System.Collections.Generic;
using System.IO;
using Eto.Drawing;
using Rhino.Runtime;

namespace AssemblyMode.Views
{
  /// <summary>
  /// The panel's pictures: one per toolbar button and one per kind of tree row.
  ///
  /// A toolbar button's picture is read from the plug-in's resources,
  /// Resources/Icons/&lt;Command&gt;-24.png and -48.png, which are exported from
  /// assets/icons/&lt;Command&gt;.svg. A command with no picture there gets a drawn
  /// tile with a short label, so a new command is never left with an empty button.
  /// The tree's pictures are always drawn.
  ///
  /// The pictures share one grid and two colours. An icon is drawn on a 24 unit
  /// square with strokes 2 units wide, round ends and corners of radius 2, in a
  /// slate for the shapes and one warm accent for what the command acts on. The
  /// files are used on a light and on a dark panel alike, so their slate is a middle
  /// tone that keeps 3 to 1 contrast on both. What is drawn here instead takes a
  /// dark slate on a light panel and a light slate on a dark one.
  ///
  /// To export an icon after changing its SVG:
  ///   rsvg-convert -w 24 -h 24 assets/icons/AsmSolve.svg -o src/AssemblyMode/Resources/Icons/AsmSolve-24.png
  ///   rsvg-convert -w 48 -h 48 assets/icons/AsmSolve.svg -o src/AssemblyMode/Resources/Icons/AsmSolve-48.png
  /// </summary>
  internal static class Icons
  {
    public const int CommandSize = 24;
    public const int RowSize = 16;

    const string ResourcePrefix = "AssemblyMode.Resources.Icons.";

    /// <summary>The panel backgrounds the colours are checked against.</summary>
    public static readonly Color LightPanel = Color.FromArgb(0xf0, 0xf0, 0xf0);
    public static readonly Color DarkPanel = Color.FromArgb(0x2b, 0x2b, 0x2b);

    static readonly Dictionary<string, Image> Cache = new Dictionary<string, Image>(StringComparer.Ordinal);

    /// <summary>True when Rhino runs in dark mode.</summary>
    public static bool DarkMode
    {
      get
      {
        try
        {
          return HostUtils.RunningInDarkMode;
        }
        catch (Exception)
        {
          return false;
        }
      }
    }

    /// <summary>The colour of shapes and letters: dark slate on a light panel, light slate on a dark one.</summary>
    public static Color Stroke(bool dark)
      => dark ? Color.FromArgb(0xa9, 0xc1, 0xdc) : Color.FromArgb(0x21, 0x3a, 0x57);

    /// <summary>The one warm colour, for what a mate joins. It holds on both backgrounds.</summary>
    public static Color Accent(bool dark) => Color.FromArgb(0xe8, 0x59, 0x0c);

    /// <summary>The slate of the icon files: a middle tone that holds on a light and on a dark panel.</summary>
    public static readonly Color FileStroke = Color.FromArgb(0x5b, 0x7d, 0xa3);

    /// <summary>True when the plug-in carries a picture file for the command.</summary>
    public static bool HasFile(string command)
    {
      using (Stream stream = typeof(Icons).Assembly.GetManifestResourceStream(ResourcePrefix + command + "-24.png"))
        return stream != null;
    }

    /// <summary>The picture of a toolbar button, or null when it could not be made.</summary>
    public static Image Command(string command, string label, bool dark)
    {
      string key = "command:" + command + (dark ? ":dark" : ":light");
      Image image;
      if (Cache.TryGetValue(key, out image))
        return image;

      image = FromResources(command) ?? Drawn(CommandSize, scale => Tile(label, dark, scale));
      Cache[key] = image;
      return image;
    }

    /// <summary>The picture of a tree row: component, grounded or mate. Null when it could not be made.</summary>
    public static Image Row(string kind, bool dark)
    {
      string key = "row:" + kind + (dark ? ":dark" : ":light");
      Image image;
      if (Cache.TryGetValue(key, out image))
        return image;

      image = Drawn(RowSize, scale => RowGlyph(kind, dark, scale));
      Cache[key] = image;
      return image;
    }

    /// <summary>A picture that cannot be drawn must not take the panel down with it.</summary>
    static Image Drawn(int size, Func<int, Bitmap> draw)
    {
      try
      {
        return Scaled(size, draw);
      }
      catch (Exception)
      {
        return null;
      }
    }

    // ---- Contrast -----------------------------------------------------------------

    /// <summary>The contrast between two colours as WCAG counts it, from 1 to 21.</summary>
    public static double Contrast(Color a, Color b)
    {
      double first = Luminance(a);
      double second = Luminance(b);
      double high = System.Math.Max(first, second);
      double low = System.Math.Min(first, second);
      return (high + 0.05) / (low + 0.05);
    }

    static double Luminance(Color colour)
      => 0.2126 * Linear(colour.R) + 0.7152 * Linear(colour.G) + 0.0722 * Linear(colour.B);

    static double Linear(double channel)
      => channel <= 0.03928 ? channel / 12.92 : System.Math.Pow((channel + 0.055) / 1.055, 2.4);

    public static string Hex(Color colour)
      => "#" + colour.Rb.ToString("x2") + colour.Gb.ToString("x2") + colour.Bb.ToString("x2");

    // ---- Reading and drawing ------------------------------------------------------

    static Image FromResources(string command)
    {
      try
      {
        var frames = new List<IconFrame>();
        AddFrame(frames, 1f, command + "-24.png");
        AddFrame(frames, 2f, command + "-48.png");
        return frames.Count == 0 ? null : new Icon(frames).WithSize(CommandSize, CommandSize);
      }
      catch (Exception)
      {
        return null;
      }
    }

    static void AddFrame(List<IconFrame> frames, float scale, string file)
    {
      using (Stream stream = typeof(Icons).Assembly.GetManifestResourceStream(ResourcePrefix + file))
      {
        if (stream == null)
          return;
        // The picture may be read only when it is first drawn, so it gets bytes of
        // its own that outlive the resource stream.
        var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        bytes.Position = 0;
        frames.Add(new IconFrame(scale, new Bitmap(bytes)));
      }
    }

    /// <summary>One picture drawn twice, so it stays sharp on a display scaled up to 200%.</summary>
    static Image Scaled(int size, Func<int, Bitmap> draw)
    {
      var frames = new[] { new IconFrame(1f, draw(1)), new IconFrame(2f, draw(2)) };
      return new Icon(frames).WithSize(size, size);
    }

    /// <summary>The stand-in for a command with no picture: a rounded tile with a short label.</summary>
    static Bitmap Tile(string label, bool dark, int scale)
    {
      int size = CommandSize * scale;
      var bitmap = new Bitmap(size, size, PixelFormat.Format32bppRgba);
      using (var graphics = new Graphics(bitmap))
      {
        graphics.AntiAlias = true;
        Color stroke = Stroke(dark);
        using (var pen = new Pen(stroke, 1.5f * scale))
        using (IGraphicsPath outline = GraphicsPath.GetRoundRect(
                 new RectangleF(1.5f * scale, 1.5f * scale, size - 3f * scale, size - 3f * scale), 4f * scale))
        {
          graphics.DrawPath(pen, outline);
        }

        // Eto hands out one shared font per family, size and style, so it is not disposed here.
        string text = string.IsNullOrEmpty(label) ? "?" : label;
        Font font = Fonts.Sans(7f * scale, FontStyle.Bold);
        SizeF measured = graphics.MeasureString(font, text);
        graphics.DrawText(font, stroke, (size - measured.Width) / 2f, (size - measured.Height) / 2f - 1.5f * scale, text);

        using (var accent = new Pen(Accent(dark), 2f * scale))
          graphics.DrawLine(accent, 7f * scale, 18.5f * scale, 17f * scale, 18.5f * scale);
      }
      return bitmap;
    }

    static Bitmap RowGlyph(string kind, bool dark, int scale)
    {
      int size = RowSize * scale;
      var bitmap = new Bitmap(size, size, PixelFormat.Format32bppRgba);
      using (var graphics = new Graphics(bitmap))
      {
        graphics.AntiAlias = true;
        Color stroke = Stroke(dark);
        Color accent = Accent(dark);
        float s = scale;

        if (kind == "mate")
        {
          // Two solids, and the warm line where they meet.
          using (IGraphicsPath left = GraphicsPath.GetRoundRect(new RectangleF(1.5f * s, 4.5f * s, 5.5f * s, 7f * s), 1f * s))
            graphics.FillPath(stroke, left);
          using (var pen = new Pen(stroke, 1.5f * s))
          using (IGraphicsPath right = GraphicsPath.GetRoundRect(new RectangleF(9.25f * s, 5.25f * s, 5f * s, 5.5f * s), 1f * s))
            graphics.DrawPath(pen, right);
          using (var pen = new Pen(accent, 2f * s))
            graphics.DrawLine(pen, 8f * s, 2.5f * s, 8f * s, 13.5f * s);
        }
        else
        {
          bool grounded = kind == "grounded";
          float top = grounded ? 1.5f : 3f;
          using (IGraphicsPath solid = GraphicsPath.GetRoundRect(new RectangleF(3f * s, top * s, 10f * s, 10f * s), 2f * s))
            graphics.FillPath(stroke, solid);
          if (grounded)
          {
            // The ground it stands on.
            using (var pen = new Pen(accent, 2f * s))
              graphics.DrawLine(pen, 1.5f * s, 14f * s, 14.5f * s, 14f * s);
          }
        }
      }
      return bitmap;
    }
  }
}
