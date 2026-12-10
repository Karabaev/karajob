using System.Reflection;
using System.Text.RegularExpressions;
using Karajob.Tests.Localization;
using Karajob.Web.Mcp;
using ModelContextProtocol.Server;

namespace Karajob.Tests.Skills;

public partial class ProductSkillsTests
{
  private const string SkillFileName = "SKILL.md";
  private const string IngestSkill = "karajob-ingest";
  private const string ApplySkill = "karajob-apply";
  private const string WeeklyReviewSkill = "karajob-weekly-review";
  private const string CompanyResearchSkill = "karajob-company-research";
  private const string VacancyUpdateSkill = "karajob-vacancy-update";
  private const string LicenseFileName = "LICENSE-career-ops.txt";
  private const int MaxDescriptionLength = 1024;

  private static string SkillsRoot => Path.Combine(RepositoryPaths.Root, "skills");

  private static string WeeklyReviewSkillFile => Path.Combine(SkillsRoot, WeeklyReviewSkill, SkillFileName);

  [Theory]
  [InlineData(IngestSkill)]
  [InlineData(ApplySkill)]
  [InlineData(CompanyResearchSkill)]
  [InlineData(VacancyUpdateSkill)]
  public void Skill_SkillFile_Exists(string skill)
  {
    AssertFileExists(SkillFile(skill));
  }

  [Fact]
  public void AllSkills_Frontmatter_NameEqualsFolderName()
  {
    var offenders = new List<string>();
    foreach (var file in SkillFiles())
    {
      var folder = Path.GetFileName(Path.GetDirectoryName(file))!;
      var name = ReadFrontmatter(file).GetValueOrDefault("name");
      if (name != folder)
      {
        offenders.Add($"{Relative(file)}: name is '{name}', expected '{folder}'");
      }
    }

    AssertNoOffenders("Skill names that do not match their folder", offenders);
  }

  [Fact]
  public void AllSkills_Frontmatter_DescriptionIsSingleLineNonEmptyAndWithinLimit()
  {
    var offenders = new List<string>();
    foreach (var file in SkillFiles())
    {
      var description = ReadFrontmatter(file).GetValueOrDefault("description");
      if (string.IsNullOrWhiteSpace(description))
      {
        offenders.Add($"{Relative(file)}: description is missing or empty");
      }
      // A YAML block scalar marker would otherwise pass as a one-character description.
      else if (description[0] is '>' or '|')
      {
        offenders.Add($"{Relative(file)}: description must be a single-line value, not a block scalar");
      }
      else if (description.Length > MaxDescriptionLength)
      {
        offenders.Add($"{Relative(file)}: description is {description.Length} characters, the limit is {MaxDescriptionLength}");
      }
    }

    AssertNoOffenders("Invalid skill descriptions", offenders);
  }

  [Fact]
  public void AllSkills_BacktickedSnakeCaseTokens_AreRegisteredMcpTools()
  {
    var tools = McpToolNames();
    var references = SkillFiles()
      .SelectMany(file => BacktickedTokens(file).Select(token => (File: file, Token: token)))
      .ToList();

    Assert.NotEmpty(tools);
    Assert.True(references.Count > 0, "No backticked snake_case tokens were found in any skill.");

    var offenders = references
      .Where(r => !tools.Contains(r.Token))
      .Select(r => $"{Relative(r.File)}: `{r.Token}`")
      .Distinct()
      .ToList();
    AssertNoOffenders($"Tokens that are not MCP tools (known: {string.Join(", ", tools.Order())})", offenders);
  }

  [Theory]
  [InlineData(IngestSkill, "get_search_context")]
  [InlineData(IngestSkill, "ingest_vacancy")]
  [InlineData(IngestSkill, "set_match")]
  [InlineData(ApplySkill, "get_search_context")]
  [InlineData(ApplySkill, "get_vacancy")]
  [InlineData(ApplySkill, "get_cv_text")]
  [InlineData(ApplySkill, "get_master_profile")]
  [InlineData(ApplySkill, "save_cover_letter_draft")]
  [InlineData(CompanyResearchSkill, "get_company")]
  [InlineData(CompanyResearchSkill, "upsert_company")]
  [InlineData(CompanyResearchSkill, "add_company_project")]
  [InlineData(VacancyUpdateSkill, "search_vacancies")]
  [InlineData(VacancyUpdateSkill, "get_vacancy")]
  [InlineData(VacancyUpdateSkill, "update_vacancy")]
  [InlineData(VacancyUpdateSkill, "set_match")]
  public void Skill_Text_MentionsTool(string skill, string tool)
  {
    var file = SkillFile(skill);
    AssertFileExists(file);

    var tokens = BacktickedTokens(file).ToList();

    Assert.True(tokens.Contains(tool), $"{Relative(file)} does not mention `{tool}`.");
  }

  [Theory]
  [InlineData(IngestSkill)]
  [InlineData(ApplySkill)]
  public void Skill_CareerOpsLicense_Exists(string skill)
  {
    AssertFileExists(LicenseFile(skill));
  }

  [Theory]
  [InlineData(IngestSkill, "MIT License")]
  [InlineData(IngestSkill, "Santiago Fernández de Valderrama")]
  [InlineData(ApplySkill, "MIT License")]
  [InlineData(ApplySkill, "Santiago Fernández de Valderrama")]
  public void Skill_CareerOpsLicense_Contains(string skill, string expected)
  {
    var file = LicenseFile(skill);
    AssertFileExists(file);

    var text = File.ReadAllText(file);

    Assert.True(text.Contains(expected, StringComparison.Ordinal), $"{Relative(file)} does not contain '{expected}'.");
  }

  [Theory]
  [InlineData(IngestSkill)]
  [InlineData(ApplySkill)]
  public void Skill_Text_ReferencesCareerOpsLicenseFile(string skill)
  {
    var file = SkillFile(skill);
    AssertFileExists(file);

    var text = File.ReadAllText(file);

    Assert.True(text.Contains(LicenseFileName, StringComparison.Ordinal), $"{Relative(file)} does not reference {LicenseFileName}.");
  }

  private static string SkillFile(string skill)
  {
    return Path.Combine(SkillsRoot, skill, SkillFileName);
  }

  private static string LicenseFile(string skill)
  {
    return Path.Combine(SkillsRoot, skill, LicenseFileName);
  }

  [Fact]
  public void WeeklyReviewSkill_SkillFile_Exists()
  {
    AssertFileExists(WeeklyReviewSkillFile);
  }

  [Theory]
  [InlineData("get_track_report")]
  [InlineData("record_checkin")]
  [InlineData("record_decision")]
  public void WeeklyReviewSkill_Text_MentionsTool(string tool)
  {
    AssertFileExists(WeeklyReviewSkillFile);

    var tokens = BacktickedTokens(WeeklyReviewSkillFile).ToList();

    Assert.True(tokens.Contains(tool), $"{Relative(WeeklyReviewSkillFile)} does not mention `{tool}`.");
  }

  private static List<string> SkillFiles()
  {
    var files = Directory.Exists(SkillsRoot)
      ? Directory.EnumerateDirectories(SkillsRoot)
        .Select(directory => Path.Combine(directory, SkillFileName))
        .Where(File.Exists)
        .ToList()
      : [];

    Assert.True(files.Count > 0, $"No skills/*/{SkillFileName} files were found under '{SkillsRoot}'.");
    return files;
  }

  private static Dictionary<string, string> ReadFrontmatter(string file)
  {
    var lines = File.ReadAllLines(file);
    Assert.True(lines.Length > 0 && lines[0] == "---", $"{Relative(file)} does not start with a '---' frontmatter line.");

    var end = Array.IndexOf(lines, "---", 1);
    Assert.True(end > 0, $"{Relative(file)} has no closing '---' frontmatter line.");

    var values = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (var line in lines[1..end])
    {
      var separator = line.IndexOf(':');
      if (separator <= 0 || char.IsWhiteSpace(line[0])) continue;

      values[line[..separator]] = line[(separator + 1)..].Trim().Trim('"', '\'');
    }

    return values;
  }

  private static IEnumerable<string> BacktickedTokens(string file)
  {
    return BacktickedSnakeCasePattern().Matches(File.ReadAllText(file)).Select(m => m.Groups[1].Value);
  }

  private static HashSet<string> McpToolNames()
  {
    const BindingFlags methods = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    return typeof(VacancyTools).Assembly.GetTypes()
      .SelectMany(type => type.GetMethods(methods))
      .Select(method => method.GetCustomAttribute<McpServerToolAttribute>()?.Name)
      .OfType<string>()
      .ToHashSet(StringComparer.Ordinal);
  }

  private static void AssertFileExists(string path)
  {
    Assert.True(File.Exists(path), $"{Relative(path)} does not exist.");
  }

  private static void AssertNoOffenders(string title, List<string> offenders)
  {
    Assert.True(offenders.Count == 0, $"{title}:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
  }

  private static string Relative(string path)
  {
    return Path.GetRelativePath(RepositoryPaths.Root, path).Replace(Path.DirectorySeparatorChar, '/');
  }

  [GeneratedRegex("`([a-z]+(?:_[a-z]+)+)`")]
  private static partial Regex BacktickedSnakeCasePattern();
}
