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
/// The achievements' readers and the round end: the achievements' report names who earned what, the cook's service award adds the
/// restaurant's new income to the tourist score, a paraplegic with 5,000 hardcore random points gets the gold wheelchair, and a PDA
/// gets back the themes its owner found in earlier rounds.
/// </summary>
public class AchievementsRoundEndTests
{
    private static AudioRoom Room(ulong seed, AchievementsDb db)
        => new AudioRoom(9, 9, seed: seed, configure: w => AdminSqlSeam.Install(w, db.Proxy));

    [Fact]
    public void TheRoundEndReportNamesWhoEarnedWhichAchievement()
    {
        AudioRoom r = Room(19007, new AchievementsDb());
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Assert.Null(r.In(() => SSticker.cheevo_report()));

        r.In(() => bob.client.give_award(typeof(datum_award_achievement_boss_tendril_exterminator), bob));
        r.Step();
        string report = r.In(() => SSticker.cheevo_report());
        Assert.Contains("Total Achievements Earned: <B>1!</B>", report, StringComparison.Ordinal);
        Assert.Contains($"bob was <b>{r.In(() => Dm.str(bob.real_name))}</b>, who earned the", report, StringComparison.Ordinal);
        Assert.Contains("'Tendril Exterminator'", report, StringComparison.Ordinal);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheCooksServiceAwardAddsOnlyTheNewIncomeToTheTouristScore()
    {
        AudioRoom r = Room(19008, new AchievementsDb());
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        var cook = r.In(() => SSjob.get_job_type(typeof(datum_job_cook)) as datum_job);
        var restaurant = r.In(() => SSrestaurant.all_venues[typeof(datum_venue_restaurant)] as datum_venue);
        Type score = typeof(datum_award_score_chef_tourist_score);

        r.In(() => restaurant.total_income = 300);
        r.In(() => cook.award_service(bob.client, typeof(datum_award_achievement_jobs_service_bad)));
        r.Step();
        Assert.Equal(TRUE, r.In(() => bob.client.get_award_status(typeof(datum_award_achievement_jobs_service_bad))));
        Assert.Equal(300f, Dm.num(r.In(() => bob.client.get_award_status(score))));

        // tg's score keeps the best income: a better round adds the difference
        r.In(() => restaurant.total_income = 500);
        r.In(() => cook.award_service(bob.client, typeof(datum_award_achievement_jobs_service_bad)));
        r.Step();
        Assert.Equal(500f, Dm.num(r.In(() => bob.client.get_award_status(score))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AHardcoreRandomVeteranGetsTheGoldWheelchair()
    {
        var db = new AchievementsDb();
        db.Values[("bob", "Hardcore Random Score")] = 5000;
        AudioRoom r = Room(19009, db);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        mob_living_carbon_human ann = r.Join(6, 4, "Ann");

        r.In(() => Waiting.NoSleep(bob.put_in_wheelchair()));
        r.In(() => Waiting.NoSleep(ann.put_in_wheelchair()));
        Assert.IsType<obj_vehicle_ridden_wheelchair_gold>(r.In(() => bob.buckled));
        Assert.IsType<obj_vehicle_ridden_wheelchair>(r.In(() => ann.buckled));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void APdaGetsBackTheThemesItsOwnerFound()
    {
        var db = new AchievementsDb();
        AudioRoom r = Room(19010, db);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        string cat = r.In(() => Dm.str(Dm.initial(typeof(datum_computer_file_program_maintenance_theme_cat), (datum_computer_file_program_maintenance_theme p) => p.theme_id)));
        r.In(() => bob.client.give_award(typeof(datum_award_score_progress_pda_themes), bob, cat, "Cat"));
        r.Step();

        var pda = r.In(() => Dm.@new<obj_item_modular_computer_pda>(bob.loc));
        r.Step();
        r.In(() => pda.update_pda_prefs(bob.client));
        var themeify = r.In(() => Dm.locate<datum_computer_file_program_themeify>(pda.stored_files));
        Assert.NotNull(themeify);
        Assert.Contains(r.In(() => Dm.str(GLOB.pda_id_to_name[cat])), r.In(() => Dm.each(themeify.imported_themes).Select(o => Dm.str(o)).ToList()));
        r.AssertNoRuntimes();
    }
}
