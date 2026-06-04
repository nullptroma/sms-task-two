using System.Text;

namespace Sms.Environment.Linux;

internal static class SystemdEnvironmentFileParser
{
    public static Dictionary<string, string> Parse(string content)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(content))
        {
            return result;
        }

        foreach (var rawLine in content.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var separatorIndex = line.IndexOf('=');
            if (separatorIndex <= 0)
            {
                continue;
            }

            var key = line[..separatorIndex].Trim();
            var value = Unquote(line[(separatorIndex + 1)..].Trim());
            result[key] = value;
        }

        return result;
    }

    public static string Serialize(IReadOnlyDictionary<string, string> variables)
    {
        var builder = new StringBuilder();
        foreach (var pair in variables.OrderBy(static p => p.Key, StringComparer.Ordinal))
        {
            builder.Append(pair.Key);
            builder.Append('=');
            builder.Append(QuoteIfNeeded(pair.Value));
            builder.AppendLine();
        }

        return builder.ToString();
    }

    private static string QuoteIfNeeded(string value)
    {
        if (value.Length == 0)
        {
            return "\"\"";
        }

        if (value.Any(static c => char.IsWhiteSpace(c) || c is '"' or '\\' or '$'))
        {
            return '"' + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + '"';
        }

        return value;
    }

    private static string Unquote(string value)
    {
        if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
        {
            var inner = value[1..^1];
            return Unescape(inner);
        }

        return value;
    }

    private static string Unescape(string value)
    {
        var builder = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '\\' && i + 1 < value.Length)
            {
                builder.Append(value[++i]);
                continue;
            }

            builder.Append(value[i]);
        }

        return builder.ToString();
    }
}
