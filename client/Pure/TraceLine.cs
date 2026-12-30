using System.Globalization;
using System.Text;

namespace RandomEncounters.Pure;

// Values do not depend on the system language and contain no spaces, so a line can be split on whitespace.
public static class TraceLine
{
    public static string Format(string tag, params (string Key, object? Value)[] fields)
    {
        var line = new StringBuilder(tag);
        foreach (var (key, value) in fields) line.Append(' ').Append(key).Append('=').Append(Text(value));
        return line.ToString();
    }

    private static string Text(object? value) => value switch
    {
        null => "null",
        bool flag => flag ? "true" : "false",
        float or double => ((IFormattable)value).ToString("0.####", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture).Replace(' ', '_'),
        _ => value.ToString()!.Replace(' ', '_').Replace('\n', '_').Replace('\r', '_'),
    };
}
