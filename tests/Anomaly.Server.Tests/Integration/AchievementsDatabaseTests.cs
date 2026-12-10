using System.IO;
using Anomaly.Core.Tg;
using Anomaly.Server.Admin;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The achievements' queries on the server's database: a player's values are written once per key and read back, the scores' high
/// scores and the achievement counts read only achievements, and the progress tables take no other table name.
/// </summary>
public sealed class AchievementsDatabaseTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-achievements-" + Guid.NewGuid().ToString("N"));

    public AchievementsDatabaseTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    [Fact]
    public void The_achievements_round_trip_and_the_counts_read_only_achievements()
    {
        string path = Path.Combine(_folder, "db.sqlite");
        using (var db = new ServerDatabase(path))
        {
            Assert.True(db.SaveAchievementMetadata(new List<AchievementMetadataRow>
            {
                new("Boss Killer", 2, "achievement", "Boss Killer", "x"), new("Tendril Exterminator", 2, "achievement", "Tendril", "x"),
                new("Tendrils Killed", 2, "score", "Tendrils", "x"),
            }));
            Assert.True(db.SaveAchievements(new List<AchievementRow>
            {
                new("bob", "Boss Killer", 1), new("bob", "Tendrils Killed", 4), new("ann", "Tendrils Killed", 9), new("ann", "Boss Killer", 1),
                new("ann", "Tendril Exterminator", 1), new(new string('x', 33), "Boss Killer", 1),
            }));
            // a second save of a key replaces its value
            Assert.True(db.SaveAchievements(new List<AchievementRow> { new("bob", "Tendrils Killed", 6) }));
        }

        using (var db = new ServerDatabase(path))
        {
            Dictionary<string, long?> bob = db.AchievementValues("bob");
            Assert.Equal(2, bob.Count);
            Assert.Equal(6, bob["Tendrils Killed"]);
            Assert.Empty(db.AchievementValues("nobody"));

            Assert.Equal(new[] { ("ann", 9L), ("bob", 6L) }, db.AchievementHighScores("Tendrils Killed").Select(c => (c.Key, c.Value)));
            Assert.Equal(new[] { ("Boss Killer", 2L), ("Tendril Exterminator", 1L) }, db.AchievementTimesAchieved().Select(c => (c.Key, c.Value)));
            Assert.Equal(new[] { ("ann", 2L), ("bob", 1L) }, db.AchievementUnlockLeaders().Select(c => (c.Key, c.Value)));
            Assert.Equal(1, db.AchievementUnlockCount("bob"));
            Assert.Equal(0, db.AchievementUnlockCount("nobody"));
        }
    }

    [Fact]
    public void The_progress_entries_are_kept_once_and_only_in_the_progress_tables()
    {
        using var db = new ServerDatabase(Path.Combine(_folder, "db.sqlite"));
        Assert.True(db.SaveAchievementProgress("fish_progress", new List<(string, string)> { ("bob", "goldfish"), ("bob", "goldfish"), ("bob", "pike") }));
        Assert.True(db.SaveAchievementProgress("fish_progress", new List<(string, string)> { ("bob", "goldfish") }));
        Assert.Equal(new[] { "goldfish", "pike" }, db.AchievementProgress("fish_progress", "bob").OrderBy(e => e));
        Assert.Empty(db.AchievementProgress("pda_themes_progress", "bob"));
        Assert.False(db.SaveAchievementProgress("achievements; DROP TABLE player", new List<(string, string)> { ("bob", "x") }));
        Assert.Null(db.AchievementProgress("player", "bob"));
    }
}
