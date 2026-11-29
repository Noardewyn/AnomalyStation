using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Builtins;

namespace Anomaly.Core.Tests.Gaps;

public class FloorResidueTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Matching_residue_preserves_reagent_with_lazy_and_materialized_holders(bool materialize)
    {
        var room = new AudioRoom(9, 9, seed: 63);
        room.In(() =>
        {
            var survivor = Dm.@new<obj_effect_decal_cleanable_ants>(locate(4, 4, 1));
            var incoming = Dm.@new<obj_effect_decal_cleanable_ants>(locate(5, 4, 1));
            if (materialize)
            {
                Waiting.NoSleep(survivor.lazy_init_reagents());
                Waiting.NoSleep(incoming.lazy_init_reagents());
            }

            Waiting.NoSleep(incoming.handle_merge_decal(survivor));

            if (materialize)
            {
                Assert.Equal(0f, Assert.IsType<datum_reagents>(incoming.reagents).total_volume);
                Assert.Equal(10f, Assert.IsType<datum_reagents>(survivor.reagents).maximum_volume);
            }
            else
            {
                Assert.Null(survivor.reagents);
                Assert.Equal(10f, survivor.reagent_amount);
            }
            var holder = Assert.IsType<datum_reagents>(Waiting.NoSleep(survivor.lazy_init_reagents()));
            Assert.Equal(10f, Dm.num(holder.get_reagent_amount(typeof(datum_reagent_ants))));
        });
    }
}
