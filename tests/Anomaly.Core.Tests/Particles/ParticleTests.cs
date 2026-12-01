using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Particles;

/// <summary>
/// BYOND's <c>generator()</c> (BYOND ref <c>/proc/generator</c>): every shape draws inside its bounds with every distribution, from the
/// world RNG on the server (<c>Rand()</c>) and from any source of numbers on the client (<see cref="GeneratorSpec"/>); tg's particle sets
/// hold their generators.
/// </summary>
public class ParticleGeneratorTests
{
    private const double Eps = 1e-4;

    private static readonly float[] Distributions = { UNIFORM_RAND, NORMAL_RAND, LINEAR_RAND, SQUARE_RAND };

    [Fact]
    public void EveryShapeDrawsInsideItsBoundsWithEveryDistribution()
    {
        var r = new AudioRoom(5, 5, seed: 15401);
        r.In(() =>
        {
            foreach (float rand in Distributions)
            {
                for (int i = 0; i < 400; i++)
                {
                    float n = Dm.num(Dm.generator("num", -15, 15, rand).Rand());
                    Assert.InRange(n, -15 - Eps, 15 + Eps);

                    var vector = (DmList)Dm.generator("vector", Dm.list(0, -0.2f), Dm.list(0, 0.2f), rand).Rand();
                    Assert.Equal(2, vector.Count);
                    Assert.Equal(0, Dm.num(vector[1]), 5);
                    Assert.InRange(Dm.num(vector[2]), -0.2 - Eps, 0.2 + Eps);

                    var box = (DmList)Dm.generator("box", Dm.list(-12, -16, 0), Dm.list(12, 16, 0), rand).Rand();
                    Assert.Equal(3, box.Count);
                    Assert.InRange(Dm.num(box[1]), -12 - Eps, 12 + Eps);
                    Assert.InRange(Dm.num(box[2]), -16 - Eps, 16 + Eps);
                    Assert.Equal(0, Dm.num(box[3]), 5);

                    var circle = (DmList)Dm.generator("circle", 4, 16, rand).Rand();
                    double radius = Math.Sqrt(Dm.num(circle[1]) * Dm.num(circle[1]) + Dm.num(circle[2]) * Dm.num(circle[2]));
                    Assert.InRange(radius, 4 - Eps, 16 + Eps);

                    var sphere = (DmList)Dm.generator("sphere", 6, 12, rand).Rand();
                    Assert.Equal(3, sphere.Count);
                    double r3 = Math.Sqrt(Dm.num(sphere[1]) * Dm.num(sphere[1]) + Dm.num(sphere[2]) * Dm.num(sphere[2]) + Dm.num(sphere[3]) * Dm.num(sphere[3]));
                    Assert.InRange(r3, 6 - Eps, 12 + Eps);

                    var square = (DmList)Dm.generator("square", Dm.list(4, 4), Dm.list(8, 8), rand).Rand();
                    double sx = Math.Abs(Dm.num(square[1])), sy = Math.Abs(Dm.num(square[2]));
                    Assert.InRange(sx, 0, 8 + Eps);
                    Assert.InRange(sy, 0, 8 + Eps);
                    Assert.True(sx >= 4 - Eps || sy >= 4 - Eps, $"({sx}, {sy}) is inside the inner square");

                    var cube = (DmList)Dm.generator("cube", Dm.list(2, 2, 2), Dm.list(5, 5, 5), rand).Rand();
                    Assert.Equal(3, cube.Count);
                    foreach (int axis in new[] { 1, 2, 3 })
                        Assert.InRange(Math.Abs(Dm.num(cube[axis])), 0, 5 + Eps);

                    string color = (string)Dm.generator("color", "#000000", "#ffffff", rand).Rand();
                    Assert.Matches("^#[0-9a-f]{6}$", color);
                    Assert.Equal(color.Substring(1, 2), color.Substring(3, 2)); // the components are mixed together, not each on its own
                }
            }
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheDistributionsLeanAsBYONDSays()
    {
        // NORMAL_RAND gathers in the middle, LINEAR_RAND and SQUARE_RAND toward the larger magnitudes, UNIFORM_RAND evenly
        var random = new Random(15402);
        double Mean(GeneratorDistribution d, double low, double high)
        {
            double sum = 0;
            for (int i = 0; i < 20000; i++)
                sum += GeneratorSpec.Number(random.NextDouble, low, high, d);
            return sum / 20000;
        }
        double Spread(GeneratorDistribution d)
        {
            double inner = 0;
            for (int i = 0; i < 20000; i++)
                if (Math.Abs(GeneratorSpec.Number(random.NextDouble, -1, 1, d)) < 0.5)
                    inner++;
            return inner / 20000;
        }
        Assert.InRange(Mean(GeneratorDistribution.Uniform, 0, 1), 0.48, 0.52);
        Assert.InRange(Mean(GeneratorDistribution.Linear, 0, 1), 0.64, 0.69);  // density 2x: mean 2/3
        Assert.InRange(Mean(GeneratorDistribution.Square, 0, 1), 0.72, 0.78);  // density 3x^2: mean 3/4
        Assert.InRange(Spread(GeneratorDistribution.Normal), 0.84, 0.89); // a sixth of the width a deviation: within 1.5 of them
        Assert.InRange(Spread(GeneratorDistribution.Uniform), 0.48, 0.52);
        Assert.InRange(Spread(GeneratorDistribution.Linear), 0.23, 0.27); // |x| < 0.5 of |x| density: a quarter
    }

    [Fact]
    public void AGeneratorDrawsNothingWhenItIsMade()
    {
        // tg's particle sets make their generators at New: the world's stream must not move
        var r = new AudioRoom(5, 5, seed: 15403);
        (ulong before, ulong after) = r.In(() =>
        {
            ulong peek = World.Current.Rng.NextUInt64();
            World.Current.Rng.Reseed(15403, 1);
            Dm.@new<particles_acid>();
            Dm.generator("sphere", 0, 16, NORMAL_RAND);
            ulong next = World.Current.Rng.NextUInt64();
            World.Current.Rng.Reseed(15403, 1);
            return (World.Current.Rng.NextUInt64(), next);
        });
        Assert.Equal(before, after);
    }

    [Fact]
    public void TgsParticleSetsHoldTheirGenerators()
    {
        var r = new AudioRoom(5, 5, seed: 15404);
        r.In(() =>
        {
            var acid = Dm.@new<particles_acid>();
            var position = Assert.IsType<generator>(acid.position);
            Assert.Equal("sphere", position.Spec.Type);
            Assert.Equal(new[] { 0.0 }, position.Spec.A);
            Assert.Equal(new[] { 16.0 }, position.Spec.B);
            Assert.Equal(GeneratorDistribution.Normal, position.Spec.Distribution);
            Assert.Equal("num", Assert.IsType<generator>(acid.spin).Spec.Type);

            var smoke = Dm.@new<particles_smoke>();
            Assert.Equal("sphere", Assert.IsType<generator>(smoke.drift).Spec.Type);
            var droplets = Dm.@new<particles_droplets>();
            Assert.Equal(new[] { -9.0, -9.0, 0.0 }, Assert.IsType<generator>(droplets.position).Spec.A);
            var embers = Dm.@new<particles_embers>();
            Assert.Equal(GeneratorDistribution.Uniform, Assert.IsType<generator>(embers.drift).Spec.Distribution);
            // a generator a subtype does not override stays its parent's; one it overrides with a constant is gone
            Assert.IsType<generator>(Dm.@new<particles_smoke_steam_mild>().drift);
            Assert.IsType<DmList>(Dm.@new<particles_smoke_burning>().position);
        });
        r.AssertNoRuntimes();
    }
}

/// <summary>
/// tg's particle holders where its sites make them: the coffee maker's steam while it brews, and a sweep over the sites (each holder made,
/// in its parent's vis_contents, and gone again with no runtime).
/// </summary>
public class ParticleHolderTests
{
    private static AudioRoom Room(ulong seed)
    {
        var r = new AudioRoom(9, 9, seed: seed);
        r.In(() => (get_area(locate(4, 4, 1)) as area).requires_power = FALSE); // the toy room has no APC
        r.Step(Second);
        return r;
    }

    private static particles HeldSet(atom parent, Type set) => Dm.each(parent.vis_contents)
        .Select(v => (v as atom_movable)?.particles as particles)
        .FirstOrDefault(p => p != null && p.GetType() == set);

    [Fact]
    public void TheCoffeeMakersSteamRisesWhileItBrewsAndStopsWithIt()
    {
        AudioRoom r = Room(15411);
        obj_machinery_coffeemaker maker = r.In(() => Dm.@new<obj_machinery_coffeemaker>(locate(4, 4, 1)));
        r.Step(Second);
        Assert.Null(r.In(() => HeldSet(maker, typeof(particles_smoke_steam_mild))));
        r.In(() => Waiting.NoSleep(maker.operate_for(5 * SECONDS, silent: TRUE)));
        particles steam = r.In(() => HeldSet(maker, typeof(particles_smoke_steam_mild)));
        Assert.NotNull(steam);
        r.In(() =>
        {
            // tg's steam over the pot: position list(-6, 0, 0) (coffeemaker.dm:418), and its drift a sphere generator (smoke.dm:13)
            var position = (DmList)steam.position;
            Assert.Equal(-6f, Dm.num(position[1]));
            Assert.Equal(0f, Dm.num(position[2]));
            Assert.IsType<generator>(steam.drift);
            Assert.NotNull(GLOB.shared_particles["smoke_coffeemaker"]);
        });
        r.Step(6 * Second);
        Assert.Equal(0f, r.In(() => maker.brewing));
        Assert.Null(r.In(() => HeldSet(maker, typeof(particles_smoke_steam_mild))));
        Assert.Null(r.In(() => GLOB.shared_particles["smoke_coffeemaker"]));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void EverySiteMakesItsHolderAndLetsItGo()
    {
        AudioRoom r = Room(15412);
        mob_living_carbon_human bob = r.Dummy(4, 4);
        r.In(() =>
        {
            turf floor = locate(5, 5, 1);

            // the acid component: shared bubbles on an item, a holder of its own on a turf (acid.dm:72-79)
            var paper = Dm.@new<obj_item_paper>(floor);
            var acid = Waiting.NoSleep(paper.AddComponent(typeof(datum_component_acid), ACID_POWER_MELT_TURF, 50)) as datum;
            Assert.NotNull(HeldSet(paper, typeof(particles_acid)));
            qdel(acid);
            Assert.Null(HeldSet(paper, typeof(particles_acid)));

            // the burning component: the burning smoke on an item (burning.dm:34)
            var burning = Waiting.NoSleep(paper.AddComponent(typeof(datum_component_burning))) as datum;
            if (burning != null && !QDELETED(burning))
            {
                Assert.NotNull(HeldSet(paper, typeof(particles_smoke_burning)));
                qdel(burning);
                Assert.Null(HeldSet(paper, typeof(particles_smoke_burning)));
            }

            // the stink lines of food going off (decomposition.dm:112)
            var food = Dm.@new<obj_item_food_bread_plain>(floor);
            var decomposition = Waiting.NoSleep(food.AddComponent(typeof(datum_component_decomposition), FALSE, FALSE, NONE)) as datum_component_decomposition;
            decomposition.stink_up();
            Assert.NotNull(HeldSet(food, typeof(particles_stink)));
            qdel(decomposition);
            Assert.Null(HeldSet(food, typeof(particles_stink)));

            // the portable gravity unit's field tile (gravity.dm:95, :103)
            var field = Dm.@new<obj_effect_gravity_fluff_field>(floor, 1.5f);
            Assert.NotNull(HeldSet(field, typeof(particles_grav_field_down)));
            qdel(field);

            // industrial waste eating the floor (toxic.dm:50)
            var waste = Dm.@new<obj_effect_decal_cleanable_greenglow_waste>(floor);
            waste.pre_dissolve(FALSE);
            Assert.NotNull(HeldSet(waste, typeof(particles_acid_toxic)));
            qdel(waste);

            // a cold breath's fog at the mouth, gone after its lifespan (_lungs.dm:850, :880)
            var lungs = Dm.@new<obj_item_organ_lungs>();
            lungs.emit_breath_particle(bob, typeof(particles_fog_breath));
            Assert.NotNull(HeldSet(bob, typeof(particles_fog_breath)));
            qdel(lungs);

            // the smoke of a body burnt badly by a shock (living_defense.dm:631)
            Waiting.NoSleep(bob.adjust_fire_loss(120));
            Waiting.NoSleep(bob.electrocute_act(10, "a test"));
            Assert.NotNull(HeldSet(bob, typeof(particles_smoke_burning)));

            // the bee smoker's smoke while lit (bee_smoker.dm:113)
            var smoker = Dm.@new<obj_item_bee_smoker>(floor);
            smoker.alter_state();
            Assert.NotNull(HeldSet(smoker, typeof(particles_smoke_bee_smoke)));
            smoker.alter_state();
            Assert.Null(HeldSet(smoker, typeof(particles_smoke_bee_smoke)));

            // the micromissile's impact on the floor, with its box generators (modules_supply.dm:778)
            var missile = Dm.@new<obj_projectile_bullet_mining_missile>(floor);
            missile.spawn_particles(floor);
            particles impact = HeldSet(floor, typeof(particles_micromissile_impact));
            Assert.NotNull(impact);
            Assert.Equal("box", Assert.IsType<generator>(impact.position).Spec.Type);
            Assert.Equal("box", Assert.IsType<generator>(impact.velocity).Spec.Type);
            qdel(missile);

            // a spark's light fades through its middleman (effects_sparks.dm:58)
            var spark = Dm.@new<obj_effect_particle_effect_sparks>(floor);
            Assert.NotNull(spark.middleman);
            Assert.Equal((byte)20, spark.dm_light_fade);
        });
        r.Step(3 * Second);
        r.In(() =>
        {
            Assert.Null(HeldSet(bob, typeof(particles_fog_breath))); // QDEL_IN its lifespan
            Assert.Null(HeldSet(locate(5, 5, 1), typeof(particles_micromissile_impact)));
        });
        r.Step(10 * Second);
        Assert.Null(r.In(() => HeldSet(bob, typeof(particles_smoke_burning)))); // removed after 10 seconds
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TgsBreathTemperatureGuardKeepsFreezingAirFromFogging()
    {
        // tg's handle_breath_temperature returns on (breath > cold_level_1 || breath < heat_level_1) (_lungs.dm:798), which every
        // temperature meets, so its cold breath (damage and fog, :815-827) never runs in the snapshot: the port keeps it, and the fog
        // comes only from a direct emit_breath_particle.
        AudioRoom r = Room(15414);
        mob_living_carbon_human bob = r.Dummy(4, 4);
        r.In(() => DevCommands.Gas("o2=22;n2=82;TEMP=100"));
        for (int i = 0; i < 20 * Second; i++)
        {
            r.Step();
            Assert.Null(r.In(() => HeldSet(bob, typeof(particles_fog_breath))));
        }
        Assert.Equal(0f, r.In(() => Dm.num(bob.get_organ_loss(ORGAN_SLOT_LUNGS)))); // TEMPERATURE_LUNG_DAMAGE never came either
    }

    [Fact]
    public void TheWetStacksDripAboveTheirLeastAndStopBelowIt()
    {
        AudioRoom r = Room(15413);
        mob_living_carbon_human bob = r.Dummy(4, 4);
        r.In(() => Waiting.NoSleep(bob.adjust_wet_stacks(10)));
        Assert.NotNull(r.In(() => HeldSet(bob, typeof(particles_droplets))));
        // drying down to the least (tg's tick decays the stacks through adjust_stacks, fire_stacks.dm:359)
        r.In(() => ((datum_status_effect_fire_handler)bob.has_status_effect(typeof(datum_status_effect_fire_handler_wet_stacks))).adjust_stacks(-8));
        Assert.Null(r.In(() => HeldSet(bob, typeof(particles_droplets))));
        r.AssertNoRuntimes();
    }
}
