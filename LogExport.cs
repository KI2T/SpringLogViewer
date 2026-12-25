using System.Text;

namespace LogViewer;

internal sealed class LogRawRecord
{
    public string Source { get; init; } = "Unparsed";
    public bool HasJavaError { get; init; }
    public string RawText { get; init; } = "";

    public string DisplaySource => SourceNameFormatter.Format(Source);
}

internal static class LogExportParser
{
    public static List<LogRawRecord> Parse(string text)
    {
        var records = new List<LogRawRecord>();
        var currentText = new StringBuilder();
        string currentSource = "Unparsed";
        bool currentHasJavaError = false;
        bool hasCurrentRecord = false;

        void Flush()
        {
            if (!hasCurrentRecord)
                return;

            records.Add(new LogRawRecord
            {
                Source = currentSource,
                HasJavaError = currentHasJavaError,
                RawText = currentText.ToString()
            });

            currentText.Clear();
            currentSource = "Unparsed";
            currentHasJavaError = false;
            hasCurrentRecord = false;
        }

        foreach ((string content, string original) in EnumerateLines(text))
        {
            // A new record starts only at a Spring Boot header.
            // Everything up to the next header remains part of the current record,
            // including multiline messages and stack traces.
            if (LogParser.TryGetLogHeader(content, out string source, out string message))
            {
                Flush();

                currentSource = string.IsNullOrWhiteSpace(source)
                    ? "Unparsed"
                    : source;
                currentHasJavaError = LogParser.IsExceptionStart(message);
                hasCurrentRecord = true;
                currentText.Append(original);
                continue;
            }

            if (!hasCurrentRecord)
            {
                currentHasJavaError = LogParser.IsExceptionStart(content);
                currentSource = currentHasJavaError ? "Java Errors" : "Unparsed";
                hasCurrentRecord = true;
            }
            else if (LogParser.IsExceptionStart(content))
            {
                currentHasJavaError = true;
            }

            currentText.Append(original);
        }

        Flush();
        return records;
    }

    public static List<string> GetDisplaySources(IReadOnlyCollection<LogRawRecord> records)
    {
        var sources = new HashSet<string>(StringComparer.Ordinal);

        foreach (LogRawRecord record in records)
            sources.Add(record.DisplaySource);

        if (records.Any(record => record.HasJavaError))
            sources.Add("Java Errors");

        var result = new List<string>();

        if (sources.Remove("Java Errors"))
            result.Add("Java Errors");

        result.AddRange(sources.OrderBy(source => source, StringComparer.OrdinalIgnoreCase));
        return result;
    }

    public static string BuildFilteredText(
        IEnumerable<LogRawRecord> records,
        ISet<string> selectedSources,
        bool onlyLastSourceTag = false)
    {
        var output = new StringBuilder();

        // Process records in their original order. Each record is added only once,
        // even when both its logger and the Java Errors category are selected.
        foreach (LogRawRecord record in records)
        {
            bool include = selectedSources.Contains(record.DisplaySource) ||
                           (record.HasJavaError && selectedSources.Contains("Java Errors"));

            if (include)
            {
                if (onlyLastSourceTag)
                    output.Append(KeepOnlyLastSourceTag(record.RawText));
                else
                    output.Append(record.RawText);
            }
        }

        return output.ToString();
    }

    private static string KeepOnlyLastSourceTag(string rawRecord)
    {
        if (rawRecord.Length == 0)
            return rawRecord;

        int lineEnd = rawRecord.IndexOfAny(new[] { '\r', '\n' });
        string firstLine = lineEnd >= 0 ? rawRecord[..lineEnd] : rawRecord;
        string formattedFirstLine = LogParser.KeepOnlyLastSourceTagInHeader(firstLine);

        if (lineEnd < 0)
            return formattedFirstLine;

        // Preserve the original line-ending type and character count.
        return formattedFirstLine + rawRecord[lineEnd..];
    }

    private static IEnumerable<(string Content, string Original)> EnumerateLines(string text)
    {
        int position = 0;

        while (position < text.Length)
        {
            int start = position;

            while (position < text.Length && text[position] != '\r' && text[position] != '\n')
                position++;

            string content = text[start..position];

            if (position < text.Length)
            {
                if (text[position] == '\r' &&
                    position + 1 < text.Length &&
                    text[position + 1] == '\n')
                {
                    position += 2;
                }
                else
                {
                    position++;
                }
            }

            string original = text[start..position];
            yield return (content, original);
        }
    }
}
