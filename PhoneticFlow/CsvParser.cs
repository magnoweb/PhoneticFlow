using System.Text;

namespace PhoneticFlow;

/// <summary>
/// Minimal RFC 4180-style CSV reader used to load the dictionary data file. Supports
/// comma-separated fields, double-quoted fields, escaped quotes (<c>""</c>), and quoted
/// fields that contain embedded commas or newlines. No external dependency is required,
/// keeping the package lightweight.
/// </summary>
internal static class CsvParser
{
    public static IEnumerable<string[]> ReadRecords(TextReader reader)
    {
        var field = new StringBuilder();
        var record = new List<string>();
        bool inQuotes = false;
        int ch;

        while ((ch = reader.Read()) != -1)
        {
            char c = (char)ch;

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (reader.Peek() == '"')
                    {
                        reader.Read();
                        field.Append('"');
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
                case '"':
                    inQuotes = true;
                    break;
                case ',':
                    record.Add(field.ToString());
                    field.Clear();
                    break;
                case '\r':
                    // Ignore; line endings are handled via '\n'.
                    break;
                case '\n':
                    record.Add(field.ToString());
                    field.Clear();
                    yield return record.ToArray();
                    record = new List<string>();
                    break;
                default:
                    field.Append(c);
                    break;
            }
        }

        // Emit the final record if the file doesn't end with a trailing newline.
        if (field.Length > 0 || record.Count > 0)
        {
            record.Add(field.ToString());
            yield return record.ToArray();
        }
    }
}