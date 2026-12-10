// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/neutral_quirks/photographer.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/neutral_quirks/photographer.dm:1
public partial class datum_quirk_item_quirk_photographer : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/neutral_quirks/photographer.dm:12
    public override async DmTask add_unique(client client_source = null)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        var photo_album = Dm.@new<obj_item_storage_photo_album_personal>(get_turf(human_holder));
        photo_album.persistence_id = Dm.text("personal_[]", human_holder.last_mind?.key); // this is a persistent album, the ID is tied to the account's key to avoid tampering
        photo_album.persistence_load();
        photo_album.name = I18n.T("[]'s photo album", human_holder.real_name);

        await give_item_to_holder(photo_album, Dm.list(LOCATION_BACKPACK, LOCATION_HANDS));
        await give_item_to_holder(
            typeof(obj_item_camera),
            Dm.list(
                LOCATION_NECK,
                LOCATION_LPOCKET,
                LOCATION_RPOCKET,
                LOCATION_BACKPACK,
                LOCATION_HANDS));
    }
}
