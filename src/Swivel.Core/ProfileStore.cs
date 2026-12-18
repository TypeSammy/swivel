using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Swivel;

/// <summary>Saved layouts, kept as readable JSON in profiles.json (the app uses %APPDATA%\Swivel).</summary>
public sealed class ProfileStore
{
    /// <summary>%APPDATA%\Swivel: where the app keeps profiles.json.</summary>
    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Swivel");

    public const string FileName = "profiles.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
        // Keep "Ctrl+Alt+1" and non-English names as written. The default escapes them (Ctrl\u002BAlt\u002B1),
        // which defeats a file meant to be read in Notepad. Safe: the file is never put into HTML.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private sealed class FileContents
    {
        public int Version { get; set; } = 1;
        public List<Profile> Profiles { get; set; } = new();
    }

    /// <summary>An empty store for <paramref name="folder"/>. Use <see cref="Load"/> to read what's saved there.</summary>
    public ProfileStore(string folder)
    {
        FolderPath = folder;
    }

    public string FolderPath { get; }
    public string FilePath => Path.Combine(FolderPath, FileName);

    public List<Profile> Profiles { get; private set; } = new();

    /// <summary>
    /// Set when profiles.json couldn't be read and couldn't be backed up either. Saving would then overwrite
    /// the only copy of the user's layouts, so Save refuses until the file is fixed or moved and Swivel restarts.
    /// </summary>
    public bool SavingBlocked { get; private set; }

    public Profile? Find(string name) =>
        Profiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.CurrentCultureIgnoreCase));

    /// <summary>
    /// Loads the file. No file yet means no layouts, not an error. If the file can't be read, a .bad copy is
    /// kept and an error is returned; if even the copy fails, saving is blocked so the original is never lost.
    /// </summary>
    /// <param name="time">Clock for the backup file name. Tests pass a fixed one; the app passes nothing.</param>
    public static ProfileStore Load(string folder, out string? error, TimeProvider? time = null)
    {
        error = null;
        var store = new ProfileStore(folder);
        string path = store.FilePath;
        if (!File.Exists(path)) return store;

        FileContents? data;
        try
        {
            data = JsonSerializer.Deserialize<FileContents>(File.ReadAllText(path), Options);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return store; // Removed between the Exists check and the read: same as no file.
        }
        catch (Exception ex)
        {
            string? backup = TryBackup(path, (time ?? TimeProvider.System).GetLocalNow().DateTime);
            if (backup is not null)
            {
                error = $"Couldn't read your saved layouts ({ex.Message}). A copy was kept at {backup}.";
            }
            else
            {
                store.SavingBlocked = true;
                error = $"Couldn't read your saved layouts ({ex.Message}), and couldn't make a backup copy. " +
                        $"To keep the file safe, Swivel won't save any changes. Move or fix {path}, then restart Swivel.";
            }
            return store;
        }

        store.Profiles = Normalise(data?.Profiles, out int skipped, out int hotkeysDropped);
        var problems = new List<string>();
        if (skipped > 0)
            problems.Add((skipped == 1 ? "1 saved layout was" : $"{skipped} saved layouts were") +
                         " incomplete (no name or no screens) and skipped.");
        if (hotkeysDropped > 0)
            problems.Add((hotkeysDropped == 1 ? "1 shortcut wasn't" : $"{hotkeysDropped} shortcuts weren't") +
                         " valid (needs Ctrl, Alt or Win plus a key) and was removed. Set it again from the ⋯ menu.");
        if (problems.Count > 0) error = string.Join(" ", problems);
        return store;
    }

    /// <summary>
    /// Copies the unreadable file next to itself as profiles.json.bad-yyyyMMdd-HHmmss. If that name is taken
    /// (two failed loads in the same second), adds -2, -3 … rather than giving up. Returns null if no copy could be made.
    /// </summary>
    private static string? TryBackup(string path, DateTime now)
    {
        string stem = path + $".bad-{now:yyyyMMdd-HHmmss}";
        for (int n = 1; n <= 20; n++)
        {
            string backup = n == 1 ? stem : $"{stem}-{n}";
            try
            {
                File.Copy(path, backup, overwrite: false);
                return backup;
            }
            catch (IOException) when (File.Exists(backup) || Directory.Exists(backup))
            {
                // Name taken: try the next one.
            }
            catch (Exception)
            {
                return null;
            }
        }
        return null;
    }

    /// <summary>
    /// A hand-edited file can hold nulls where the code expects values. Fill them in, drop layouts that can't
    /// work, and drop shortcuts Swivel wouldn't let you set (e.g. no modifier, which would take that key away
    /// from every other app).
    /// </summary>
    private static List<Profile> Normalise(List<Profile>? profiles, out int skipped, out int hotkeysDropped)
    {
        skipped = 0;
        hotkeysDropped = 0;
        var result = new List<Profile>();
        if (profiles is null) return result;
        foreach (var p in profiles)
        {
            if (p is null) { skipped++; continue; }
            p.Name = (p.Name ?? "").Trim();
            p.Displays ??= new();
            p.Displays.RemoveAll(d => d is null);
            foreach (var d in p.Displays)
            {
                d.DevicePath ??= "";
                if (string.IsNullOrWhiteSpace(d.FriendlyName)) d.FriendlyName = "Display";
            }
            if (p.Name.Length == 0 || p.Displays.Count == 0) { skipped++; continue; }
            if (p.Hotkey is not null && !HotkeyText.IsAllowed(p.Hotkey))
            {
                p.Hotkey = null;
                hotkeysDropped++;
            }
            result.Add(p);
        }
        return result;
    }

    /// <summary>Writes to a temp file first, then swaps it in, so a crash never leaves half a file.</summary>
    public void Save()
    {
        if (SavingBlocked)
            throw new IOException("saving is turned off because the existing file couldn't be read or backed up. Move or fix the file, then restart Swivel.");
        Directory.CreateDirectory(FolderPath);
        string temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(new FileContents { Profiles = Profiles }, Options));
        File.Move(temp, FilePath, overwrite: true);
    }
}
