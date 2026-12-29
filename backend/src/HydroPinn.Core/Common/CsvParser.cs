using System.Text;

namespace HydroPinn.Core.Common;

/// <summary>
/// Small RFC 4180 style CSV parser used for the read-only station matrix and data reports.
/// Supports quoted fields, escaped quotes, embedded commas and embedded newlines.
/// </summary>
public static class CsvParser
{
    public static List<List<string>> Parse(string text)
    {
        if (text.Length > 0 && text[0] == '\uFEFF')
        {
            text = text[1..];
        }

        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var fieldWasQuoted = false;

        void EndField()
        {
            row.Add(field.ToString());
            field.Clear();
            fieldWasQuoted = false;
        }

        void EndRow()
        {
            EndField();
            // Match Python's csv.DictReader: completely blank lines are skipped.
            if (row.Count != 1 || row[0].Length != 0)
            {
                rows.Add(row);
            }

            row = new List<string>();
        }

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(c);
                }

                continue;
            }

            switch (c)
            {
                case '"' when field.Length == 0 && !fieldWasQuoted:
                    inQuotes = true;
                    fieldWasQuoted = true;
                    break;
                case ',':
                    EndField();
                    break;
                case '\r':
                    if (i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }

                    EndRow();
                    break;
                case '\n':
                    EndRow();
                    break;
                default:
                    field.Append(c);
                    break;
            }
        }

        if (inQuotes)
        {
            throw new FormatException("Unterminated quoted CSV field");
        }

        if (field.Length > 0 || row.Count > 0 || fieldWasQuoted)
        {
            EndRow();
        }

        return rows;
    }
}
