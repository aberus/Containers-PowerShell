using System;
using System.Text;

namespace WSLC.PowerShell.Support;

/// <summary>
/// Turns chunks of UTF-8 output into lines. A line, or a character, may be split over chunks.
/// </summary>
internal sealed class Utf8LineReader
{
    private readonly Action<string> onLine;
    private readonly Decoder decoder = Encoding.UTF8.GetDecoder();
    private readonly StringBuilder line = new();

    public Utf8LineReader(Action<string> onLine)
    {
        this.onLine = onLine;
    }

    public void Add(byte[] data)
    {
        Append(decoder.Decode(data));
    }

    /// <summary>
    /// Passes on a last line that did not end with a line break.
    /// </summary>
    public void Complete()
    {
        Append(decoder.Decode([], flush: true));
        if (line.Length > 0)
        {
            EndLine();
        }
    }

    private void Append(string text)
    {
        var start = 0;
        int end;
        while ((end = text.IndexOf('\n', start)) >= 0)
        {
            line.Append(text, start, end - start);
            EndLine();
            start = end + 1;
        }

        line.Append(text, start, text.Length - start);
    }

    private void EndLine()
    {
        if (line.Length > 0 && line[^1] == '\r')
        {
            line.Length--;
        }

        onLine(line.ToString());
        line.Clear();
    }
}

internal static class DecoderExtensions
{
    /// <summary>
    /// Decodes a chunk, keeping an incomplete character at its end for the next one.
    /// </summary>
    public static string Decode(this Decoder decoder, byte[] data, bool flush = false)
    {
        var chars = new char[decoder.GetCharCount(data, 0, data.Length, flush)];
        return new string(chars, 0, decoder.GetChars(data, 0, data.Length, chars, 0, flush));
    }
}
