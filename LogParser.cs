using System.Text;
using System.Text.RegularExpressions;

namespace LogViewer;

internal static class LogParser
{
    // Spring Boot pattern:
    // 2026-11-12T11:58:09.482Z INFO 7 --- [thread] logger : message
    private static readonly Regex LogLineRegex = new(
        @"^(?<timestamp>\d{4}-\d{2}-\d{2}[T ][0-9:.]+Z?)\s+(?<level>TRACE|DEBUG|INFO|WARN|ERROR)\s+\S+\s+---\s+\[(?<thread>.*?)\]\s+(?<logger>.*?)\s+:\s?(?<message>.*)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex ExceptionStartRegex = new(
        @"^(?:(?:Exception in thread\s+""[^""]+""\s+)|(?:Caused by:\s+)|(?:Suppressed:\s+))?(?:[\w$]+\.)*[\w$]*(?:Exception|Error|Throwable)\s*(?::.*)?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static List<LogEntry> Parse(string text)
    {
        var result = new List<LogEntry>();
        LogEntry? current = null;
        var currentText = new StringBuilder();
        bool currentIsJavaError = false;
        var recentLines = new Queue<string>();

        void Flush()
        {
            if (current is null)
                return;

            current.FullText = currentText.ToString().TrimEnd();

            if (string.IsNullOrWhiteSpace(current.MainMessage))
            {
                current.MainMessage = currentIsJavaError
                    ? "Java exception"
                    : "(empty message)";
            }

            result.Add(current);
            current = null;
            currentText.Clear();
            currentIsJavaError = false;
        }

        foreach (string line in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            // Keep the five physical lines immediately preceding the current line.
            string[] previousLines = recentLines.ToArray();
            recentLines.Enqueue(line);

            if (recentLines.Count > 5)
                recentLines.Dequeue();

            Match match = LogLineRegex.Match(line);

            // Regular Spring Boot log line.
            if (match.Success)
            {
                Flush();

                string message = match.Groups["message"].Value;
                current = new LogEntry
                {
                    Source = match.Groups["logger"].Value,
                    Level = match.Groups["level"].Value,
                    Timestamp = match.Groups["timestamp"].Value,
                    MainMessage = FirstUsefulLine(message)
                };

                currentText.AppendLine(line);
                continue;
            }

            // Start of a Java exception or error.
            if (IsExceptionStart(line))
            {
                // Nested exceptions belong to the current stack trace.
                if (currentIsJavaError && current is not null)
                {
                    currentText.AppendLine(line);
                    continue;
                }

                Flush();
                currentIsJavaError = true;

                string exceptionMessage = line.Trim();
                current = new LogEntry
                {
                    Source = "Java Errors",
                    Level = "ERROR",
                    Timestamp = "",
                    MainMessage = exceptionMessage
                };

                currentText.AppendLine(
                    "========== PREVIOUS LOG LINES ==========");

                foreach (string previousLine in previousLines)
                    currentText.AppendLine(previousLine);

                currentText.AppendLine("========== STACK TRACE ==========");
                currentText.AppendLine(line);
                continue;
            }

            if (current is null)
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    current = new LogEntry
                    {
                        Source = "Unparsed",
                        Level = "",
                        MainMessage = FirstUsefulLine(line)
                    };
                    currentText.AppendLine(line);
                }

                continue;
            }

            // Continuation of the current record or stack trace.
            currentText.AppendLine(line);
        }

        Flush();
        return result;
    }

    internal static bool TryGetLogHeader(
        string line,
        out string source,
        out string message)
    {
        Match match = LogLineRegex.Match(line);
        if (!match.Success)
        {
            source = "";
            message = "";
            return false;
        }

        source = match.Groups["logger"].Value;
        message = match.Groups["message"].Value;
        return true;
    }

    internal static string KeepOnlyLastSourceTagInHeader(string line)
    {
        Match match = LogLineRegex.Match(line);
        if (!match.Success)
            return line;

        Group loggerGroup = match.Groups["logger"];
        string logger = loggerGroup.Value;
        int lastDot = logger.LastIndexOf('.');
        string lastTag = lastDot >= 0
            ? logger[(lastDot + 1)..]
            : logger;

        // Remove the timestamp, level, thread, and package prefix.
        // Everything after the logger name, including spaces,
        // the colon, and the message text, remains unchanged.
        return lastTag + line[(loggerGroup.Index + loggerGroup.Length)..];
    }

    internal static bool IsExceptionStart(string line)
    {
        string trimmed = line.Trim();
        if (trimmed.Length == 0)
            return false;

        if (ExceptionStartRegex.IsMatch(trimmed))
            return true;

        // Additional check for common exception names.
        return Regex.IsMatch(
            trimmed,
            @"^(?:[\w$]+\.)+[\w$]*(?:Exception|Error|Throwable)\s*:",
            RegexOptions.CultureInvariant);
    }

    private static string FirstUsefulLine(string message)
    {
        string first = message.Split('\n').FirstOrDefault()?.Trim() ?? "";

        return first.Length > 180
            ? first[..177] + "..."
            : first;
    }
}
