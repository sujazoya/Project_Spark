#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    internal sealed class SparkAutoDrawCsv
    {
        internal string[] Headers { get; }
        internal List<string[]> Rows { get; } = new();

        internal SparkAutoDrawCsv(string path)
        {
            using var input = new StringReader(File.ReadAllText(path));
            var rows = Read(input);
            Headers = rows.FirstOrDefault() ?? Array.Empty<string>();
            if (Headers.Distinct(StringComparer.OrdinalIgnoreCase).Count() != Headers.Length)
                throw new FormatException(path + " contains duplicate CSV headings.");
            for (int i = 1; i < rows.Count; i++)
            {
                if (rows[i].Length != Headers.Length)
                    throw new FormatException($"{path} record {i + 1} has an inconsistent column count.");
                Rows.Add(rows[i]);
            }
        }

        internal bool Has(params string[] fields) => fields.All(field =>
            Array.Exists(Headers, header => string.Equals(header, field, StringComparison.OrdinalIgnoreCase)));

        internal string Get(string[] row, string field)
        {
            int index = Array.FindIndex(Headers, header => string.Equals(header, field, StringComparison.OrdinalIgnoreCase));
            return index < 0 ? "" : row[index];
        }

        internal static string Encode(IEnumerable<object> fields) => string.Join(",",
            fields.Select(value => "\"" + (value?.ToString() ?? "").Replace("\"", "\"\"") + "\""));

        private static List<string[]> Read(TextReader input)
        {
            var rows = new List<string[]>();
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            for (int value = input.Read(); value >= 0; value = input.Read())
            {
                char character = (char)value;
                if (character == '"')
                {
                    if (quoted && input.Peek() == '"') { input.Read(); cell.Append('"'); }
                    else quoted = !quoted;
                }
                else if (!quoted && (character == ',' || character == '\n' || character == '\r'))
                {
                    row.Add(cell.ToString().Trim());
                    cell.Clear();
                    if (character == ',') continue;
                    if (character == '\r' && input.Peek() == '\n') input.Read();
                    if (row.Count > 1 || row[0].Length > 0) rows.Add(row.ToArray());
                    row.Clear();
                }
                else cell.Append(character);
            }
            if (quoted) throw new FormatException("Unclosed CSV field.");
            if (cell.Length != 0 || row.Count != 0)
            {
                row.Add(cell.ToString().Trim());
                rows.Add(row.ToArray());
            }
            return rows;
        }
    }
}
#endif
