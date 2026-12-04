using System.Reflection;
using ChestCounter;

// Small self-checks run by CI before every build: the hardened updater and the match detail of the report.
// (Replay parsing itself is not tested here: real replays contain other people's names, so none is committed.)
L.Set("en");
var fail = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) fail++; }

// ---------- updater ----------
var parse = typeof(Updater).GetMethod("Parse", BindingFlags.NonPublic | BindingFlags.Static)!;
string Release(string tag, string url, string digest) => $$"""
    {"tag_name":"{{tag}}","draft":false,"prerelease":false,"html_url":"https://github.com/x","assets":[{"name":"ChestCounter.exe","size":123,"digest":{{digest}},"browser_download_url":"{{url}}"}]}
    """;
object Parse(string json) => parse.Invoke(null, new object[] { json });
var own = $"https://github.com/{AppInfo.Repo}/releases/download/v99.0.0/ChestCounter.exe";
Check("repo is JadeSCRIPTZ/Fortnite-ChestCounter", AppInfo.Repo == "JadeSCRIPTZ/Fortnite-ChestCounter");
Check("newer release from own repo accepted", Parse(Release("v99.0.0", own, "\"sha256:abcd\"")) != null);
Check("asset from the original author's repo rejected", Parse(Release("v99.0.0", own.Replace("JadeSCRIPTZ", "LED-N"), "\"sha256:abcd\"")) == null);
Check("asset from another host rejected", Parse(Release("v99.0.0", "https://evil.example/ChestCounter.exe", "\"sha256:abcd\"")) == null);
Check("look-alike repository name rejected", Parse(Release("v99.0.0", $"https://github.com/{AppInfo.Repo}-evil/releases/download/v99/ChestCounter.exe", "\"sha256:abcd\"")) == null);
Check("same or older version ignored", Parse(Release("v0.0.1", own, "\"sha256:abcd\"")) == null);
Check("update check is off by default", new Config().UpdateMode == "off");
Environment.SetEnvironmentVariable("CHESTCOUNTER_UPDATE_API", "https://evil.example/api");
var api = (string)typeof(Updater).GetProperty("ApiUrl", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null);
Check("environment variable cannot redirect the update endpoint", api.StartsWith("https://api.github.com/repos/JadeSCRIPTZ/"));

// ---------- match detail in the report ----------
PlayerChestStats P(string name, int chests, bool me = false, bool team = false, int destroyed = 0) => new()
{
    Name = name, IsMe = me, IsTeammate = team, ChestsOpened = chests, ChestsDestroyed = destroyed,
    Kinds = chests > 0 ? new() { [ChestKinds.Normal] = chests } : new(),
};
var evil = "<img src=x onerror=alert(1)>";
var match = new MatchRecord
{
    SessionId = "t-1", ReplayFile = "t.replay", PlayerName = "Me", EpicId = "e1", MatchStartUtc = DateTime.UtcNow.AddHours(-1),
    Playlist = "Playlist_DefaultSquad", GameVersion = "++Fortnite+Release-42.00", Placement = 3, TotalPlayers = 100, ChestsOpened = 5,
    Chests = { new ChestRecord { TimeSeconds = 90, Kind = ChestKinds.Normal, Items = { "WID_Shotgun_Standard_Athena_UC", "WID_Hook_Gun_VR_Ore_T03", "WadsItemData" } } },
    TeamChests = { new TeamChestCount { Name = "Mate1", Chests = 13, Destroyed = 2 }, new TeamChestCount { Name = "Mate2", Chests = 0 } },
    TeamChestsOpened = 13,
    Players = new()
    {
        P("Me", 5, me: true), P("Mate1", 13, team: true, destroyed: 2), P("Mate2", 0, team: true),
        P(evil, 3), P("Other", 2), P("</script><script>alert(2)</script>", 1), P("=HYPERLINK(\"http://x\")", 1), P("semi;colon", 1),
    },
};
Check("SquadOpened = you + teammates", match.SquadOpened == 18);
var config = new Config();
var data = new TrackerData(); data.Matches.Add(match);
var html = ReportWriter.Report(config, Profiles.View(data, config), Profiles.List(data));
Check("detail shows the team total", html.Contains("<b>18 chests</b>"));
Check("detail lists teammates and the other players", html.Contains("Mate1") && html.Contains("Mate2") && html.Contains("Other"));
Check("a player name can not inject HTML", !html.Contains(evil) && html.Contains("&lt;img src=x onerror=alert(1)&gt;"));
Check("item names are cleaned (no ItemData suffix)", html.Contains("Wads") && !html.Contains("WadsItemData"));
Check("script keeps the details open across reloads", html.Contains("sessionStorage") && html.Contains("<noscript>"));

// ---------- seasons ----------
Check("version string -> season number", Seasons.Major("++Fortnite+Release-42.00") == 42 && Seasons.Major("++Fortnite+Release-11.31") == 11 && Seasons.Major(null) == null);
Check("v42 = Chapter 7 Season 4", Seasons.Label(42) == "Chapter 7 · Season 4");
Check("v21 = Chapter 3 Season 3", Seasons.Label(21) == "Chapter 3 · Season 3");
Check("v32 = Chapter 2 Remix, v11 = Chapter 2 Season 1", Seasons.Label(32) == "Chapter 2 · Remix" && Seasons.Label(11) == "Chapter 2 · Season 1");
Check("a version newer than the table still gets a label", Seasons.Label(99) == "Season v99");

// ---------- loot rarity ----------
Check("rarity from item ids", Loot.RarityCode("WID_Hook_Gun_VR_Ore_T03") == "vr" && Loot.RarityCode("WID_Shotgun_MusterPump_Athena_UC") == "uc" && Loot.RarityCode("Athena_SilverBlazer_Mini_UC") == "uc");
Check("items without rarity have none", Loot.RarityCode("WID_Paprika_Bandage") == null && Loot.RarityCode("AthenaAmmoDataBulletsLight") == null && Loot.RarityCode("Athena_WadsItemData") == null);
Check("item names lose rarity and tier tokens", Loot.Name("WID_Hook_Gun_VR_Ore_T03") == "Hook Gun Ore" && Loot.Name("WID_Shotgun_MusterPump_Athena_UC") == "Shotgun MusterPump");
Check("the report shows rarity dots", html.Contains("r-vr") && html.Contains("Epic"));

// ---------- seasons / mode / teammates / search in the report ----------
Check("report has the season table", html.Contains("By season") && html.Contains("Chapter 7 &#183; Season 4") && html.Contains(">v42<"));
Check("report has the teammates table", html.Contains("Who you play with") && html.Contains("Mate1"));
Check("report has the player search", html.Contains("id=\"psearch\"") && html.Contains("id=\"pdata\""));
Check("a name can not close the embedded data script", !html.Contains("</script><script>alert(2)"));
Check("hostile names are escaped in the embedded data", html.Contains("\\u003C/script\\u003E"));

// ---------- players.csv ----------
var pcsv = ReportWriter.PlayersCsv(data);
var plines = pcsv.Split('\n', StringSplitOptions.RemoveEmptyEntries);
Check("players.csv header and one row per player", plines[0].StartsWith("date;mode;file;player;role;chests") && plines.Length == 1 + match.Players.Count);
Check("players.csv neutralizes formulas and quotes separators", pcsv.Contains("\"'=HYPERLINK(\"\"http://x\"\")\"") && pcsv.Contains("\"semi;colon\""));
Check("players.csv roles", pcsv.Contains(";you;5;") && pcsv.Contains(";team;13;") && pcsv.Contains(";other;2;"));

var csv = ReportWriter.Csv(data);
Check("csv has the teammates column", csv.Split('\n')[0].Contains("teammate_chests") && csv.Contains(";5;13;"));
var old = new MatchRecord { SessionId = "t-0", ReplayFile = "o.replay", PlayerName = "Me", EpicId = "e1", MatchStartUtc = DateTime.UtcNow.AddDays(-3), Playlist = "Playlist_DefaultSolo", ChestsOpened = 1 };
data.Matches.Add(old);
var html2 = ReportWriter.Report(config, Profiles.View(data, config), Profiles.List(data));
Check("a match without player data still renders", html2.Contains("Player details not available"));


// ---------- links and the window ----------
Check("web links are allowed", SafeLinks.IsWebLink("https://github.com/JadeSCRIPTZ/Fortnite-ChestCounter") && SafeLinks.IsWebLink("http://example.com/x"));
Check("files, programs and system protocols are not", !SafeLinks.IsWebLink("file:///C:/Windows/System32/calc.exe") && !SafeLinks.IsWebLink("ms-msdt:/id PCWDiagnostic")
    && !SafeLinks.IsWebLink("search-ms:query=x") && !SafeLinks.IsWebLink("javascript:alert(1)") && !SafeLinks.IsWebLink("calc.exe") && !SafeLinks.IsWebLink("\\\\server\\share\\x.exe") && !SafeLinks.IsWebLink(null));
Check("a web link with a password in it is refused", !SafeLinks.IsWebLink("https://user:pass@example.com/"));
Check("the window stays on the counter's own page", SafeLinks.IsOwnPage("http://127.0.0.1:47613/?t=abc&w=1", "http://127.0.0.1:47613/?t=abc&w=1")
    && !SafeLinks.IsOwnPage("http://127.0.0.1:47614/", "http://127.0.0.1:47613/?t=abc") && !SafeLinks.IsOwnPage("https://evil.example/", "http://127.0.0.1:47613/")
    && !SafeLinks.IsOwnPage("http://127.0.0.1.evil.example:47613/", "http://127.0.0.1:47613/") && !SafeLinks.IsOwnPage("file:///C:/x.html", "http://127.0.0.1:47613/"));

var page = GuiPage.Html("tok");
Check("a notice's link and id never become JavaScript", !page.Contains("window.open('${esc(n.link)}'") && !page.Contains("dismissNotice','${esc(n.id)}'")
    && page.Contains("data-link=") && page.Contains("openLink(this)"));

// ---------- no outside address chosen by the environment or by the content ----------
Environment.SetEnvironmentVariable("CHESTCOUNTER_CONTENT_URL", "https://evil.example/c.json");
var remoteUrl = (string)typeof(TreasureCatalog).GetProperty("RemoteUrl", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null);
Check("content.json comes from this repository, whatever the environment says", remoteUrl.StartsWith("https://raw.githubusercontent.com/JadeSCRIPTZ/Fortnite-ChestCounter/"));

// ---------- the treasure pictures are built into the exe (no download needed) ----------
var pictures = Path.Combine(Path.GetTempPath(), "cc-selftest-" + Guid.NewGuid().ToString("N"));
TreasureImages.Folder = pictures;
Check("pictures are missing before they are unpacked", TreasureImages.Missing());
TreasureImages.EnsureBundled();
Check("the built-in pictures cover every picture of the catalog", !TreasureImages.Missing());
var webps = Directory.Exists(pictures) ? Directory.GetFiles(pictures, "*.webp") : Array.Empty<string>();
Check("the unpacked pictures are valid WebP", webps.Length >= 10 && webps.All(f => { var b = File.ReadAllBytes(f); return b.Length > 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P'; }));
try { Directory.Delete(pictures, true); } catch { }

// ---------- Power Rankings list (pr.csv) ----------
var prDir = Path.Combine(Path.GetTempPath(), "cc-pr-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(prDir);
PowerRankings.Folder = prDir;
Check("no pr.csv: no player is known", PowerRankings.Count == 0 && PowerRankings.Lookup(null, "Zed") == null);
File.WriteAllText(Path.Combine(prDir, "pr.csv"), "Zed;777\n");
Check("pr.csv is read from the data folder", PowerRankings.Lookup(null, "zed") is { Pr: 777 });
File.WriteAllText(Path.Combine(prDir, "pr.csv"), "Zed;888\n");
File.SetLastWriteTimeUtc(Path.Combine(prDir, "pr.csv"), DateTime.UtcNow.AddMinutes(1));
Check("a changed pr.csv is read again", PowerRankings.Lookup(null, "zed") is { Pr: 888 });
try { Directory.Delete(prDir, true); } catch { }
PowerRankings.Folder = null;

PowerRankings.LoadLines(new[]
{
    "# a comment", "id;name;pr", "8A3FC4305C9F480C99B6B67360792B70;Alice;12,345", "0bdac5e5-8f31-4737-ab52-f384e76f2c03;Bob;9000",
    "Carol;9000", "dave,15000", "\"Eve; the best\";20 000", "this line has no number", "",
});
Check("PR list: by account id, whatever the dashes and the case", PowerRankings.Lookup("8a3fc4305c9f480c99b6b67360792b70", null) is { Pr: 12345 } && PowerRankings.Lookup("0BDAC5E58F314737AB52F384E76F2C03", null) is { Pr: 9000 });
Check("PR list: by name (any case), separators and thousands", PowerRankings.Lookup(null, "carol") is { Pr: 9000 } && PowerRankings.Lookup(null, "Eve; the best") is { Pr: 20000 } && PowerRankings.Lookup(null, "DAVE") is { Pr: 15000 });
Check("PR list: positions by PR, equal PRs share one", PowerRankings.Lookup(null, "Eve; the best")!.Value.Position == 1 && PowerRankings.Lookup(null, "dave")!.Value.Position == 2
    && PowerRankings.Lookup(null, "Alice")!.Value.Position == 3 && PowerRankings.Lookup(null, "Bob")!.Value.Position == 4 && PowerRankings.Lookup(null, "Carol")!.Value.Position == 4);
Check("PR list: unknown players, header and comment lines are not players", PowerRankings.Lookup("00000000000000000000000000000000", "Nobody") == null && PowerRankings.Lookup(null, "id") == null && PowerRankings.Lookup(null, "a comment") == null);

// ---------- eliminations and lobby in the report ----------
var victimId = "A8D240EB1111111111111111111111AA";
match.EliminationList.Add(new EliminationRecord { Seconds = 425, Name = "Victim", Id = victimId, Eliminated = true });
match.EliminationList.Add(new EliminationRecord { Seconds = 500, Name = evil, Id = "B" + new string('2', 31), Eliminated = false });
match.EliminationList.Add(new EliminationRecord { Seconds = 530, Name = "Bot", IsBot = true, Eliminated = true });
match.EliminatedBy = new EliminationRecord { Seconds = 874, Name = "Killer", Id = "C" + new string('3', 31), Eliminated = true };
match.Lobby = new()
{
    new LobbyPlayer { Id = "8A3FC4305C9F480C99B6B67360792B70", Name = "Alice", Place = 1, Kills = 9 },
    new LobbyPlayer { Id = victimId, Name = "Victim", Place = 5, Kills = 1 },
    new LobbyPlayer { Id = "D" + new string('4', 31), Name = "Quiet", Place = 30, Kills = 0 },
};
PowerRankings.LoadLines(new[] { victimId + ";Victim;30000", "8A3FC4305C9F480C99B6B67360792B70;Alice;12345" });
var data3 = new TrackerData(); data3.Matches.Add(match);
var html3 = ReportWriter.Report(config, Profiles.View(data3, config), Profiles.List(data3));
Check("the match detail lists your eliminations (the bot included, knocks apart)", html3.Contains("<h3>Eliminations (2)</h3>") && html3.Contains("knocked") && html3.Contains(">bot<"));
Check("a victim's PR shows next to their name", html3.Contains("PR 30,000 · #1"));
Check("who eliminated you is shown", html3.Contains("Eliminated by <b>Killer</b>"));
Check("the lobby shows the highest PR first, with who you eliminated", html3.Contains("Highest PR in this lobby") && html3.IndexOf("Victim") < html3.IndexOf("Alice") && html3.Contains("eliminated by you"));
Check("a player name can not inject HTML in the eliminations", !html3.Contains(evil));
Check("the lists across matches (players you eliminated, highest PR met)", html3.Contains("Players you eliminated") && html3.Contains("Highest PR you met in your matches"));
PowerRankings.LoadLines(Array.Empty<string>());
var html4 = ReportWriter.Report(config, Profiles.View(data3, config), Profiles.List(data3));
Check("without a PR list: a hint, and the lobby falls back to most eliminations", html4.Contains("No PR list loaded") && html4.Contains("pr.csv") && html4.Contains("Most eliminations in this lobby") && !html4.Contains("Highest PR you met"));

// ---------- release notes ("What's new" shown by the app) ----------
foreach (var lang in new[] { "en", "fr", "es" })
{
    Check($"embedded release notes give a What's new list ({lang})", ReleaseNotes.WhatsNew(ReleaseNotes.Embedded, lang).Count >= 1);
}
Check("release notes still parse with the SHA-256 section the workflow appends",
    ReleaseNotes.WhatsNew((ReleaseNotes.Embedded ?? "") + "\n\n---\nSHA-256 of ChestCounter.exe: abc\n\nOlder versions stay available in the Releases list.\n", "en").Count >= 1);

Console.WriteLine(fail == 0 ? "ALL OK" : $"{fail} FAILED");
return fail;
