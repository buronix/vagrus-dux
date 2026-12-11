using System;
using System.IO;
using BepInEx;

/** <summary>Reads the same live setting that the optional in-game mod menu edits.</summary> */
internal sealed class SafePassageSettings
{
    private readonly string path = Path.Combine(Paths.GameRootPath, "Mods", "VagrusDux", "settings.cfg");
    private DateTime? lastWrite;

    public bool Enabled { get; private set; } = true;

    public bool Refresh()
    {
        try
        {
            var updated = File.GetLastWriteTimeUtc(path);
            if (updated == lastWrite) return false;
            bool enabled = true;
            if (File.Exists(path))
            {
                foreach (string line in File.ReadLines(path))
                {
                    int separator = line.IndexOf('=');
                    if (separator <= 0 || !line[..separator].Trim().Equals("Enabled", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (!bool.TryParse(line[(separator + 1)..].Trim(), out enabled)) return false;
                    break;
                }
            }
            lastWrite = updated;
            bool changed = Enabled != enabled;
            Enabled = enabled;
            return changed;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
}
