using System;
using System.Collections.Generic;
using System.Linq;

namespace Swivel;

/// <summary>A Windows display target: adapter LUID plus target id. Changes after a reboot, so never saved.</summary>
public readonly record struct TargetId(long Adapter, uint Id);

/// <summary>A monitor Windows can see right now, read from QueryDisplayConfig by the app.</summary>
/// <param name="IsActive">On and part of the desktop now.</param>
/// <param name="IsAvailable">Connected, so a layout can turn it on.</param>
public sealed record ConnectedMonitor(
    TargetId Target,
    string DevicePath,
    string FriendlyName,
    ushort EdidManufacturer,
    ushort EdidProduct,
    bool IsActive,
    bool IsAvailable = true);

/// <summary>Which connected monitor each saved display is, and which saved displays aren't connected.</summary>
public sealed record MonitorMatch(
    IReadOnlyList<(DisplaySettings Want, ConnectedMonitor Monitor)> Matched,
    IReadOnlyList<string> Missing);

/// <summary>
/// Finds the saved displays among the connected monitors. Adapter LUIDs change after a reboot, so they are never
/// trusted: monitors are found by identity. Pure, so it is unit-tested on any OS.
/// </summary>
public static class MonitorMatcher
{
    /// <summary>
    /// Pass 1: exact device path, for every saved display. Pass 2, for the rest: EDID ids, but only when exactly one
    /// unmatched saved display and exactly one unclaimed monitor have those ids. Two identical monitors that both
    /// moved port are ambiguous, so they are reported missing rather than guessed (a guess could swap them).
    /// Only available monitors are considered.
    /// </summary>
    public static MonitorMatch Match(IReadOnlyList<DisplaySettings> wanted, IEnumerable<ConnectedMonitor> monitors)
    {
        var pool = monitors.Where(m => m.IsAvailable).ToList();
        var found = new ConnectedMonitor?[wanted.Count];
        var taken = new HashSet<TargetId>();

        for (int i = 0; i < wanted.Count; i++)
        {
            var want = wanted[i];
            if (string.IsNullOrEmpty(want.DevicePath)) continue;
            var hit = pool.FirstOrDefault(m => !taken.Contains(m.Target)
                && string.Equals(m.DevicePath, want.DevicePath, StringComparison.OrdinalIgnoreCase));
            if (hit is null) continue;
            found[i] = hit;
            taken.Add(hit.Target);
        }

        for (int i = 0; i < wanted.Count; i++)
        {
            var want = wanted[i];
            if (found[i] is not null || want.EdidManufacturer == 0) continue;
            bool SameIds(ushort mfr, ushort product) => mfr == want.EdidManufacturer && product == want.EdidProduct;

            var candidates = pool.Where(m => !taken.Contains(m.Target) && SameIds(m.EdidManufacturer, m.EdidProduct)).ToList();
            int rivals = wanted.Where((w, j) => j != i && found[j] is null && SameIds(w.EdidManufacturer, w.EdidProduct)).Count();
            if (candidates.Count != 1 || rivals > 0) continue;
            found[i] = candidates[0];
            taken.Add(candidates[0].Target);
        }

        var matched = new List<(DisplaySettings, ConnectedMonitor)>();
        var missing = new List<string>();
        for (int i = 0; i < wanted.Count; i++)
        {
            if (found[i] is { } m) matched.Add((wanted[i], m));
            else missing.Add(wanted[i].FriendlyName);
        }
        return new MonitorMatch(matched, missing);
    }

    /// <summary>
    /// Names of monitors that are on now but aren't in the profile, so switching would turn them off.
    /// Empty if a saved display is missing (the switch is refused anyway, and says why).
    /// </summary>
    public static List<string> DisplaysTurnedOff(Profile profile, IReadOnlyList<ConnectedMonitor> monitors)
    {
        var match = Match(profile.Displays, monitors);
        if (match.Missing.Count > 0) return new List<string>();
        var kept = match.Matched.Select(m => m.Monitor.Target).ToHashSet();
        return monitors
            .Where(m => m.IsActive && !kept.Contains(m.Target))
            .DistinctBy(m => m.Target)
            .Select(m => m.FriendlyName)
            .ToList();
    }

    /// <summary>
    /// True if the current layout (from Capture) has the same monitors in the same places and orientations.
    /// Uses the same identity matching as a switch, so two identical monitors that swapped places don't count.
    /// </summary>
    public static bool LayoutMatches(Profile profile, IReadOnlyList<DisplaySettings> current)
    {
        if (current.Count != profile.Displays.Count) return false;
        var monitors = current.Select((c, i) => new ConnectedMonitor(
            new TargetId(0, (uint)i), c.DevicePath, c.FriendlyName, c.EdidManufacturer, c.EdidProduct, IsActive: true)).ToList();
        var match = Match(profile.Displays, monitors);
        if (match.Missing.Count > 0) return false;
        return match.Matched.All(m =>
        {
            var c = current[(int)m.Monitor.Target.Id];
            return c.X == m.Want.X && c.Y == m.Want.Y && c.Width == m.Want.Width && c.Height == m.Want.Height
                && c.Rotation == m.Want.Rotation;
        });
    }
}
