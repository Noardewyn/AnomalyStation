using System.Runtime.CompilerServices;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.DwarfDefines;
using static Anomaly.Core.Tg.GlobalProcs;

[assembly: DmPortType(typeof(Anomaly.Core.Tg.atom_movable_flick_visual_vomit))]

namespace Anomaly.Core.Tg;

/// <summary>
/// DEVIATION(DV1437): the mark of a mob throwing up, a tg flick visual in the mob's <c>vis_contents</c> for a second, in the vomit's
/// colour. The client draws no picture for it: it pours a stream from the mob's mouth to the floor, and bows the own first-person
/// view. tg shows the puddle only.
/// </summary>
[DmPath("/atom/movable/flick_visual/vomit")]
public partial class atom_movable_flick_visual_vomit : atom_movable_flick_visual { }

/// <summary>
/// DEVIATION(DV1435): the port's own first-person looks of an impaired mob, beside tg's (the mushroom's hue turn, blastoff's and
/// saturnX's tints, the eye blur). tg shows cannabis, the plain high, the stimulants, poisoning and drunkenness below the eye blur's
/// level by nothing on the screen; from above a player reads them off his sprite and the chat, which a first-person player has not.
/// <para>
/// Each look is a few filters on the mob's game plane master controller, of the kinds tg's own trips use (a colour matrix, a wave, a
/// radial blur, a blur) and a motion blur, which the client draws over the view as a doubled picture; their <c>animate()</c> chains
/// play in the client. <see cref="Refresh"/> runs on the mob's life tick and puts each look at the level the mob's state asks for,
/// so a look follows a hud made after its cause, and ends with the cause however that ended.
/// </para>
/// </summary>
public static class ViewEffects
{
    private enum Look { Stoned, Druggy, Toxic, Stimulant, DoubleVision, Count }

    // a method, not a static array: the core keeps no mutable static state (NoStaticStateTests)
    private static string[] Filters(Look look) => look switch
    {
        Look.Stoned => new[] { "stoned_colour" },
        Look.Druggy => new[] { "druggy_hue", "druggy_wave" },
        Look.Toxic => new[] { "toxic_colour", "toxic_wave", "toxic_blur" },
        Look.Stimulant => new[] { "stimulant_colour", "stimulant_tunnel" },
        _ => new[] { "double_vision" },
    };

    private sealed class Levels
    {
        internal readonly int[] Of = new int[(int)Look.Count];
    }

    private sealed class States
    {
        internal readonly ConditionalWeakTable<atom_movable_plane_master_controller, Levels> Planes = new();
    }

    /// <summary>The drunk value double vision starts at, and the one it is strongest at (tg's blackout level).</summary>
    public const float DoubleVisionFrom = 21, DoubleVisionFull = 91;

    /// <summary>The most levels of double vision.</summary>
    public const int DoubleVisionLevels = 8;

    /// <summary>The level of double vision a concussion gives.</summary>
    public const int ConcussionDoubleVision = 3;

    /// <summary>The toxin damage the sick tint starts at, and the two it deepens at.</summary>
    public const float ToxicFrom = 20, ToxicMedium = 40, ToxicHeavy = 70;

    /// <summary>Puts every look of <paramref name="mob"/>'s view at the level its state asks for now (its life tick).</summary>
    public static void Refresh(mob_living mob)
    {
        if (mob?.client == null || mob.hud_used?.plane_master_controllers?[PLANE_MASTERS_GAME] is not atom_movable_plane_master_controller plane)
            return;
        Levels levels = World.Current.GetExtension(static _ => new States()).Planes.GetOrCreateValue(plane);
        bool alive = mob.stat != DEAD;
        Set(plane, levels, Look.Stoned, alive && truthy(mob.has_status_effect(typeof(datum_status_effect_stoned))) ? 1 : 0);
        Set(plane, levels, Look.Druggy, alive && truthy(mob.has_status_effect(typeof(datum_status_effect_drugginess))) ? 1 : 0);
        Set(plane, levels, Look.Toxic, alive ? ToxicLevel(mob) : 0);
        Set(plane, levels, Look.Stimulant, alive ? StimulantLevel(mob) : 0);
        Set(plane, levels, Look.DoubleVision, alive ? DoubleVisionLevel(mob) : 0);
    }

    /// <summary>The level of the sick tint: 0 to 3 by the toxin damage, one more (to 3) while about to be sick.</summary>
    public static int ToxicLevel(mob_living mob)
    {
        float toxin = num(mob.get_tox_loss());
        int level = toxin >= ToxicHeavy ? 3 : toxin >= ToxicMedium ? 2 : toxin >= ToxicFrom ? 1 : 0;
        if (mob is mob_living_carbon carbon && carbon.disgust >= DISGUST_LEVEL_VERYGROSS)
            level++;
        return Math.Min(level, 3);
    }

    /// <summary>
    /// The stimulant look: 0 none, 1 light (pump-up), 2 full (methamphetamine), 3 strong and red (bath salts, an overdose of any), 4
    /// the heart's pulse alone (kronkaine).
    /// </summary>
    public static int StimulantLevel(mob_living mob)
    {
        if (mob.reagents is not datum_reagents holder)
            return 0;
        int level = 0;
        bool overdosed = false;
        void Count(Type type, int look)
        {
            if (holder.has_reagent(type, check_subtypes: TRUE) is not datum_reagent reagent)
                return;
            overdosed |= truthy(reagent.overdosed);
            if (level == 0 || (look != 4 && look > level) || level == 4)
                level = look;
        }
        Count(typeof(datum_reagent_drug_kronkaine), 4);
        Count(typeof(datum_reagent_drug_pumpup), 1);
        Count(typeof(datum_reagent_drug_methamphetamine), 2);
        Count(typeof(datum_reagent_drug_bath_salts), 3);
        return level != 0 && overdosed ? 3 : level;
    }

    /// <summary>
    /// The level of double vision, 0 to <see cref="DoubleVisionLevels"/>: by the drunk value from <see cref="DoubleVisionFrom"/> to
    /// <see cref="DoubleVisionFull"/> (not with a stout liver, which keeps only the slurring), and a concussion's.
    /// </summary>
    public static int DoubleVisionLevel(mob_living mob)
    {
        int level = 0;
        float share = DrunkShare(mob);
        if (share > 0)
            level = Math.Clamp(1 + (int)(share * DoubleVisionLevels), 1, DoubleVisionLevels);
        if (mob is mob_living_carbon carbon && truthy(carbon.has_trauma_type(typeof(datum_brain_trauma_mild_concussion))))
            level = Math.Max(level, ConcussionDoubleVision);
        return level;
    }

    // The share (0 to 1) of a timed status effect: none without it, a floor with it, full once `full` seconds or more are left.
    private static float Share(mob_living mob, Type effect, float full, float floor)
    {
        if (mob.has_status_effect(effect) is not datum_status_effect found)
            return 0;
        float left = found.duration is float d && d >= 0 ? d / 10 : full; // a permanent one counts as full
        return floor + (1 - floor) * Math.Clamp(left / full, 0, 1);
    }

    // How drunk the mob is for its looks and its walk, 0 to 1 over DoubleVisionFrom to DoubleVisionFull; a stout liver keeps it at 0.
    private static float DrunkShare(mob_living mob)
        => mob.has_status_effect(typeof(datum_status_effect_inebriated_drunk)) is datum_status_effect_inebriated drunk && !HAS_STOUT_LIVER(mob)
            ? Math.Clamp((drunk.drunk_value - DoubleVisionFrom) / (DoubleVisionFull - DoubleVisionFrom), 0, 1) : 0;

    /// <summary>
    /// DEVIATION(DV1436): how unsteadily a player's mob walks (<see cref="Motion.MotionParams.Stagger"/>): by tg's confusion (full at
    /// its <c>CONFUSION_FULL_THRESHOLD</c> of time left) and by the drunk value. In its place tg turns one step in so many a whole
    /// quarter or eighth turn (confusion.dm), which the capsule's client cannot predict and so felt as a rubber band; the capsule
    /// weaves and drags instead, the same in the client's prediction.
    /// </summary>
    public static byte StaggerOf(mob_living mob)
    {
        if (mob?.client == null || mob.stat == DEAD)
            return 0;
        float drunk = DrunkShare(mob);
        float share = Math.Max(Share(mob, typeof(datum_status_effect_confusion), 40, 0.25f), drunk > 0 ? 0.15f + 0.6f * drunk : 0);
        return (byte)MathF.Round(share * 255);
    }

    /// <summary>DEVIATION(DV1436): the mob's motion parameters with how unsteady it is: its walk, and for its own view its dizziness and jitter.</summary>
    public static Motion.MotionParams Unsteady(Motion.MotionParams parameters, mob_living mob)
    {
        if (mob?.client == null || mob.stat == DEAD)
            return parameters;
        byte stagger = StaggerOf(mob);
        // the view of a drunk sways from the first double vision on, before tg's dizziness sets in at a drunk value of 41
        float drunk = DrunkShare(mob);
        byte sway = (byte)MathF.Round(Math.Max(Share(mob, typeof(datum_status_effect_dizziness), 60, 0.2f), drunk > 0 ? 0.25f + 0.6f * drunk : 0) * 255);
        byte tremor = (byte)MathF.Round(Share(mob, typeof(datum_status_effect_jitter), 120, 0.2f) * 255);
        return stagger == 0 && sway == 0 && tremor == 0 ? parameters : parameters with { Stagger = stagger, Sway = sway, Tremor = tremor };
    }

    /// <summary>
    /// DEVIATION(DV1437): <paramref name="mob"/> throws up: the mark the client pours the stream from (tg's flick_overlay_view with the
    /// port's own visual type), tinted as the puddle of <paramref name="vomit_type"/> is, or as blood.
    /// </summary>
    public static void VomitStream(mob_living_carbon mob, Type vomit_type, bool blood)
    {
        if (mob == null || QDELETED(mob))
            return;
        string state = "vomit_1", colour = "#a2a83a";
        if (blood) colour = "#a10808";
        else if (vomit_type != null && typeof(obj_effect_decal_cleanable_vomit_nebula).IsAssignableFrom(vomit_type)) (state, colour) = ("vomitnebula_1", "#7f5fd0");
        else if (vomit_type != null && typeof(obj_effect_decal_cleanable_vomit_purple).IsAssignableFrom(vomit_type)) (state, colour) = ("vomitpurp_1", "#8a3fa8");
        else if (vomit_type != null && typeof(obj_effect_decal_cleanable_vomit_toxic).IsAssignableFrom(vomit_type)) (state, colour) = ("vomittox_1", "#6fae2c");
        var visual = @new<atom_movable_flick_visual_vomit>();
        visual.appearance = mutable_appearance(resource("icons/effects/blood.dmi"), state);
        visual.color = colour;
        visual.mouse_opacity = MOUSE_OPACITY_TRANSPARENT;
        append(mob.vis_contents, visual);
        _addtimer(@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.qdel), visual), 1 * SECONDS, TIMER_STOPPABLE);
    }

    private static void Set(atom_movable_plane_master_controller plane, Levels levels, Look look, int level)
    {
        if (levels.Of[(int)look] == level)
            return;
        levels.Of[(int)look] = level;
        foreach (string name in Filters(look))
            plane.remove_filter(name);
        if (level == 0)
            return;
        switch (look)
        {
            case Look.Stoned: Stoned(plane); break;
            case Look.Druggy: Druggy(plane); break;
            case Look.Toxic: Toxic(plane, level); break;
            case Look.Stimulant: Stimulant(plane, level); break;
            case Look.DoubleVision: DoubleVision(plane, level); break;
        }
    }

    // The loop of a filter's chain: the first call names the filter, the rest go on.
    private static void Loop(atom_movable_plane_master_controller plane, string name, params (string Var, object To, float Seconds, float Easing)[] steps)
    {
        foreach (object filter in each(plane.get_filters(name)))
        {
            for (int i = 0; i < steps.Length; i++)
            {
                (string var, object to, float seconds, float easing) = steps[i];
                if (i == 0)
                    animate(filter, named(var, to), named("time", seconds * SECONDS), named("easing", easing), named("loop", -1), named("flags", ANIMATION_PARALLEL));
                else
                    animate(named(var, to), named("time", seconds * SECONDS), named("easing", easing));
            }
        }
    }

    private static DmList Matrix(params float[] numbers)
    {
        var items = new object[numbers.Length];
        for (int i = 0; i < numbers.Length; i++)
            items[i] = numbers[i];
        return list(items);
    }

    // A matrix of hue, saturation and lightness (FILTER_COLOR_HSL): the hue moved by a share of the wheel, the other two scaled.
    private static DmList Hsl(float hue, float saturation, float lightness)
        => Matrix(1, 0, 0, 0, 0, saturation, 0, 0, 0, 0, lightness, 0, 0, 0, 0, 1, hue, 0, 0, 0);

    /// <summary>
    /// An RGB colour matrix: the saturation scaled, then the contrast about mid grey, then each channel scaled (BYOND's rows: what
    /// each of red, green and blue gives to the three, then alpha's, then the constants).
    /// </summary>
    public static float[] Grade(float saturation, float contrast, float red, float green, float blue)
    {
        (float lr, float lg, float lb) = (0.213f, 0.715f, 0.072f);
        float[] scale = { red, green, blue };
        float[] weight = { lr, lg, lb };
        var m = new float[20];
        for (int from = 0; from < 3; from++)
            for (int to = 0; to < 3; to++)
                m[from * 4 + to] = (weight[from] * (1 - saturation) + (from == to ? saturation : 0)) * contrast * scale[to];
        m[15] = 1;
        for (int to = 0; to < 3; to++)
            m[16 + to] = (1 - contrast) / 2 * scale[to];
        return m;
    }

    // Cannabis: the world a little more colourful and brighter, coming on over a few seconds.
    private static void Stoned(atom_movable_plane_master_controller plane)
    {
        plane.add_filter("stoned_colour", 10, color_matrix_filter(Hsl(0, 1, 1), FILTER_COLOR_HSL) as DmList);
        foreach (object filter in each(plane.get_filters("stoned_colour")))
            animate(filter, named("color", Hsl(0, 1.3f, 1.05f)), named("time", 3 * SECONDS), named("flags", ANIMATION_PARALLEL));
    }

    // The plain high: richer colours whose hue drifts a little each way, and a slow gentle wave.
    private static void Druggy(atom_movable_plane_master_controller plane)
    {
        plane.add_filter("druggy_hue", 10, color_matrix_filter(Hsl(0, 1.25f, 1), FILTER_COLOR_HSL) as DmList);
        Loop(plane, "druggy_hue",
            ("color", Hsl(0.1f, 1.25f, 1), 5, SINE_EASING), ("color", Hsl(0, 1.25f, 1), 5, SINE_EASING),
            ("color", Hsl(-0.1f, 1.25f, 1), 5, SINE_EASING), ("color", Hsl(0, 1.25f, 1), 5, SINE_EASING));
        plane.add_filter("druggy_wave", 1, wave_filter(x: 60, y: 20, size: 1.5f) as DmList);
        Loop(plane, "druggy_wave", ("offset", 1, 12, LINEAR_EASING));
    }

    // Poisoning: a washed-out yellow-green that breathes in and out, faster and deeper with the level; a slow wave from the second
    // level, a blur at each breath's peak at the third.
    private static void Toxic(atom_movable_plane_master_controller plane, int level)
    {
        float breath = 7 - 1.5f * level;
        DmList Tint(float depth) => Matrix(Grade(1 - 0.12f * depth, 1, 1 - 0.04f * depth, 1, 1 - 0.10f * depth));
        plane.add_filter("toxic_colour", 10, color_matrix_filter(Tint(level)) as DmList);
        Loop(plane, "toxic_colour", ("color", Tint(level + 1.5f), breath / 2, SINE_EASING), ("color", Tint(level), breath / 2, SINE_EASING));
        if (level >= 2)
        {
            plane.add_filter("toxic_wave", 1, wave_filter(x: 90, y: 0, size: 1) as DmList);
            Loop(plane, "toxic_wave", ("offset", 1, 16, LINEAR_EASING));
        }
        if (level >= 3)
        {
            plane.add_filter("toxic_blur", 1, list(kv("type", "blur"), kv("size", 0)));
            Loop(plane, "toxic_blur", ("size", 1.2f, breath / 2, SINE_EASING), ("size", 0, breath / 2, SINE_EASING));
        }
    }

    // A stimulant: a harder, colder picture (red at the third level) and the view's edges streaking outward in time with a fast
    // pulse, the middle left sharp.
    private static void Stimulant(atom_movable_plane_master_controller plane, int level)
    {
        if (level != 4)
        {
            float contrast = level == 1 ? 1.08f : level == 2 ? 1.15f : 1.2f;
            float[] grade = level == 3 ? Grade(1.05f, contrast, 1.08f, 0.94f, 0.94f) : Grade(1, contrast, 0.97f, 1, 1.05f);
            plane.add_filter("stimulant_colour", 10, color_matrix_filter(Matrix(grade)) as DmList);
        }
        (float rest, float beat, float seconds) = level switch
        {
            1 => (0.004f, 0.004f, 0f),
            2 => (0.006f, 0.014f, 0.7f),
            3 => (0.010f, 0.022f, 0.45f),
            _ => (0.004f, 0.012f, 0.6f),
        };
        plane.add_filter("stimulant_tunnel", 1, list(kv("type", "radial_blur"), kv("size", rest), kv("offset", 120)));
        if (seconds > 0)
            Loop(plane, "stimulant_tunnel", ("size", beat, seconds * 0.3f, SINE_EASING), ("size", rest, seconds * 0.7f, SINE_EASING));
    }

    /// <summary>How far a double vision's copies stand from the true picture, in BYOND pixels, and how long one turn takes, seconds.</summary>
    public static (float Radius, float Seconds) DoubleVisionOf(int level) => (1.5f + 1.2f * level, 5 - 0.4f * level);

    // Double vision: a motion blur whose direction turns round the view, wider and faster with the level.
    private static void DoubleVision(atom_movable_plane_master_controller plane, int level)
    {
        (float radius, float seconds) = DoubleVisionOf(level);
        plane.add_filter("double_vision", 2, motion_blur_filter(radius, 0) as DmList);
        const int Points = 8;
        foreach (object filter in each(plane.get_filters("double_vision")))
        {
            for (int i = 1; i <= Points; i++)
            {
                float angle = MathF.Tau * i / Points;
                object x = named("x", radius * MathF.Cos(angle)), y = named("y", radius * MathF.Sin(angle)), time = named("time", seconds / Points * SECONDS);
                if (i == 1)
                    animate(filter, x, y, time, named("loop", -1), named("flags", ANIMATION_PARALLEL));
                else
                    animate(x, y, time);
            }
        }
    }
}
