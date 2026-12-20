using System;
using System.IO;
using BepInEx;

/** <summary>Reads the live navigation settings edited by the optional in-game mod menu.</summary> */
internal sealed class SafePassageSettings
{
    private readonly string path = Path.Combine(Paths.GameRootPath, "Mods", "VagrusDux", "settings.cfg");
    private DateTime? lastWrite;

    public bool Enabled { get; private set; } = true;
    public bool SpoilerDestinations { get; private set; }

    public bool Refresh()
    {
        try
        {
            var updated = File.GetLastWriteTimeUtc(path);
            if (updated == lastWrite) return false;
            bool enabled = true;
            bool spoilers = false;
            if (File.Exists(path))
            {
                foreach (string line in File.ReadLines(path))
                {
                    int separator = line.IndexOf('=');
                    if (separator <= 0) continue;
                    string key = line[..separator].Trim();
                    if (key.Equals("Enabled", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!bool.TryParse(line[(separator + 1)..].Trim(), out enabled)) return false;
                    }
                    else if (key.Equals("SpoilerDestinations", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!bool.TryParse(line[(separator + 1)..].Trim(), out spoilers)) return false;
                    }
                }
            }
            lastWrite = updated;
            bool changed = Enabled != enabled || SpoilerDestinations != spoilers;
            Enabled = enabled;
            SpoilerDestinations = spoilers;
            return changed;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
}
