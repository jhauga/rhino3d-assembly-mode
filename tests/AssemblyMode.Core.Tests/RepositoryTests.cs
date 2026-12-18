using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace AssemblyMode.Core.Tests
{
  /// <summary>
  /// Checks that read the repository's files, not its code: every command is
  /// documented, every toolbar button has its pictures, every page a page links to is
  /// there, and the written pages hold only plain characters. They need no Rhino.
  /// </summary>
  public class RepositoryTests
  {
    static readonly string Root = FindRoot();

    static string FindRoot()
    {
      var folder = new DirectoryInfo(AppContext.BaseDirectory);
      while (folder != null)
      {
        if (File.Exists(Path.Combine(folder.FullName, "TODO.md")) && Directory.Exists(Path.Combine(folder.FullName, "src")))
          return folder.FullName;
        folder = folder.Parent;
      }
      throw new InvalidOperationException("The repository's top folder was not found above " + AppContext.BaseDirectory);
    }

    static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { Root }.Concat(parts).ToArray()));

    /// <summary>The name of every command, read from the command classes.</summary>
    static List<string> Commands()
    {
      var names = new List<string>();
      var pattern = new Regex("EnglishName\\s*=>\\s*\"(\\w+)\"");
      foreach (string file in Directory.GetFiles(Path.Combine(Root, "src", "AssemblyMode", "Commands"), "*.cs"))
      {
        foreach (Match match in pattern.Matches(File.ReadAllText(file)))
          names.Add(match.Groups[1].Value);
      }
      names.Sort(StringComparer.Ordinal);
      return names;
    }

    /// <summary>The command of every toolbar button, read from the toolbar's list.</summary>
    static List<string> ToolbarCommands()
    {
      string source = Read("src", "AssemblyMode", "Views", "ToolbarRows.cs");
      var pattern = new Regex("Button\\(\\w+, \"[\\w-]+\", \"[^\"]+\", \"\\w+\", \"(\\w+)\",");
      return pattern.Matches(source).Cast<Match>().Select(match => match.Groups[1].Value).ToList();
    }

    static IEnumerable<string> Pages()
    {
      yield return Path.Combine(Root, "README.md");
      yield return Path.Combine(Root, "CHANGELOG.md");
      yield return Path.Combine(Root, "TODO.md");
      yield return Path.Combine(Root, "tests", "README.md");
      foreach (string page in Directory.GetFiles(Path.Combine(Root, "docs"), "*.md"))
        yield return page;
    }

    [Fact]
    public void ThereAreTwentyFiveCommands()
    {
      List<string> commands = Commands();
      Assert.Equal(25, commands.Count);
      Assert.Equal(commands.Count, commands.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void EveryCommandHasItsSectionOnTheCommandsPage()
    {
      string[] lines = Read("docs", "commands.md").Replace("\r\n", "\n").Split('\n');
      var headings = new HashSet<string>(lines.Where(line => line.StartsWith("### ", StringComparison.Ordinal))
                                              .Select(line => line.Substring(4).Trim()), StringComparer.Ordinal);
      var missing = Commands().Where(command => !headings.Contains(command)).ToList();
      Assert.True(missing.Count == 0, "docs/commands.md has no section for: " + string.Join(", ", missing));

      var unknown = headings.Where(heading => !Commands().Contains(heading)).ToList();
      Assert.True(unknown.Count == 0, "docs/commands.md has a section for no command: " + string.Join(", ", unknown));
    }

    [Fact]
    public void EveryCommandsSectionSaysWhereItIsInThePanelAndGivesAMacro()
    {
      string page = Read("docs", "commands.md").Replace("\r\n", "\n");
      foreach (string command in Commands())
      {
        int start = page.IndexOf("### " + command + "\n", StringComparison.Ordinal);
        Assert.True(start >= 0, command);
        int end = page.IndexOf("\n##", start + 4, StringComparison.Ordinal);
        string section = end < 0 ? page.Substring(start) : page.Substring(start, end - start);
        Assert.True(section.Contains("- **In the panel:**"), command + " does not say where it is in the panel");
        Assert.True(section.Contains("- **In a macro"), command + " gives no macro");
        Assert.True(section.Contains(command + " ") || section.Contains(command + "`"), command + "'s macro does not name it");
      }
    }

    [Fact]
    public void EveryToolbarButtonHasItsPictures()
    {
      List<string> commands = ToolbarCommands();
      Assert.Equal(20, commands.Count);
      foreach (string command in commands)
      {
        Assert.Contains(command, Commands());
        Assert.True(File.Exists(Path.Combine(Root, "assets", "icons", command + ".svg")), command + ".svg is missing");
        Assert.True(File.Exists(Path.Combine(Root, "src", "AssemblyMode", "Resources", "Icons", command + "-24.png")), command + "-24.png is missing");
        Assert.True(File.Exists(Path.Combine(Root, "src", "AssemblyMode", "Resources", "Icons", command + "-48.png")), command + "-48.png is missing");
      }
    }

    [Fact]
    public void TheIconsUseTheTwoColoursAndNoOther()
    {
      var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "#5b7da3", "#e8590c" };
      var colour = new Regex("#[0-9a-fA-F]{6}\\b");
      foreach (string file in Directory.GetFiles(Path.Combine(Root, "assets", "icons"), "*.svg"))
      {
        string text = File.ReadAllText(file);
        Assert.Contains("viewBox=\"0 0 24 24\"", text);
        Assert.Contains("stroke-width=\"2\"", text);
        foreach (Match match in colour.Matches(text))
          Assert.True(allowed.Contains(match.Value), Path.GetFileName(file) + " uses " + match.Value);
      }
    }

    [Fact]
    public void EveryFileAPageLinksToIsThere()
    {
      var link = new Regex("\\]\\(([^)#\\s]+)(#[^)]*)?\\)|src=\"([^\"]+)\"");
      var missing = new List<string>();
      foreach (string page in Pages())
      {
        string folder = Path.GetDirectoryName(page);
        foreach (Match match in link.Matches(File.ReadAllText(page)))
        {
          string target = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[3].Value;
          if (target.Contains("://") || target.StartsWith("mailto:", StringComparison.Ordinal))
            continue;
          // The site's build copies the logo and the icon beside the pages.
          if (Path.GetFileName(page) == "index.md" && (target == "logo.svg" || target == "icon.svg"))
            target = Path.Combine("..", "assets", target);
          if (!File.Exists(Path.Combine(folder, target)) && !Directory.Exists(Path.Combine(folder, target)))
            missing.Add(Path.GetFileName(page) + " -> " + target);
        }
      }
      Assert.True(missing.Count == 0, "links to files that are not there: " + string.Join("; ", missing));
    }

    [Fact]
    public void TheReadmeLinksEveryDocsPage()
    {
      string readme = Read("README.md");
      foreach (string page in Directory.GetFiles(Path.Combine(Root, "docs"), "*.md"))
      {
        string name = Path.GetFileName(page);
        if (name == "index.md")
          continue;
        Assert.True(readme.Contains("(docs/" + name + ")"), "README.md does not link docs/" + name);
      }
      Assert.True(readme.Replace("\r\n", "\n").Split('\n').Length < 300, "README.md has 300 lines or more");
    }

    [Fact]
    public void ThePagesHoldOnlyPlainCharacters()
    {
      foreach (string page in Pages())
      {
        byte[] bytes = File.ReadAllBytes(page);
        int at = Array.FindIndex(bytes, value => value > 127);
        Assert.True(at < 0, Path.GetFileName(page) + " has a character that is not plain ASCII at byte " + at);
      }
    }

    [Fact]
    public void ThePagesHaveNoPlaceholderLeftIn()
    {
      var placeholder = new Regex("\\{\\{[A-Z_]+\\}\\}|\\bTODO:|\\bTBD\\b|lorem ipsum", RegexOptions.IgnoreCase);
      foreach (string page in Pages())
      {
        if (Path.GetFileName(page) == "TODO.md")
          continue;
        Match found = placeholder.Match(File.ReadAllText(page));
        Assert.True(!found.Success, Path.GetFileName(page) + " still has " + found.Value);
      }
    }
  }
}
