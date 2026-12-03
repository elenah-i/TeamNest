using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace TeamNest.Helpers;

public static class DisplayHelpers
{
    /// <summary>Reads [Display(Name = "...")] from an enum value, e.g. TaskItemStatus.InProgress → "In progress".</summary>
    public static string GetDisplayName(this Enum value) =>
        value.GetType().GetField(value.ToString())?.GetCustomAttribute<DisplayAttribute>()?.GetName()
        ?? value.ToString();

    /// <summary>"just now", "5 min ago", "3 h ago", "Nov 12".</summary>
    public static string TimeAgo(DateTime utc)
    {
        var span = DateTime.UtcNow - utc;
        if (span.TotalMinutes < 1) return "just now";
        if (span.TotalHours < 1) return $"{(int)span.TotalMinutes} min ago";
        if (span.TotalDays < 1) return $"{(int)span.TotalHours} h ago";
        if (span.TotalDays < 7) return $"{(int)span.TotalDays} d ago";
        return utc.ToLocalTime().ToString("MMM d");
    }

    public static string Initials(string? name) =>
        string.Concat((name ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2)
            .Select(part => char.ToUpperInvariant(part[0])));
}
