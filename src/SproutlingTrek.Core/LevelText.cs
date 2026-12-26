using System.Globalization;
using System.Text;
using SproutlingTrek.Core.Graphics;

namespace SproutlingTrek.Core;

/// <summary>
/// Turns a level into a small text file and back. After the settings comes the map, one line per row from the top:
/// "200.280#" is 200 empty pixels and then 280 of earth, and "12*480." is twelve rows that are all the same.
/// </summary>
public static class LevelText
{
    public const string Header = "SPROUTLING TREK LEVEL 1";
    private const string MapLine = "map";

    // in the order of the Material and Theme enums
    private const string MaterialSigns = ".#%=~^";
    private static readonly string[] ThemeNames = { "meadow", "cavern", "frost", "ember" };

    public static string ThemeName(Theme t) => ThemeNames[(int)t];

    private static string JobKey(Skill s) => Skills.Name(s).ToLowerInvariant();

    public static string Write(LevelData d)
    {
        var sb = new StringBuilder();
        void Line(string text) => sb.Append(text).Append("\r\n");
        Line(Header);
        Line("name=" + d.Name);
        Line("tip=" + d.Tip);
        Line("theme=" + ThemeName(d.Theme));
        WritePlay(d, Line);
        return sb.ToString();
    }

    /// <summary>The part of the text that changes how a level plays: all but its name, tip and look.</summary>
    public static string PlayPart(LevelData d)
    {
        var sb = new StringBuilder();
        WritePlay(d, text => sb.Append(text).Append('\n'));
        return sb.ToString();
    }

    private static void WritePlay(LevelData d, Action<string> line)
    {
        line("sproutlings=" + Num(d.Count));
        line("needed=" + Num(d.Needed));
        line("pace=" + Num(d.Pace));
        line("seconds=" + Num(d.TimeSeconds));
        if (d.Entrance is { } pod) line($"pod={Num(pod.X)},{Num(pod.Y)},{(d.EntranceDir < 0 ? "left" : "right")}");
        if (d.Exit is { } door) line($"door={Num(door.X)},{Num(door.Y)}");
        foreach (var s in Skills.All) line(JobKey(s) + "=" + Num(d.Jobs[(int)s]));
        line(MapLine);
        string? last = null;
        int times = 0;
        void Flush()
        {
            if (last is not null) line(times > 1 ? Num(times) + "*" + last : last);
        }
        for (int y = 0; y < d.Map.Height; y++)
        {
            var row = WriteRow(d.Map, y);
            if (row == last)
            {
                times++;
                continue;
            }
            Flush();
            last = row;
            times = 1;
        }
        Flush();
    }

    private static string WriteRow(Terrain t, int y)
    {
        var sb = new StringBuilder();
        for (int x = 0; x < t.Width;)
        {
            var m = t.Get(x, y);
            int start = x;
            while (x < t.Width && t.Get(x, y) == m) x++;
            sb.Append(Num(x - start)).Append(MaterialSigns[(int)m]);
        }
        return sb.ToString();
    }

    private static string Num(int n) => n.ToString(CultureInfo.InvariantCulture);

    private static bool TryNum(ReadOnlySpan<char> text, out int n) =>
        int.TryParse(text, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out n);

    /// <summary>Reads a level. Returns null and says why if the text is damaged. An unfinished level is not damaged.</summary>
    public static LevelData? Read(string text, out string error)
    {
        try
        {
            error = "";
            return Read(text);
        }
        catch (FormatException ex)
        {
            error = ex.Message;
            return null;
        }
    }

    private static LevelData Read(string text)
    {
        var lines = text.Split('\n');
        if (lines[0].Trim() != Header) throw new FormatException("this is not a level file");
        var d = new LevelData();
        int i = 1;
        for (; ; i++)
        {
            if (i >= lines.Length) throw new FormatException("the map is missing");
            var line = lines[i].Trim();
            if (line == MapLine) break;
            if (line.Length > 0) ReadSetting(d, line);
        }
        ReadMap(d.Map, lines.Skip(i + 1));
        return d;
    }

    private static void ReadSetting(LevelData d, string line)
    {
        int equals = line.IndexOf('=');
        if (equals < 0) throw new FormatException("can't read the line \"" + Short(line) + "\"");
        var key = line[..equals].Trim().ToLowerInvariant();
        var value = line[(equals + 1)..].Trim();
        int Ranged(int min, int max) => TryNum(value, out int n) && n >= min && n <= max
            ? n
            : throw new FormatException($"{key} must be a number from {min} to {max}");
        switch (key)
        {
            case "name": d.Name = CleanText(value, LevelData.MaxName); break;
            case "tip": d.Tip = CleanText(value, LevelData.MaxTip); break;
            case "theme":
                int theme = Array.IndexOf(ThemeNames, value.ToLowerInvariant());
                if (theme < 0) throw new FormatException("theme must be one of " + string.Join(", ", ThemeNames));
                d.Theme = (Theme)theme;
                break;
            case "sproutlings": d.Count = Ranged(LevelData.MinCount, LevelData.MaxCount); break;
            case "needed": d.Needed = Ranged(LevelData.MinCount, LevelData.MaxCount); break;
            case "pace": d.Pace = Ranged(LevelData.MinPace, LevelData.MaxPace); break;
            case "seconds": d.TimeSeconds = Ranged(LevelData.MinTime, LevelData.MaxTime); break;
            case "pod":
                var pod = value.Split(',');
                var dir = pod.Length == 3 ? pod[2].Trim().ToLowerInvariant() : "";
                if (dir is not ("left" or "right")) throw new FormatException("pod must look like 60,120,right");
                d.EntranceDir = dir == "left" ? -1 : 1;
                d.Entrance = ReadPlace(pod[0], pod[1], key);
                break;
            case "door":
                var door = value.Split(',');
                if (door.Length != 2) throw new FormatException("door must look like 420,159");
                d.Exit = ReadPlace(door[0], door[1], key);
                break;
            default:
                var job = Array.FindIndex(Skills.All, s => JobKey(s) == key);
                if (job < 0) throw new FormatException("\"" + Short(key) + "\" is not a setting");
                d.Jobs[job] = Ranged(0, LevelData.MaxJobs);
                break;
        }
    }

    private static (int X, int Y) ReadPlace(string x, string y, string what) =>
        TryNum(x, out int px) && TryNum(y, out int py) && px < World.PlayWidth && py < World.PlayHeight && px >= 0 && py >= 0
            ? (px, py)
            : throw new FormatException(what + " is outside the map");

    /// <summary>Keeps text to what the game's letters can show.</summary>
    public static string CleanText(string value, int max)
    {
        var chars = value.Select(c => c == ' ' || PixelFont.Has(c) ? c : '?').Take(max);
        return new string(chars.ToArray()).Trim();
    }

    private static string Short(string s) => s.Length <= 20 ? s : s[..20] + "...";

    private static void ReadMap(Terrain t, IEnumerable<string> lines)
    {
        int y = 0;
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            int times = 1;
            int star = line.IndexOf('*');
            if (star >= 0 && (!TryNum(line.AsSpan(0, star), out times) || times < 1 || times > t.Height))
                throw new FormatException("can't read map row " + (y + 1));
            if (y + times > t.Height) throw new FormatException("the map has too many rows");
            int x = 0;
            for (int at = star + 1; at < line.Length;)
            {
                int start = at;
                while (at < line.Length && char.IsAsciiDigit(line[at])) at++;
                int sign = at < line.Length ? MaterialSigns.IndexOf(line[at]) : -1;
                if (sign < 0 || !TryNum(line.AsSpan(start, at - start), out int run) || run < 1 || run > t.Width - x)
                    throw new FormatException("can't read map row " + (y + 1));
                t.FillRect(x, y, run, times, (Material)sign);
                x += run;
                at++;
            }
            if (x != t.Width) throw new FormatException($"map row {y + 1} is {x} wide, not {t.Width}");
            y += times;
        }
        if (y != t.Height) throw new FormatException($"the map has {y} rows, not {t.Height}");
    }
}
