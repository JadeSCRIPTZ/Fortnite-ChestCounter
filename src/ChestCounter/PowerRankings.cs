using System.Globalization;

namespace ChestCounter;

/// <summary>
/// Power Rankings (PR) of players, read from a list the player puts in the data folder (<c>pr.csv</c>). The list can come from any
/// source (a leaderboard export, a spreadsheet, a few names typed by hand): the counter never sends the names of the players it
/// sees anywhere. One player per line, separated by ';', tab or ','. A line has the player's Epic account id (32 hex digits, with
/// or without dashes) and/or the display name, and the PR as the last number of the line. Lines that start with # are ignored,
/// and so is a header line (a line without a number).
/// </summary>
public static class PowerRankings
{
    public const string FileName = "pr.csv";

    /// <summary>A player of the list. <see cref="Position"/> is 1 for the highest PR of the list (equal PRs share a position).</summary>
    public readonly record struct Entry(string? Id, string Name, double Pr, int Position);

    /// <summary>The folder that holds <c>pr.csv</c> (the counter's data folder).</summary>
    public static string? Folder { get; set; }

    private static Dictionary<string, Entry> _byId = new();
    private static Dictionary<string, Entry> _byName = new(StringComparer.OrdinalIgnoreCase);
    private static string? _loadedPath;
    private static DateTime _loadedStamp;
    private static readonly object Gate = new();

    /// <summary>Number of players of the list.</summary>
    public static int Count
    {
        get
        {
            EnsureLoaded();
            lock (Gate)
            {
                return _byId.Count > 0 || _byName.Count > 0 ? Math.Max(_byId.Count, _byName.Count) : 0;
            }
        }
    }

    /// <summary>The PR of a player: by account id when the list has it, else by display name. Null when the list does not know the player.</summary>
    public static Entry? Lookup(string? id, string? name)
    {
        EnsureLoaded();
        lock (Gate)
        {
            if (NormalizeId(id) is { } key && _byId.TryGetValue(key, out var byId))
            {
                return byId;
            }
            if (!string.IsNullOrWhiteSpace(name) && _byName.TryGetValue(name.Trim(), out var byName))
            {
                return byName;
            }
            return null;
        }
    }

    /// <summary>"PR 12,345 · #87" as a small badge (HTML), empty when the player is not in the list.</summary>
    public static string Badge(string? id, string? name)
    {
        if (Lookup(id, name) is not { } e)
        {
            return "";
        }
        return $"<span class=\"pr\" title=\"{System.Net.WebUtility.HtmlEncode(L.T("Position dans ta liste PR", "Position in your PR list", "Posición en tu lista de PR"))}\">PR {e.Pr.ToString("N0", CultureInfo.GetCultureInfo("en-US"))} · #{e.Position}</span>";
    }

    /// <summary>Loads a list from lines (used by the tests). Replaces the list in memory; a pr.csv in the data folder, if there is one, wins again as soon as it changes.</summary>
    public static void LoadLines(IEnumerable<string> lines)
    {
        Apply(lines);
        lock (Gate)
        {
            _loadedPath = Folder == null ? null : Path.Combine(Folder, FileName);
            _loadedStamp = default;
        }
    }

    private static void Apply(IEnumerable<string> lines)
    {
        var parsed = new List<(string? Id, string Name, double Pr)>();
        foreach (var raw in lines)
        {
            if (TryParseLine(raw, out var id, out var name, out var pr))
            {
                parsed.Add((id, name, pr));
            }
        }

        // Position: 1 for the highest PR; equal PRs share the position.
        var positions = new Dictionary<double, int>();
        var rank = 0;
        foreach (var pr in parsed.Select(p => p.Pr).OrderByDescending(p => p).Distinct())
        {
            positions[pr] = ++rank;
        }

        var byId = new Dictionary<string, Entry>();
        var byName = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, name, pr) in parsed)
        {
            var entry = new Entry(id, name, pr, positions[pr]);
            if (id != null)
            {
                byId[id] = entry;
            }
            if (name.Length > 0)
            {
                byName[name] = entry;
            }
        }
        lock (Gate)
        {
            _byId = byId;
            _byName = byName;
        }
    }

    /// <summary>The account id as the replays write it: 32 hex digits, upper case, no dashes. Null when it is not one.</summary>
    public static string? NormalizeId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }
        var s = id.Trim().Replace("-", "");
        return s.Length == 32 && s.All(Uri.IsHexDigit) ? s.ToUpperInvariant() : null;
    }

    private static void EnsureLoaded()
    {
        var path = Folder == null ? null : Path.Combine(Folder, FileName);
        DateTime stamp = default;
        try
        {
            if (path != null && File.Exists(path))
            {
                stamp = File.GetLastWriteTimeUtc(path);
            }
        }
        catch
        {
            path = null;
        }

        lock (Gate)
        {
            if (path == _loadedPath && stamp == _loadedStamp && path != null)
            {
                return; // unchanged since the last read
            }
            if (path == null || stamp == default)
            {
                if (_loadedPath == path && _loadedStamp == default)
                {
                    return;
                }
                _loadedPath = path;
                _loadedStamp = default;
                _byId = new();
                _byName = new(StringComparer.OrdinalIgnoreCase);
                return;
            }
            _loadedPath = path;
            _loadedStamp = stamp;
        }

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            var lines = new List<string>();
            while (reader.ReadLine() is { } line && lines.Count < 200_000)
            {
                lines.Add(line);
            }
            Apply(lines);
        }
        catch
        {
            // a file being written or unreadable: the next report reads it again
            lock (Gate)
            {
                _loadedStamp = default;
            }
        }
    }

    private static bool TryParseLine(string? raw, out string? id, out string name, out double pr)
    {
        id = null;
        name = "";
        pr = 0;
        var line = raw?.Trim().TrimStart('\uFEFF');
        if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
        {
            return false;
        }

        var fields = Split(line, line.Contains('\t') ? '\t' : line.Contains(';') ? ';' : ',');
        // PR: the last field that is a number
        var prIndex = -1;
        for (var i = fields.Count - 1; i >= 0; i--)
        {
            if (TryParsePr(fields[i], out pr))
            {
                prIndex = i;
                break;
            }
        }
        if (prIndex < 0)
        {
            return false; // header line, or not a line of the list
        }

        for (var i = 0; i < fields.Count; i++)
        {
            if (i == prIndex || fields[i].Length == 0)
            {
                continue;
            }
            if (id == null && NormalizeId(fields[i]) is { } found)
            {
                id = found;
            }
            else if (name.Length == 0 && !double.TryParse(fields[i], NumberStyles.Any, CultureInfo.InvariantCulture, out _))
            {
                name = fields[i].Length > 64 ? fields[i][..64] : fields[i];
            }
        }
        return id != null || name.Length > 0;
    }

    private static bool TryParsePr(string field, out double pr)
    {
        pr = 0;
        var s = field.Trim().Replace("\u00A0", " ").Replace("\u202F", " ");
        if (s.Length == 0)
        {
            return false;
        }
        // thousands groups ("12,345", "12.345", "12 345") are integers; anything else is read as an invariant number
        if (System.Text.RegularExpressions.Regex.IsMatch(s, @"^\d{1,3}([.,\s]\d{3})+$"))
        {
            s = new string(s.Where(char.IsDigit).ToArray());
        }
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out pr) && pr >= 0 && pr < 1e9;
    }

    private static List<string> Split(string line, char separator)
    {
        var fields = new List<string>();
        var current = new System.Text.StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    quoted = !quoted;
                }
            }
            else if (c == separator && !quoted)
            {
                fields.Add(current.ToString().Trim());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }
        fields.Add(current.ToString().Trim());
        return fields;
    }
}
