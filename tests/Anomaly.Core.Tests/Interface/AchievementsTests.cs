using System.Reflection;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Interface;

/// <summary>
/// The achievements (SSachievements, the awards and the achievement data) on a database: the subsystem loads the awards and writes
/// their metadata, a player's data loads what the database holds, an achievement unlocks once with its line and the chosen sound, a
/// score adds up and reads its high scores, a progress score keeps its entries, and the round's save writes what changed. Without a
/// database the achievements are off, as in tg.
/// </summary>
public class AchievementsTests
{
    private static AudioRoom Room(ulong seed, AchievementsDb db, out Feed feed)
    {
        var r = new AudioRoom(9, 9, seed: seed, configure: db == null ? null : w => AdminSqlSeam.Install(w, db.Proxy));
        feed = new Feed();
        PresentationSinks.Of(r.World).Messages = feed;
        return r;
    }

    [Fact]
    public void WithoutADatabaseTheAchievementsAreOffAndAnAwardDoesNothing()
    {
        AudioRoom r = Room(19000, null, out Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Assert.False(r.In(() => Dm.truthy(SSachievements.achievements_enabled)));
        r.In(() => bob.client.give_award(typeof(datum_award_achievement_boss_tendril_exterminator), bob));
        r.Step();
        Assert.Null(r.In(() => bob.client.get_award_status(typeof(datum_award_achievement_boss_tendril_exterminator))));
        Assert.False(feed.Any("Achievement unlocked"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheSubsystemLoadsTheAwardsAndBringsTheirMetadataUpToDate()
    {
        var db = new AchievementsDb();
        db.Metadata["Tendril Exterminator"] = 1; // older than the award's version 2
        AudioRoom r = Room(19001, db, out _);
        Assert.True(r.In(() => Dm.truthy(SSachievements.achievements_enabled)));
        Assert.True(r.In(() => SSachievements.awards[typeof(datum_award_achievement_boss_tendril_exterminator)] is datum_award_achievement));
        Assert.True(r.In(() => SSachievements.scores[typeof(datum_award_score_achievements_score)] is datum_award_score));
        // abstract types (no database id) are not made
        Assert.Null(r.In(() => SSachievements.awards[typeof(datum_award_achievement_boss)]));
        Assert.Equal(2, db.Metadata["Tendril Exterminator"]);
        Assert.Equal("achievement", db.MetadataType["Tendril Exterminator"]);
        Assert.Equal("score", db.MetadataType["Achievements Score"]);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnAchievementUnlocksOnceWithItsLineAndSoundAndIsSavedOnce()
    {
        var db = new AchievementsDb();
        AudioRoom r = Room(19002, db, out Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Type tendril = typeof(datum_award_achievement_boss_tendril_exterminator);
        Assert.Equal(FALSE, r.In(() => bob.client.get_award_status(tendril)));

        r.In(() => bob.client.give_award(tendril, bob));
        r.In(() => bob.client.give_award(tendril, bob));
        r.Step();

        Assert.Equal(TRUE, r.In(() => bob.client.get_award_status(tendril)));
        Assert.Single(feed.Chat, c => c.Html.Contains("Achievement unlocked: Tendril Exterminator!", StringComparison.Ordinal));
        Assert.Single(r.Sounds.Heard, s => s.File != null && s.File.EndsWith("glockenspiel_ping.ogg", StringComparison.Ordinal) && s.Volume == 70);
        Assert.Equal(1, r.In(() => GLOB.achievements_unlocked.len));
        Assert.Equal("bob", r.In(() => Dm.str((GLOB.achievements_unlocked[1] as datum_achievement_report).winner_key)));
        Assert.Equal(1, r.In(() => (SSachievements.awards[tendril] as datum_award_achievement).times_achieved));
        Assert.Same(r.In(() => SSachievements.awards[tendril]), r.In(() => SSachievements.most_unlocked_achievement));

        r.In(() => Waiting.Detach(SSachievements.save_achievements_to_db()));
        r.Step();
        Assert.Equal(1L, db.Values[("bob", "Tendril Exterminator")]);
        Assert.Single(db.Values, v => v.Key.Ckey == "bob");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheChosenSoundPlaysAndDisabledPlaysNone()
    {
        var db = new AchievementsDb();
        AudioRoom r = Room(19003, db, out Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.In(() => bob.client.prefs.write_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_choiced_sound_achievement)], CHEEVO_SOUND_TADA));
        r.In(() => bob.client.give_award(typeof(datum_award_achievement_boss_tendril_exterminator), bob));
        r.Step();
        Assert.Contains(r.Sounds.Heard, s => s.File != null && s.File.EndsWith("tada_fanfare.ogg", StringComparison.Ordinal) && s.Volume == 30);

        r.Sounds.Heard.Clear();
        r.In(() => bob.client.prefs.write_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_choiced_sound_achievement)], CHEEVO_SOUND_OFF));
        r.In(() => bob.client.give_award(typeof(datum_award_achievement_boss_boss_killer), bob));
        r.Step();
        Assert.True(feed.Any("Achievement unlocked: Boss Killer!"));
        Assert.DoesNotContain(r.Sounds.Heard, s => s.File != null && s.File.Contains("achievement", StringComparison.Ordinal));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ThePlayersDataLoadsWhatTheDatabaseHoldsAndAScoreAddsUp()
    {
        var db = new AchievementsDb();
        db.Values[("bob", "Tendril Exterminator")] = 1;
        db.Values[("bob", "Tendrils Killed")] = 4;
        db.Values[("ann", "Tendrils Killed")] = 9;
        AudioRoom r = Room(19004, db, out _);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Type score = typeof(datum_award_score_tendril_score);

        Assert.Equal(TRUE, r.In(() => bob.client.get_award_status(typeof(datum_award_achievement_boss_tendril_exterminator))));
        Assert.Equal(4f, Dm.num(r.In(() => bob.client.get_award_status(score))));
        // the high scores were read when the score was made, the best first
        DmList high = r.In(() => (SSachievements.scores[score] as datum_award_score).high_scores);
        Assert.Equal("ann", r.In(() => Dm.str((high[1] as DmList)["ckey"])));
        Assert.Equal(9f, r.In(() => Dm.num((high[1] as DmList)["value"])));

        r.In(() => bob.client.give_award(score, bob, 3));
        r.In(() => bob.client.give_award(score, bob));
        r.Step();
        Assert.Equal(8f, Dm.num(r.In(() => bob.client.get_award_status(score))));

        r.In(() => Waiting.Detach(SSachievements.save_achievements_to_db()));
        r.Step();
        Assert.Equal(8L, db.Values[("bob", "Tendrils Killed")]);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AProgressScoreKeepsItsEntriesAndSavesTheNewOnes()
    {
        var db = new AchievementsDb();
        db.Progress.Add(("pda_themes_progress", "bob", "ntos_lightmode"));
        AudioRoom r = Room(19005, db, out Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Type themes = typeof(datum_award_score_progress_pda_themes);
        string other = r.In(() => Dm.str(Dm.initial(typeof(datum_computer_file_program_maintenance_theme_cat), (datum_computer_file_program_maintenance_theme p) => p.theme_id)));

        Assert.Contains("ntos_lightmode", r.In(() => Dm.each(bob.client.get_award_status(themes) as DmList).Select(o => Dm.str(o)).ToList()));
        r.In(() => bob.client.give_award(themes, bob, other, "Cat"));
        r.In(() => bob.client.give_award(themes, bob, other, "Cat"));
        r.Step();
        Assert.Single(feed.Chat, c => c.Html.Contains("New PDA theme unlocked : <B>Cat!</B>", StringComparison.Ordinal));
        // the progress sound is the chosen one at half its volume
        Assert.Single(r.Sounds.Heard, s => s.File != null && s.File.EndsWith("glockenspiel_ping.ogg", StringComparison.Ordinal) && s.Volume == 35);
        Assert.Equal(2, r.In(() => (bob.client.get_award_status(themes) as DmList).len));

        r.In(() => Waiting.Detach(SSachievements.save_achievements_to_db()));
        r.Step();
        Assert.Equal(2L, db.Values[("bob", "PDA Themes")]);
        r.AssertNoRuntimes();
    }

    internal sealed class Feed : IMessageSink
    {
        public List<(object Target, string Html)> Chat { get; } = new();

        void IMessageSink.Chat(object target, DmList message) => Chat.Add((target, Dm.str(message?["html"])));

        public void Output(object target, string text) { }

        public void Balloon(object viewer, object atom, string text) { }

        public bool Any(string text) => Chat.Any(c => c.Html != null && c.Html.Contains(text, StringComparison.Ordinal));
    }
}

/// <summary>
/// The achievements' tables of a test database in memory: the achievements' queries of <see cref="IAdminSql"/> answered as the
/// server's SQLite answers them; every other query answers nothing (a world without that table).
/// </summary>
public class AchievementsDb
{
    public Dictionary<string, long> Metadata { get; } = new();
    public Dictionary<string, string> MetadataType { get; } = new();
    public Dictionary<(string Ckey, string Key), long?> Values { get; } = new();
    public List<(string Table, string Ckey, string Entry)> Progress { get; } = new();

    public IAdminSql Proxy { get; }

    public AchievementsDb()
    {
        Proxy = DispatchProxy.Create<IAdminSql, Dispatch>();
        ((Dispatch)Proxy).Db = this;
    }

    private bool IsAchievement(string key) => MetadataType.TryGetValue(key, out string type) && type == "achievement";

    private object Answer(string name, object[] a) => name switch
    {
        nameof(IAdminSql.AchievementVersions) => new Dictionary<string, long>(Metadata),
        nameof(IAdminSql.SaveAchievementMetadata) => SaveMetadata((IReadOnlyList<AchievementMetadataRow>)a[0]),
        nameof(IAdminSql.AchievementValues) => Values.Where(v => v.Key.Ckey == (string)a[0]).ToDictionary(v => v.Key.Key, v => v.Value),
        nameof(IAdminSql.SaveAchievements) => SaveValues((IReadOnlyList<AchievementRow>)a[0]),
        nameof(IAdminSql.AchievementTimesAchieved) => Values.Where(v => IsAchievement(v.Key.Key)).GroupBy(v => v.Key.Key)
            .Select(g => new AchievementCount(g.Key, g.Count())).OrderByDescending(c => c.Value).ToList(),
        nameof(IAdminSql.AchievementHighScores) => Values.Where(v => v.Key.Key == (string)a[0]).OrderByDescending(v => v.Value)
            .Take(50).Select(v => new AchievementCount(v.Key.Ckey, v.Value ?? 0)).ToList(),
        nameof(IAdminSql.AchievementUnlockLeaders) => Values.Where(v => IsAchievement(v.Key.Key)).GroupBy(v => v.Key.Ckey)
            .Select(g => new AchievementCount(g.Key, g.Count())).OrderByDescending(c => c.Value).Take(50).ToList(),
        nameof(IAdminSql.AchievementUnlockCount) => (long?)Values.Count(v => v.Key.Ckey == (string)a[0] && IsAchievement(v.Key.Key)),
        nameof(IAdminSql.AchievementProgress) => Progress.Where(p => p.Table == (string)a[0] && p.Ckey == (string)a[1]).Select(p => p.Entry).ToList(),
        nameof(IAdminSql.SaveAchievementProgress) => SaveProgress((string)a[0], (IReadOnlyList<(string Ckey, string Entry)>)a[1]),
        _ => null,
    };

    private bool SaveMetadata(IReadOnlyList<AchievementMetadataRow> rows)
    {
        foreach (AchievementMetadataRow row in rows)
        {
            Metadata[row.Key] = row.Version;
            MetadataType[row.Key] = row.Type;
        }
        return true;
    }

    private bool SaveValues(IReadOnlyList<AchievementRow> rows)
    {
        foreach (AchievementRow row in rows)
            Values[(row.Ckey, row.Key)] = row.Value;
        return true;
    }

    private bool SaveProgress(string table, IReadOnlyList<(string Ckey, string Entry)> rows)
    {
        foreach ((string ckey, string entry) in rows)
            if (!Progress.Contains((table, ckey, entry)))
                Progress.Add((table, ckey, entry));
        return true;
    }

    public class Dispatch : DispatchProxy
    {
        internal AchievementsDb Db;

        protected override object Invoke(MethodInfo targetMethod, object[] args)
        {
            object answer = Db.Answer(targetMethod.Name, args);
            if (answer == null && targetMethod.ReturnType.IsValueType && Nullable.GetUnderlyingType(targetMethod.ReturnType) == null)
                return Activator.CreateInstance(targetMethod.ReturnType);
            return answer;
        }
    }
}
