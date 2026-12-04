using System.Text;
using System.Text.Json;
using Karajob.Application.Common;
using Karajob.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Karajob.Application.Companies;

public class CompanyImportParser(IStringLocalizer<CompanyMessages> localizer)
{
  private const string FileKey = "File";

  public IReadOnlyList<CompanyImportRow> Parse(string content, CompanyImportFormat format)
  {
    if (string.IsNullOrWhiteSpace(content))
    {
      throw Failure(localizer["Import.FileEmpty"]);
    }

    return format switch
    {
      CompanyImportFormat.Json => ParseJson(content),
      CompanyImportFormat.Csv => ParseCsv(content),
      _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
    };
  }

  private List<CompanyImportRow> ParseJson(string content)
  {
    JsonDocument document;
    try
    {
      document = JsonDocument.Parse(content);
    }
    catch (JsonException e)
    {
      throw Failure(localizer["Import.JsonInvalid", e.Message]);
    }

    using (document)
    {
      if (document.RootElement.ValueKind != JsonValueKind.Array)
      {
        throw Failure(localizer["Import.JsonNotArray"]);
      }

      var rows = new List<CompanyImportRow>();
      foreach (var element in document.RootElement.EnumerateArray())
      {
        if (element.ValueKind != JsonValueKind.Object)
        {
          throw Failure(localizer["Import.JsonRowNotObject"]);
        }

        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in element.EnumerateObject())
        {
          values[property.Name] = ReadJsonValue(property);
        }

        rows.Add(new CompanyImportRow(Get(values, "name"), Get(values, "website"), Get(values, "careersUrl")));
      }

      return rows;
    }
  }

  private string? ReadJsonValue(JsonProperty property)
  {
    return property.Value.ValueKind switch
    {
      JsonValueKind.String => Blank(property.Value.GetString()),
      JsonValueKind.Null => null,
      _ => throw Failure(localizer["Import.JsonValueNotText", property.Name]),
    };
  }

  private List<CompanyImportRow> ParseCsv(string content)
  {
    var records = ReadCsvRecords(content).Where(r => r.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
    if (records.Count == 0)
    {
      throw Failure(localizer["Import.FileEmpty"]);
    }

    var header = records[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
    var nameColumn = header.IndexOf("name");
    if (nameColumn < 0)
    {
      throw Failure(localizer["Import.CsvNameColumnMissing"]);
    }

    var websiteColumn = header.IndexOf("website");
    var careersColumn = header.IndexOf("careersurl");
    return records.Skip(1)
      .Select(r => new CompanyImportRow(Cell(r, nameColumn), Cell(r, websiteColumn), Cell(r, careersColumn)))
      .ToList();
  }

  private static string? Cell(List<string> record, int column)
  {
    return column >= 0 && column < record.Count ? Blank(record[column]) : null;
  }

  private IEnumerable<List<string>> ReadCsvRecords(string content)
  {
    var record = new List<string>();
    var cell = new StringBuilder();
    var quoted = false;
    for (var i = 0; i < content.Length; i++)
    {
      var ch = content[i];
      if (quoted)
      {
        if (ch == '"' && i + 1 < content.Length && content[i + 1] == '"')
        {
          cell.Append('"');
          i++;
        }
        else if (ch == '"')
        {
          quoted = false;
        }
        else
        {
          cell.Append(ch);
        }

        continue;
      }

      switch (ch)
      {
        case '"':
          quoted = true;
          break;
        case ',':
          record.Add(cell.ToString());
          cell.Clear();
          break;
        case '\r':
          break;
        case '\n':
          record.Add(cell.ToString());
          cell.Clear();
          yield return record;
          record = [];
          break;
        default:
          cell.Append(ch);
          break;
      }
    }

    if (quoted)
    {
      throw Failure(localizer["Import.CsvUnterminatedQuote"]);
    }

    record.Add(cell.ToString());
    yield return record;
  }

  private static string? Get(Dictionary<string, string?> values, string key)
  {
    return values.GetValueOrDefault(key);
  }

  private static string? Blank(string? value)
  {
    return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
  }

  private static ValidationFailedException Failure(string message)
  {
    return new ValidationFailedException(new Dictionary<string, string> { [FileKey] = message });
  }
}
