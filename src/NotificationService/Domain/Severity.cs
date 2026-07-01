namespace NotificationService.Domain;

/// <summary>
/// Notification severity, ordered from least to most severe. The underlying
/// integer values encode the ordinal ordering, so a plain comparison
/// (<c>a &gt;= Severity.Warning</c>) answers "warning or higher".
/// </summary>
public enum Severity
{
    Trace = 0,
    Debug = 1,
    Info = 2,
    Warning = 3,
    Error = 4,
    Critical = 5,
}

/// <summary>
/// Case-insensitive parsing for <see cref="Severity"/>. Only the six defined
/// names are accepted; numeric input, unknown words, null and whitespace all
/// fail so the endpoint can answer HTTP 400.
/// </summary>
public static class SeverityParser
{
    public static bool TryParse(string? value, out Severity severity)
    {
        severity = default;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();

        // Enum.TryParse would happily accept "1" or "2,3"; reject anything that
        // is not a plain alphabetic name up front.
        if (!char.IsLetter(trimmed[0]))
        {
            return false;
        }

        return Enum.TryParse(trimmed, ignoreCase: true, out severity) && Enum.IsDefined(severity);
    }
}