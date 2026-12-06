using System.Text;

namespace CsvExcelToolbox.Core.Text;

/// <summary>The character encodings for reading and writing CSV files, and detection of the encoding of a file.</summary>
public static class TextEncodings
{
    public const string Auto = "auto";
    public const string Utf8 = "utf-8";
    public const string Utf8Bom = "utf-8-bom";
    public const string Utf16Le = "utf-16le";
    public const string Utf16Be = "utf-16be";
    public const string Windows1252 = "windows-1252";
    public const string Latin1 = "iso-8859-1";
    public const string Latin9 = "iso-8859-15";

    /// <summary>Encodings offered when opening a file. "auto" detects the encoding.</summary>
    public static IReadOnlyList<string> ReadEncodings { get; } = [Auto, Utf8, Utf16Le, Utf16Be, Windows1252, Latin1, Latin9];

    /// <summary>Encodings offered when saving. UTF-8 with a byte order mark is what Excel needs to open UTF-8 files correctly.</summary>
    public static IReadOnlyList<string> WriteEncodings { get; } = [Utf8, Utf8Bom, Utf16Le, Windows1252, Latin9];

    static TextEncodings()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    /// <summary>An encoding for reading: invalid bytes become the replacement character instead of failing.</summary>
    public static Encoding ForReading(string id) => id switch
    {
        Utf8 or Utf8Bom => new UTF8Encoding(false, false),
        Utf16Le => new UnicodeEncoding(false, false, false),
        Utf16Be => new UnicodeEncoding(true, false, false),
        Windows1252 => Encoding.GetEncoding(1252),
        Latin1 => Encoding.Latin1,
        Latin9 => Encoding.GetEncoding(28605),
        _ => throw new ToolboxException("unknownEncoding", id),
    };

    /// <summary>
    /// An encoding for writing. Characters the encoding cannot represent are written as "?" and counted in
    /// <paramref name="fallback"/>, so the user can be told.
    /// </summary>
    public static Encoding ForWriting(string id, CountingEncoderFallback fallback) => id switch
    {
        Utf8 => new UTF8Encoding(false),
        Utf8Bom => new UTF8Encoding(true),
        Utf16Le => new UnicodeEncoding(false, true),
        Windows1252 => Encoding.GetEncoding(1252, fallback, DecoderFallback.ReplacementFallback),
        Latin9 => Encoding.GetEncoding(28605, fallback, DecoderFallback.ReplacementFallback),
        _ => throw new ToolboxException("unknownEncoding", id),
    };

    /// <summary>
    /// Detects the encoding of the start of a file: a byte order mark, UTF-16 without one, valid UTF-8, or else
    /// Windows-1252 (which Excel uses for CSV files in Western Europe).
    /// </summary>
    /// <param name="sample">The first bytes of the file.</param>
    /// <param name="isWholeFile">True when the sample is the whole file, so it cannot end in the middle of a character.</param>
    public static string Detect(ReadOnlySpan<byte> sample, bool isWholeFile)
    {
        if (sample.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            return Utf8;
        }
        if (sample.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
        {
            return Utf16Le;
        }
        if (sample.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
        {
            return Utf16Be;
        }

        // UTF-16 without a byte order mark: text in Latin script has a zero in every other byte.
        if (sample.Length >= 4)
        {
            int evenZeros = 0, oddZeros = 0;
            var pairs = Math.Min(sample.Length / 2, 512);
            for (var i = 0; i < pairs; i++)
            {
                evenZeros += sample[i * 2] == 0 ? 1 : 0;
                oddZeros += sample[(i * 2) + 1] == 0 ? 1 : 0;
            }
            if (oddZeros > pairs * 0.4 && evenZeros < pairs * 0.05)
            {
                return Utf16Le;
            }
            if (evenZeros > pairs * 0.4 && oddZeros < pairs * 0.05)
            {
                return Utf16Be;
            }
        }

        return IsValidUtf8(sample, isWholeFile) ? Utf8 : Windows1252;
    }

    private static bool IsValidUtf8(ReadOnlySpan<byte> bytes, bool isWholeFile)
    {
        if (!isWholeFile)
        {
            // Ignore a character cut off at the end of the sample.
            var cut = bytes.Length;
            for (var back = 1; back <= 3 && back <= bytes.Length; back++)
            {
                var b = bytes[^back];
                if ((b & 0xC0) == 0xC0)
                {
                    var needed = (b & 0xE0) == 0xC0 ? 2 : (b & 0xF0) == 0xE0 ? 3 : 4;
                    if (needed > back)
                    {
                        cut = bytes.Length - back;
                    }
                    break;
                }
                if ((b & 0x80) == 0)
                {
                    break;
                }
            }
            bytes = bytes[..cut];
        }
        return System.Text.Unicode.Utf8.IsValid(bytes);
    }
}

/// <summary>Writes "?" for characters that an encoding cannot represent, and counts them.</summary>
public sealed class CountingEncoderFallback : EncoderFallback
{
    private int _count;

    public int Count => _count;

    public override int MaxCharCount => 1;

    public override EncoderFallbackBuffer CreateFallbackBuffer() => new Buffer(this);

    private sealed class Buffer(CountingEncoderFallback owner) : EncoderFallbackBuffer
    {
        private int _remaining;

        public override int Remaining => _remaining;

        public override bool Fallback(char charUnknown, int index)
        {
            Interlocked.Increment(ref owner._count);
            _remaining = 1;
            return true;
        }

        public override bool Fallback(char charUnknownHigh, char charUnknownLow, int index)
        {
            Interlocked.Increment(ref owner._count);
            _remaining = 1;
            return true;
        }

        public override char GetNextChar()
        {
            if (_remaining == 0)
            {
                return '\0';
            }
            _remaining--;
            return '?';
        }

        public override bool MovePrevious()
        {
            if (_remaining == 1)
            {
                return false;
            }
            _remaining++;
            return true;
        }

        public override void Reset() => _remaining = 0;
    }
}
