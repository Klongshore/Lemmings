namespace SproutlingTrek.Core;

/// <summary>One level in the game's list.</summary>
public sealed class LevelEntry
{
    internal LevelEntry(string id, int? trek, LevelDef? original, LevelData? data, bool removed)
    {
        Id = id;
        Trek = trek;
        Original = original;
        Data = data;
        IsRemoved = removed;
        Problem = data?.Problem();
        Def = data is null ? original : Problem is null ? data.ToLevelDef() : null;
    }

    public string Id { get; }
    /// <summary>The number of a built-in trek, counted from 0. Null for the player's own levels.</summary>
    public int? Trek { get; }
    internal LevelDef? Original { get; }
    /// <summary>The player's version, or null for a built-in trek they haven't changed.</summary>
    internal LevelData? Data { get; }
    public bool IsRemoved { get; }
    public bool IsOwn => Trek is null;
    public bool IsChanged => Trek is not null && Data is not null;
    /// <summary>Why it can't be played yet, or null.</summary>
    public string? Problem { get; }
    /// <summary>The level to play, or null while it is unfinished.</summary>
    public LevelDef? Def { get; }
    public string Name => Data is null ? Original!.Name : string.IsNullOrWhiteSpace(Data.Name) ? "No name" : Data.Name;
    /// <summary>On the list the player picks from.</summary>
    public bool IsPlayable => !IsRemoved && Def is not null;

    /// <summary>A copy to edit.</summary>
    public LevelData ToData() => Data?.Clone() ?? LevelData.From(Original!);
}

/// <summary>
/// All levels: the built-in treks in their order, then the player's own from old to new. A built-in trek is never
/// really touched: a change is kept beside it and removing only hides it, so the original can always come back.
/// </summary>
public sealed class LevelBook
{
    private readonly IReadOnlyList<LevelDef> _builtIn;
    private readonly ILevelStore _store;
    private readonly Dictionary<string, LevelData> _data;
    private readonly HashSet<string> _removed;

    public LevelBook(IReadOnlyList<LevelDef> builtIn, ILevelStore store)
    {
        _builtIn = builtIn;
        _store = store;
        var found = store.Load();
        _data = new Dictionary<string, LevelData>(found.Levels, StringComparer.OrdinalIgnoreCase);
        _removed = new HashSet<string>(found.Removed, StringComparer.OrdinalIgnoreCase);
        Unreadable = found.Unreadable;
        Refresh();
    }

    public int BuiltInCount => _builtIn.Count;
    /// <summary>Every level, with the removed and unfinished ones.</summary>
    public IReadOnlyList<LevelEntry> All { get; private set; } = Array.Empty<LevelEntry>();
    /// <summary>The levels that can be played.</summary>
    public IReadOnlyList<LevelEntry> Playable { get; private set; } = Array.Empty<LevelEntry>();
    public IReadOnlyList<string> Unreadable { get; }

    public static string TrekId(int trek) => $"trek-{trek + 1:00}";

    public LevelEntry? Find(string? id) => All.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));

    private void Refresh()
    {
        var old = All.ToDictionary(e => e.Id, StringComparer.OrdinalIgnoreCase);
        LevelEntry Entry(string id, int? trek)
        {
            var data = _data.GetValueOrDefault(id);
            bool removed = trek is not null && _removed.Contains(id);
            return old.TryGetValue(id, out var e) && ReferenceEquals(e.Data, data) && e.IsRemoved == removed
                ? e
                : new LevelEntry(id, trek, trek is { } t ? _builtIn[t] : null, data, removed);
        }
        var list = new List<LevelEntry>();
        for (int i = 0; i < _builtIn.Count; i++) list.Add(Entry(TrekId(i), i));
        var treks = list.Select(e => e.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        list.AddRange(_data.Keys.Where(id => !treks.Contains(id)).OrderBy(id => id, StringComparer.OrdinalIgnoreCase).Select(id => Entry(id, null)));
        All = list;
        Playable = list.Where(e => e.IsPlayable).ToList();
    }

    /// <summary>
    /// Saves a new level (id null) or a new version of one. Returns its id, or null if it could not be saved.
    /// Saving a trek exactly as it originally was brings the original back.
    /// </summary>
    public string? Save(string? id, LevelData level)
    {
        if (Find(id) is { Original: { } original } && LevelText.Write(LevelData.From(original)) == LevelText.Write(level))
            return RestoreOriginal(id!) ? id : null;
        id ??= _store.NewId();
        if (!_store.Save(id, level)) return null;
        _data[id] = level.Clone();
        Refresh();
        return id;
    }

    /// <summary>Hides a built-in trek, or deletes one of the player's own levels for good.</summary>
    public bool Remove(string id)
    {
        if (Find(id) is not { } entry) return false;
        if (!entry.IsOwn) return SetRemoved(id, true);
        if (!_store.Delete(id)) return false;
        _data.Remove(id);
        Refresh();
        return true;
    }

    /// <summary>Puts a removed trek back on the list, with the player's changes if it had any.</summary>
    public bool BringBack(string id) => SetRemoved(id, false);

    private bool SetRemoved(string id, bool removed)
    {
        var next = new HashSet<string>(_removed, StringComparer.OrdinalIgnoreCase);
        if (removed) next.Add(id);
        else next.Remove(id);
        if (!_store.SaveRemoved(next)) return false;
        _removed.Clear();
        _removed.UnionWith(next);
        Refresh();
        return true;
    }

    /// <summary>Drops the player's changes to a built-in trek.</summary>
    public bool RestoreOriginal(string id)
    {
        if (Find(id) is not { IsOwn: false } entry) return false;
        if (entry.IsChanged && !_store.Delete(id)) return false;
        _data.Remove(id);
        Refresh();
        return true;
    }
}
