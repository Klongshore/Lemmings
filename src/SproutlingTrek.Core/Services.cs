using System.Globalization;
using System.Text;

namespace SproutlingTrek.Core;

public enum SoundId
{
    Click,
    Pop,
    Assign,
    Saved,
    Splat,
    Bloop,
    Clink,
    Win,
    Lose,
    Denied,
    Wake,
    Puff,
}

public interface ISoundOut
{
    void Play(SoundId id);
    bool SoundOn { get; set; }
    bool MusicOn { get; set; }
}

public sealed class SilentSound : ISoundOut
{
    public void Play(SoundId id) { }
    public bool SoundOn { get; set; }
    public bool MusicOn { get; set; }
}

/// <summary>What the player has unlocked and their best result per level.</summary>
public sealed class Progress
{
    public int Unlocked { get; set; } = 1;
    public Dictionary<int, int> BestPercent { get; } = new();
    public bool SoundOn { get; set; } = true;
    public bool MusicOn { get; set; } = true;

    public string Serialize()
    {
        var sb = new StringBuilder();
        sb.AppendLine("unlocked=" + Unlocked.ToString(CultureInfo.InvariantCulture));
        sb.AppendLine("sound=" + (SoundOn ? 1 : 0));
        sb.AppendLine("music=" + (MusicOn ? 1 : 0));
        foreach (var kv in BestPercent.OrderBy(k => k.Key))
            sb.AppendLine($"best{kv.Key}={kv.Value}");
        return sb.ToString();
    }

    public static Progress Parse(string? text)
    {
        var p = new Progress();
        if (string.IsNullOrWhiteSpace(text)) return p;
        foreach (var line in text.Split('\n'))
        {
            var parts = line.Trim().Split('=', 2);
            if (parts.Length != 2 || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) continue;
            var key = parts[0];
            if (key == "unlocked") p.Unlocked = Math.Max(1, v);
            else if (key == "sound") p.SoundOn = v != 0;
            else if (key == "music") p.MusicOn = v != 0;
            else if (key.StartsWith("best", StringComparison.Ordinal) &&
                     int.TryParse(key.AsSpan(4), NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx))
                p.BestPercent[idx] = Math.Clamp(v, 0, 100);
        }
        return p;
    }
}

public interface IProgressStore
{
    Progress Load();
    void Save(Progress progress);
}

public sealed class MemoryProgressStore : IProgressStore
{
    private Progress _p = new();
    public Progress Load() => _p;
    public void Save(Progress progress) => _p = progress;
}

/// <summary>Stores progress as a small text file.</summary>
public sealed class FileProgressStore : IProgressStore
{
    private readonly string _path;
    public FileProgressStore(string path) => _path = path;

    public Progress Load()
    {
        try
        {
            return File.Exists(_path) ? Progress.Parse(File.ReadAllText(_path)) : new Progress();
        }
        catch (IOException) { return new Progress(); }
        catch (UnauthorizedAccessException) { return new Progress(); }
    }

    public void Save(Progress progress)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, progress.Serialize());
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
