using CsvExcelToolbox.Core.Text;

namespace CsvExcelToolbox.Core.Formats;

/// <summary>Guesses the encoding and delimiter of a CSV file from its first 64 KB.</summary>
public static class CsvSniffer
{
    private const int SampleBytes = 64 * 1024;
    private const int SampleLines = 50;

    public static CsvReadSettings Detect(string path)
    {
        var buffer = new byte[SampleBytes];
        int read;
        bool whole;
        using (var stream = File.OpenRead(path))
        {
            read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            whole = stream.Position >= stream.Length;
        }
        var sample = buffer.AsSpan(0, read);
        var encoding = TextEncodings.Detect(sample, whole);
        using var reader = new StreamReader(new MemoryStream(buffer, 0, read), TextEncodings.ForReading(encoding), detectEncodingFromByteOrderMarks: true);
        var text = reader.ReadToEnd();
        return new CsvReadSettings { Encoding = encoding, Delimiter = DetectDelimiter(text), HasHeader = true };
    }

    /// <summary>
    /// The candidate that splits the most lines into the same number of fields (more than one). Quoted text is
    /// skipped, so delimiters inside quotes do not count. Ties go to the earlier candidate: comma, semicolon, tab,
    /// pipe.
    /// </summary>
    public static char DetectDelimiter(string text)
    {
        var best = ',';
        var bestScore = 0.0;
        foreach (var candidate in Delimiters.Common)
        {
            var counts = CountFields(text, candidate);
            if (counts.Count == 0)
            {
                continue;
            }
            var mode = counts.GroupBy(c => c).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).First();
            if (mode.Key < 2)
            {
                continue;
            }
            // Consistency first, then more fields.
            var score = ((double)mode.Count() / counts.Count * 1000) + Math.Min(mode.Key, 999);
            if (score > bestScore)
            {
                best = candidate;
                bestScore = score;
            }
        }
        return best;
    }

    private static List<int> CountFields(string text, char delimiter)
    {
        var counts = new List<int>();
        var fields = 1;
        var inQuotes = false;
        var lineHasContent = false;
        for (var i = 0; i < text.Length && counts.Count < SampleLines; i++)
        {
            var c = text[i];
            if (c == '"')
            {
                inQuotes = !inQuotes;
                lineHasContent = true;
            }
            else if (inQuotes)
            {
                continue;
            }
            else if (c == delimiter)
            {
                fields++;
                lineHasContent = true;
            }
            else if (c is '\n' or '\r')
            {
                if (lineHasContent)
                {
                    counts.Add(fields);
                }
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }
                fields = 1;
                lineHasContent = false;
            }
            else
            {
                lineHasContent = true;
            }
        }
        if (lineHasContent && !inQuotes && counts.Count < SampleLines)
        {
            counts.Add(fields);
        }
        return counts;
    }
}
