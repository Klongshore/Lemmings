using System.Text;

namespace SproutlingTrek.Core;

/// <summary>What was found on disk. Files that can't be read are named with the reason and left as they are.</summary>
public sealed record StoredLevels(
    IReadOnlyDictionary<string, LevelData> Levels,
    IReadOnlySet<string> Removed,
    IReadOnlyList<string> Unreadable);

/// <summary>Keeps the player's own levels, their changed treks, and which built-in treks they removed.</summary>
public interface ILevelStore
{
    StoredLevels Load();
    /// <summary>An id that no level has yet. Later ones sort after earlier ones.</summary>
    string NewId();
    /// <summary>Returns false if it could not be saved.</summary>
    bool Save(string id, LevelData level);
    bool Delete(string id);
    bool SaveRemoved(IReadOnlySet<string> ids);
}

/// <summary>Keeps levels only while the game runs.</summary>
public sealed class MemoryLevelStore : ILevelStore
{
    private readonly SortedDictionary<string, LevelData> _levels = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> _removed = new(StringComparer.OrdinalIgnoreCase);
    private int _next;

    public StoredLevels Load() => new(_levels.ToDictionary(kv => kv.Key, kv => kv.Value.Clone(), StringComparer.OrdinalIgnoreCase),
        new HashSet<string>(_removed, StringComparer.OrdinalIgnoreCase), Array.Empty<string>());

    public string NewId() => $"my-{++_next:0000}";

    public bool Save(string id, LevelData level)
    {
        _levels[id] = level.Clone();
        return true;
    }

    public bool Delete(string id)
    {
        _levels.Remove(id);
        return true;
    }

    public bool SaveRemoved(IReadOnlySet<string> ids)
    {
        _removed = new HashSet<string>(ids, StringComparer.OrdinalIgnoreCase);
        return true;
    }
}

/// <summary>One text file per level in a "levels" folder, named after the level's id.</summary>
public sealed class FileLevelStore : ILevelStore
{
    private const long MaxFileBytes = 2_000_000;
    private const string Extension = ".txt";

    private readonly string _folder;
    private readonly string _removedPath;
    private readonly HashSet<string> _unreadable = new(StringComparer.OrdinalIgnoreCase);

    public FileLevelStore(string dataFolder)
    {
        _folder = Path.Combine(dataFolder, "levels");
        _removedPath = Path.Combine(dataFolder, "removed-treks.txt");
    }

    private string PathOf(string id) => Path.Combine(_folder, id + Extension);

    public StoredLevels Load()
    {
        var levels = new Dictionary<string, LevelData>(StringComparer.OrdinalIgnoreCase);
        var problems = new List<string>();
        var removed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _unreadable.Clear();
        Try(() =>
        {
            if (File.Exists(_removedPath))
                removed.UnionWith(File.ReadAllLines(_removedPath).Select(l => l.Trim()).Where(l => l.Length > 0));
        });
        string[] files = Array.Empty<string>();
        Try(() =>
        {
            if (Directory.Exists(_folder)) files = Directory.GetFiles(_folder, "*" + Extension);
        });
        foreach (var file in files.OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var id = Path.GetFileNameWithoutExtension(file);
            LevelData? level = null;
            string error = "it can't be opened";
            Try(() =>
            {
                if (new FileInfo(file).Length > MaxFileBytes) error = "it is too big";
                else level = LevelText.Read(File.ReadAllText(file), out error);
            });
            if (level is not null)
            {
                levels[id] = level;
                continue;
            }
            _unreadable.Add(id);
            problems.Add(Path.GetFileName(file) + ": " + error);
        }
        return new StoredLevels(levels, removed, problems);
    }

    public string NewId()
    {
        var time = DateTime.UtcNow;
        while (true)
        {
            var id = "my-" + time.ToString("yyyyMMdd-HHmmssfff", System.Globalization.CultureInfo.InvariantCulture);
            if (!File.Exists(PathOf(id))) return id;
            time = time.AddMilliseconds(1);
        }
    }

    public bool Save(string id, LevelData level) => Try(() =>
    {
        Directory.CreateDirectory(_folder);
        // a file the game couldn't read is put aside, not overwritten
        if (_unreadable.Contains(id) && File.Exists(PathOf(id))) File.Move(PathOf(id), PathOf(id) + ".unreadable", overwrite: true);
        _unreadable.Remove(id);
        WriteWhole(PathOf(id), LevelText.Write(level));
    });

    public bool Delete(string id) => Try(() =>
    {
        if (File.Exists(PathOf(id))) File.Delete(PathOf(id));
    });

    public bool SaveRemoved(IReadOnlySet<string> ids) => Try(() =>
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_removedPath)!);
        WriteWhole(_removedPath, string.Concat(ids.OrderBy(i => i, StringComparer.Ordinal).Select(i => i + "\r\n")));
    });

    /// <summary>Writes beside the old file first, so a crash half way never leaves half a level.</summary>
    private static void WriteWhole(string path, string text)
    {
        var temp = path + ".new";
        File.WriteAllText(temp, text, new UTF8Encoding(false));
        File.Move(temp, path, overwrite: true);
    }

    private static bool Try(Action work)
    {
        try
        {
            work();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or NotSupportedException)
        {
            return false;
        }
    }
}
