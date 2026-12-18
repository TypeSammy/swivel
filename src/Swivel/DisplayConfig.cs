using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using static Swivel.Native;

namespace Swivel;

/// <summary>A switch that failed. The message is written for the user.</summary>
public sealed class SwitchException(string message) : Exception(message);

/// <summary>Reads and applies the Windows display layout (QueryDisplayConfig / SetDisplayConfig).</summary>
public static class DisplayConfig
{
    private readonly record struct Key(long Adapter, uint Id);

    private sealed record Monitor(string DevicePath, string FriendlyName, ushort EdidManufacturer, ushort EdidProduct);

    /// <summary>The monitors behind these paths, one per target, as plain data for <see cref="MonitorMatcher"/>.</summary>
    private static List<ConnectedMonitor> ReadMonitors(DISPLAYCONFIG_PATH_INFO[] paths)
    {
        var byTarget = new Dictionary<TargetId, ConnectedMonitor>();
        foreach (var p in paths)
        {
            var key = TargetKey(p);
            bool active = (p.flags & DISPLAYCONFIG_PATH_ACTIVE) != 0;
            bool available = p.targetInfo.targetAvailable != 0;
            if (byTarget.TryGetValue(key, out var seen))
            {
                byTarget[key] = seen with { IsActive = seen.IsActive || active, IsAvailable = seen.IsAvailable || available };
                continue;
            }
            var m = GetMonitor(p.targetInfo.adapterId, p.targetInfo.id);
            byTarget[key] = new ConnectedMonitor(key, m.DevicePath, m.FriendlyName, m.EdidManufacturer, m.EdidProduct, active, available);
        }
        return byTarget.Values.ToList();
    }

    // ---------- Reading ----------

    /// <summary>Reads the current layout. Colour profiles are only read when asked, because it's slower.</summary>
    public static List<DisplaySettings> Capture(bool includeColorProfiles)
    {
        var (paths, modes) = Query(QDC_ONLY_ACTIVE_PATHS);
        var result = new List<DisplaySettings>();
        foreach (var p in paths)
        {
            if ((p.flags & DISPLAYCONFIG_PATH_ACTIVE) == 0) continue;
            uint idx = p.sourceInfo.modeInfoIdx;
            if (idx == DISPLAYCONFIG_PATH_MODE_IDX_INVALID || idx >= modes.Length) continue;

            var source = modes[idx].sourceMode;
            var monitor = GetMonitor(p.targetInfo.adapterId, p.targetInfo.id);
            result.Add(new DisplaySettings
            {
                DevicePath = monitor.DevicePath,
                FriendlyName = monitor.FriendlyName,
                EdidManufacturer = monitor.EdidManufacturer,
                EdidProduct = monitor.EdidProduct,
                X = source.position.x,
                Y = source.position.y,
                Width = (int)source.width,
                Height = (int)source.height,
                Rotation = Enum.IsDefined((DisplayRotation)p.targetInfo.rotation)
                    ? (DisplayRotation)p.targetInfo.rotation
                    : DisplayRotation.Landscape,
                RefreshNumerator = p.targetInfo.refreshRate.Numerator,
                RefreshDenominator = p.targetInfo.refreshRate.Denominator,
                Primary = source.position.x == 0 && source.position.y == 0,
                ColorProfile = includeColorProfiles ? GetColorProfile(p.sourceInfo.adapterId, p.sourceInfo.id) : null,
            });
        }
        return result;
    }

    /// <summary>True if the current layout has the same monitors in the same places and orientations.</summary>
    public static bool Matches(Profile profile, IReadOnlyList<DisplaySettings> current) =>
        MonitorMatcher.LayoutMatches(profile, current);

    // ---------- Applying ----------

    /// <summary>
    /// Switches to the profile. Throws SwitchException (and changes nothing) if a monitor is missing or
    /// Windows rejects the layout. Returns warnings for parts that didn't fully apply (e.g. colour profile).
    /// </summary>
    public static List<string> Apply(Profile profile)
    {
        if (profile.Displays.Count == 0)
            throw new SwitchException("This layout has no displays saved.");

        // Every path Windows could use right now, including ones for monitors that are currently off.
        var (all, _) = Query(QDC_ALL_PATHS);

        // 1. Match each saved display to a connected monitor.
        var match = MonitorMatcher.Match(profile.Displays, ReadMonitors(all));
        var missing = match.Missing;
        var wanted = match.Matched.Select(m => (m.Want, Target: m.Monitor.Target)).ToList();
        if (missing.Count > 0)
        {
            string verb = missing.Count == 1 ? "isn't" : "aren't";
            throw new SwitchException(
                $"Can't switch to \"{profile.Name}\": {string.Join(", ", missing)} {verb} connected. Your current layout was left as it is.");
        }

        // 2. Pick a source -> target path for each monitor. Monitors that are already on keep their
        //    current source (first pass), so other monitors don't get reshuffled.
        var chosen = new DISPLAYCONFIG_PATH_INFO?[wanted.Count];
        var usedSources = new HashSet<Key>();
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < wanted.Count; i++)
            {
                if (chosen[i] is not null) continue;
                foreach (var p in all)
                {
                    if (TargetKey(p) != wanted[i].Target) continue;
                    if (pass == 0 && (p.flags & DISPLAYCONFIG_PATH_ACTIVE) == 0) continue;
                    var src = SourceKey(p);
                    if (usedSources.Contains(src)) continue;
                    chosen[i] = p;
                    usedSources.Add(src);
                    break;
                }
            }
        }
        for (int i = 0; i < wanted.Count; i++)
        {
            if (chosen[i] is null)
                throw new SwitchException(
                    $"Can't switch to \"{profile.Name}\": Windows has no free graphics output for {wanted[i].Want.FriendlyName}. Your current layout was left as it is.");
        }
        var plan = wanted.Select((w, i) => (Path: chosen[i]!.Value, w.Want)).ToList();

        // 3. Validate first, so a rejected layout never touches the screen. If the saved refresh rate
        //    is what Windows doesn't like, try again and let Windows pick the refresh rate.
        bool withRefresh = true;
        int err = Set(plan, withRefresh, SDC_VALIDATE);
        if (err != ERROR_SUCCESS)
        {
            withRefresh = false;
            err = Set(plan, withRefresh, SDC_VALIDATE);
        }
        if (err != ERROR_SUCCESS)
            throw new SwitchException($"Windows rejected \"{profile.Name}\" ({Describe(err)}). Your current layout was left as it is.");

        // 4. Apply and save, so Windows remembers it for this set of monitors.
        err = Set(plan, withRefresh, SDC_APPLY | SDC_SAVE_TO_DATABASE);
        if (err != ERROR_SUCCESS)
            throw new SwitchException($"Windows couldn't switch to \"{profile.Name}\" ({Describe(err)}).");

        var warnings = new List<string>();
        if (!withRefresh)
            warnings.Add($"Switched to \"{profile.Name}\", but Windows didn't accept the saved refresh rate, so it chose one.");
        warnings.AddRange(ApplyColorProfiles(profile));
        return warnings;
    }

    /// <summary>
    /// Names of screens that are on now but aren't in the profile, so applying it would turn them off.
    /// Empty if nothing would be turned off, or if a saved screen is missing (Apply reports that itself).
    /// </summary>
    public static List<string> DisplaysTurnedOff(Profile profile)
    {
        var (all, _) = Query(QDC_ALL_PATHS);
        return MonitorMatcher.DisplaysTurnedOff(profile, ReadMonitors(all));
    }

    private static int Set(List<(DISPLAYCONFIG_PATH_INFO Path, DisplaySettings Want)> plan, bool withRefresh, uint action)
    {
        var paths = new DISPLAYCONFIG_PATH_INFO[plan.Count];
        var modes = new DISPLAYCONFIG_MODE_INFO[plan.Count];
        for (int i = 0; i < plan.Count; i++)
        {
            var (p, want) = plan[i];

            // Source mode = where the display sits on the desktop and its size there.
            modes[i] = new DISPLAYCONFIG_MODE_INFO
            {
                infoType = DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE,
                id = p.sourceInfo.id,
                adapterId = p.sourceInfo.adapterId,
                sourceMode = new DISPLAYCONFIG_SOURCE_MODE
                {
                    width = (uint)want.Width,
                    height = (uint)want.Height,
                    pixelFormat = DISPLAYCONFIG_PIXELFORMAT_32BPP,
                    position = new POINTL { x = want.X, y = want.Y },
                },
            };

            // A path that is off now may carry zeroed scaling / scan-line values. Ask for the defaults
            // instead of passing those through.
            if ((p.flags & DISPLAYCONFIG_PATH_ACTIVE) == 0)
            {
                p.targetInfo.scaling = DISPLAYCONFIG_SCALING_PREFERRED;
                p.targetInfo.scanLineOrdering = DISPLAYCONFIG_SCANLINE_ORDERING_UNSPECIFIED;
            }
            p.flags = DISPLAYCONFIG_PATH_ACTIVE;
            p.sourceInfo.modeInfoIdx = (uint)i;
            // No target mode: SDC_ALLOW_CHANGES lets Windows pick the signal timing to match.
            p.targetInfo.modeInfoIdx = DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
            p.targetInfo.rotation = (uint)want.Rotation;
            p.targetInfo.refreshRate = withRefresh && want.RefreshDenominator != 0
                ? new DISPLAYCONFIG_RATIONAL { Numerator = want.RefreshNumerator, Denominator = want.RefreshDenominator }
                : default;
            paths[i] = p;
        }

        return SetDisplayConfig((uint)paths.Length, paths, (uint)modes.Length, modes,
            action | SDC_USE_SUPPLIED_DISPLAY_CONFIG | SDC_ALLOW_CHANGES);
    }

    // ---------- Colour profiles ----------

    /// <summary>Runs after the layout has already switched, so it never throws: problems come back as warnings.</summary>
    private static List<string> ApplyColorProfiles(Profile profile)
    {
        var warnings = new List<string>();
        if (profile.Displays.All(d => string.IsNullOrEmpty(d.ColorProfile))) return warnings;

        // LUIDs and source ids may have changed during the switch, so read them again.
        DISPLAYCONFIG_PATH_INFO[] paths;
        try { (paths, _) = Query(QDC_ONLY_ACTIVE_PATHS); }
        catch (SwitchException ex)
        {
            warnings.Add($"Switched to \"{profile.Name}\", but couldn't set the colour profiles. {ex.Message}");
            return warnings;
        }

        var pathOf = new Dictionary<TargetId, DISPLAYCONFIG_PATH_INFO>();
        foreach (var p in paths) pathOf[TargetKey(p)] = p;
        var match = MonitorMatcher.Match(profile.Displays, ReadMonitors(paths));

        foreach (var (want, monitor) in match.Matched)
        {
            if (string.IsNullOrEmpty(want.ColorProfile)) continue;
            var src = pathOf[monitor.Target].sourceInfo;

            string? problem = null;
            try
            {
                int hr = ColorProfileAddDisplayAssociation(
                    WCS_PROFILE_MANAGEMENT_SCOPE_CURRENT_USER, want.ColorProfile, src.adapterId, src.id,
                    setAsDefault: true, associateAsAdvancedColor: false);
                if (hr != 0) problem = $"error 0x{hr:X8}";
            }
            catch (Exception ex) when (ex is EntryPointNotFoundException or DllNotFoundException)
            {
                problem = "needs Windows 11";
            }
            if (problem is not null)
                warnings.Add($"Couldn't set colour profile \"{want.ColorProfile}\" on {want.FriendlyName} ({problem}).");
        }
        return warnings;
    }

    private static string? GetColorProfile(LUID adapter, uint sourceId)
    {
        try
        {
            int hr = ColorProfileGetDisplayDefault(WCS_PROFILE_MANAGEMENT_SCOPE_CURRENT_USER, adapter, sourceId,
                CPT_ICC, CPST_STANDARD_DISPLAY_COLOR_MODE, out IntPtr name);
            if (hr != 0 || name == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUni(name); }
            finally { LocalFree(name); }
        }
        catch (Exception ex) when (ex is EntryPointNotFoundException or DllNotFoundException)
        {
            return null; // Older Windows: skip colour profiles.
        }
    }

    // ---------- Helpers ----------

    private static (DISPLAYCONFIG_PATH_INFO[] Paths, DISPLAYCONFIG_MODE_INFO[] Modes) Query(uint flags)
    {
        // The layout can change between the two calls (e.g. a monitor waking up), so retry a few times.
        for (int attempt = 0; attempt < 5; attempt++)
        {
            int err = GetDisplayConfigBufferSizes(flags, out uint pathCount, out uint modeCount);
            if (err != ERROR_SUCCESS) throw new SwitchException($"Couldn't read the display layout ({Describe(err)}).");

            var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
            var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
            err = QueryDisplayConfig(flags, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero);
            if (err == ERROR_INSUFFICIENT_BUFFER) continue;
            if (err != ERROR_SUCCESS) throw new SwitchException($"Couldn't read the display layout ({Describe(err)}).");

            Array.Resize(ref paths, (int)pathCount);
            Array.Resize(ref modes, (int)modeCount);
            return (paths, modes);
        }
        throw new SwitchException("Couldn't read the display layout: it kept changing. Try again in a moment.");
    }

    private static Monitor GetMonitor(LUID adapter, uint targetId)
    {
        var req = new DISPLAYCONFIG_TARGET_DEVICE_NAME
        {
            header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
            {
                type = DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME,
                size = (uint)Marshal.SizeOf<DISPLAYCONFIG_TARGET_DEVICE_NAME>(),
                adapterId = adapter,
                id = targetId,
            },
        };
        if (DisplayConfigGetDeviceInfo(ref req) != ERROR_SUCCESS)
            return new Monitor("", "Display", 0, 0);

        bool edidValid = (req.flags & TARGET_NAME_FLAG_EDID_IDS_VALID) != 0;
        return new Monitor(
            req.monitorDevicePath ?? "",
            string.IsNullOrWhiteSpace(req.monitorFriendlyDeviceName) ? "Display" : req.monitorFriendlyDeviceName,
            edidValid ? req.edidManufactureId : (ushort)0,
            edidValid ? req.edidProductCodeId : (ushort)0);
    }

    private static long Luid(LUID l) => ((long)l.HighPart << 32) | l.LowPart;
    private static TargetId TargetKey(DISPLAYCONFIG_PATH_INFO p) => new(Luid(p.targetInfo.adapterId), p.targetInfo.id);
    private static Key SourceKey(DISPLAYCONFIG_PATH_INFO p) => new(Luid(p.sourceInfo.adapterId), p.sourceInfo.id);

    private static string Describe(int err) => $"{new Win32Exception(err).Message.TrimEnd('.')}, code {err}";
}
