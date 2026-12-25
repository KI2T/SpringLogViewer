using System.Text.RegularExpressions;

namespace LogViewer;

internal static class SourceNameFormatter
{
    // Removes chains of single-letter package segments, including a leading dot:
    // .g.n.s.i.n.u.ResourceLeakDetectorFactory -> ResourceLeakDetectorFactory
    // r.c.t.s.p.excel.ExcelFileProcessor       -> excel.ExcelFileProcessor
    private static readonly Regex PrefixRegex = new(
        @"^(?:\.?[a-zA-Z]\.)+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string Format(string source)
    {
        return PrefixRegex.Replace(source ?? "", "");
    }
}
