namespace Inklapse.Core.Updates;

/// <summary>
/// A release version such as <c>0.1.0-preview.6</c>. A final release (no suffix) is newer than any preview of the same number,
/// and previews compare by their number.
/// </summary>
public readonly record struct ReleaseVersion(int Major, int Minor, int Patch, string? PreLabel = null, int PreNumber = 0) : IComparable<ReleaseVersion>
{
    /// <summary>Parses "0.1.0", "v0.1.0-preview.6" or "0.1.0-preview.6+abc123". Build metadata after '+' is ignored.</summary>
    public static bool TryParse(string? text, out ReleaseVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var core = text.Trim().TrimStart('v', 'V').Split('+')[0];
        var dash = core.IndexOf('-');
        var numbers = (dash < 0 ? core : core[..dash]).Split('.');
        if (numbers.Length != 3 || !int.TryParse(numbers[0], out var major) || !int.TryParse(numbers[1], out var minor) ||
            !int.TryParse(numbers[2], out var patch) || major < 0 || minor < 0 || patch < 0)
            return false;
        if (dash < 0) { version = new ReleaseVersion(major, minor, patch); return true; }

        var suffix = core[(dash + 1)..];
        if (suffix.Length == 0) return false;
        var lastDot = suffix.LastIndexOf('.');
        if (lastDot > 0 && int.TryParse(suffix[(lastDot + 1)..], out var number))
            version = new ReleaseVersion(major, minor, patch, suffix[..lastDot], number);
        else
            version = new ReleaseVersion(major, minor, patch, suffix);
        return true;
    }

    public bool IsPreRelease => PreLabel != null;

    public int CompareTo(ReleaseVersion other)
    {
        var core = (Major, Minor, Patch).CompareTo((other.Major, other.Minor, other.Patch));
        if (core != 0) return core;
        if (PreLabel == null || other.PreLabel == null) return (PreLabel == null ? 1 : 0).CompareTo(other.PreLabel == null ? 1 : 0);
        var label = string.Compare(PreLabel, other.PreLabel, StringComparison.OrdinalIgnoreCase);
        return label != 0 ? label : PreNumber.CompareTo(other.PreNumber);
    }

    public static bool operator >(ReleaseVersion a, ReleaseVersion b) => a.CompareTo(b) > 0;
    public static bool operator <(ReleaseVersion a, ReleaseVersion b) => a.CompareTo(b) < 0;
    public static bool operator >=(ReleaseVersion a, ReleaseVersion b) => a.CompareTo(b) >= 0;
    public static bool operator <=(ReleaseVersion a, ReleaseVersion b) => a.CompareTo(b) <= 0;

    public override string ToString() => $"{Major}.{Minor}.{Patch}" + (PreLabel == null ? "" : $"-{PreLabel}" + (PreNumber > 0 ? $".{PreNumber}" : ""));
}
