using System.Text;

namespace medicalapp.Services;

public static class SimplePdfDocument
{
    public static byte[] Create(string title, IReadOnlyList<string> lines)
    {
        var streamContent = BuildContentStream(title, lines);
        var streamBytes = Encoding.UTF8.GetBytes(streamContent);

        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] " +
            "/Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            $"<< /Length {streamBytes.Length} >>\nstream\n{streamContent}\nendstream"
        };

        var builder = new StringBuilder();
        builder.AppendLine("%PDF-1.4");

        var offsets = new List<int> { 0 };
        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(Encoding.UTF8.GetByteCount(builder.ToString()));
            builder.AppendLine($"{i + 1} 0 obj");
            builder.AppendLine(objects[i]);
            builder.AppendLine("endobj");
        }

        var xrefOffset = Encoding.UTF8.GetByteCount(builder.ToString());
        builder.AppendLine("xref");
        builder.AppendLine($"0 {objects.Count + 1}");
        builder.AppendLine("0000000000 65535 f ");

        for (var i = 1; i <= objects.Count; i++)
        {
            builder.AppendLine($"{offsets[i]:D10} 00000 n ");
        }

        builder.AppendLine("trailer");
        builder.AppendLine($"<< /Size {objects.Count + 1} /Root 1 0 R >>");
        builder.AppendLine("startxref");
        builder.AppendLine(xrefOffset.ToString());
        builder.AppendLine("%%EOF");

        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    private static string BuildContentStream(string title, IReadOnlyList<string> lines)
    {
        var commands = new StringBuilder();
        commands.AppendLine("BT");
        commands.AppendLine("/F1 16 Tf");
        commands.AppendLine("50 750 Td");
        commands.AppendLine($"({EscapePdfText(title)}) Tj");
        commands.AppendLine("/F1 11 Tf");
        commands.AppendLine("0 -24 Td");

        foreach (var line in lines)
        {
            foreach (var wrapped in WrapLine(line, 90))
            {
                commands.AppendLine($"({EscapePdfText(wrapped)}) Tj");
                commands.AppendLine("0 -16 Td");
            }
        }

        commands.AppendLine("ET");
        return commands.ToString();
    }

    private static IEnumerable<string> WrapLine(string line, int maxLength)
    {
        if (string.IsNullOrEmpty(line))
        {
            yield return " ";
            yield break;
        }

        var words = line.Split(' ');
        var current = string.Empty;

        foreach (var word in words)
        {
            var candidate = string.IsNullOrEmpty(current) ? word : $"{current} {word}";
            if (candidate.Length > maxLength && !string.IsNullOrEmpty(current))
            {
                yield return current;
                current = word;
            }
            else
            {
                current = candidate;
            }
        }

        if (!string.IsNullOrEmpty(current))
        {
            yield return current;
        }
    }

    private static string EscapePdfText(string text)
    {
        return text
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("(", "\\(", StringComparison.Ordinal)
            .Replace(")", "\\)", StringComparison.Ordinal);
    }
}
