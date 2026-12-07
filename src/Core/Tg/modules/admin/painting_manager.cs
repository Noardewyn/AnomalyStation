// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/painting_manager.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1012): a painting's picture is the runtime resource the window names by md5 (portrait_assets, as the
// portrait picker's), the window gets the newest PAINTINGS_VIEW_LIMIT paintings (a window's data has a wire cap, and a window over it is
// dropped), the admin data is rebuilt after each edit so the window shows it (tg builds it when the paintings are saved), the title and
// author prompts and the new tag are bounded as the prompts are (tg takes MAX_NAME_LEN there), and the paintings' PNGs are deleted by the
// md5 of the painting record.

// tg: code/modules/admin/painting_manager.dm:1  ADMIN_VERB(painting_manager, R_ADMIN, "Paintings Manager", "View and redact paintings.", ADMIN_CATEGORY_MAIN)
public partial class datum_admin_verb_painting_manager : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var tgui = Dm.@new<datum_paintings_manager>();
        await tgui.ui_interact(user.mob);
    }
}

/// Painting Admin Management Panel
// tg: code/modules/admin/painting_manager.dm:6
public partial class datum_paintings_manager : datum
{
    /// <summary>The newest paintings the window gets.</summary>
    private const int PAINTINGS_VIEW_LIMIT = 1000;

    // tg: code/modules/admin/painting_manager.dm:8
    public override object ui_state(mob user = null) => ADMIN_STATE(R_ADMIN);

    // DEVIATION(DV1012): closing the window deletes the manager (tg has no ui_close and leaves it)
    public override void ui_close(mob user = null)
    {
        qdel(this);
    }

    // tg: code/modules/admin/painting_manager.dm:11
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "PaintingAdminPanel");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/painting_manager.dm:17
    public override async DmTask<object> ui_assets(mob user = null)
    {
        // list(get_asset_datum(/datum/asset/simple/portraits)): the paintings' pictures as the portrait picker's (DV44)
        portrait_assets(user);
        await DmTask.CompletedTask;
        return Dm.list();
    }

    // tg: code/modules/admin/painting_manager.dm:22
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();
        DmList paintings = SSpersistent_paintings.painting_ui_data(filter: NONE, admin: TRUE);
        if (length(paintings) > PAINTINGS_VIEW_LIMIT)
            paintings = paintings.Copy(length(paintings) - PAINTINGS_VIEW_LIMIT + 1);
        data["paintings"] = paintings;
        return data;
    }

    // tg: code/modules/admin/painting_manager.dm:26
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return null;
        if (!Dm.truthy(check_rights_for(ui.user.client, R_ADMIN)))
            return null;
        mob user = ui.user;
        // the ref is the window's text: only a painting of the archive is taken
        datum_painting chosen_painting = Dm.locate_ref(@params["ref"]) as datum_painting;
        if (chosen_painting == null || !Dm.@in(chosen_painting, SSpersistent_paintings.paintings))
            return null;

        switch (Dm.str(action))
        {
            case "delete":
                //Delete the png file
                Dm.fdel(Dm.text("data/paintings/images/[].png", chosen_painting.md5));
                //Remove entry from paintings list
                Dm.remove(ref SSpersistent_paintings.paintings, chosen_painting);
                if (!Dm.@in(chosen_painting.md5, SSpersistent_paintings.deleted_paintings_md5s))
                    SSpersistent_paintings.deleted_paintings_md5s.Add(chosen_painting.md5);
                SSpersistent_paintings.save_to_file(); // Save now so we don't have broken variations if this round crashes
                //Delete any painting instances in the current round
                foreach (obj_structure_sign_painting painting in Dm.each_cast<obj_structure_sign_painting>(SSpersistent_paintings.painting_frames))
                {
                    if (painting.current_canvas != null && painting.current_canvas.painting_metadata == chosen_painting)
                    {
                        qdel(painting.current_canvas);
                        painting.current_canvas = null;
                        painting.update_appearance();
                    }
                }
                log_admin(Dm.text("[] has deleted a persistent painting made by [].", key_name(user), chosen_painting.creator_ckey));
                message_admins(span_notice(Dm.text("[] has deleted persistent painting made by [].", key_name_admin(user), chosen_painting.creator_ckey)));
                return TRUE;

            case "rename":
            {
                //Modify the metadata
                object old_title = chosen_painting.title;
                object new_title = await tgui_input_text(user, "New painting title?", "Painting Rename", chosen_painting.title, max_length: MAX_NAME_LEN);
                if (!Dm.truthy(new_title))
                    return null;
                chosen_painting.title = new_title;
                SSpersistent_paintings.cache_paintings();
                log_admin(Dm.text("[] has renamed a persistent painting made by [] with id [] from [] to [].", key_name(user), chosen_painting.creator_ckey, chosen_painting.md5, old_title, chosen_painting.title));
                return TRUE;
            }

            case "rename_author":
            {
                object old_name = chosen_painting.creator_name;
                object new_name = await tgui_input_text(user, "New painting author name?", "Painting Rename", chosen_painting.creator_name, max_length: MAX_NAME_LEN);
                if (!Dm.truthy(new_name))
                    return null;
                chosen_painting.creator_name = new_name;
                SSpersistent_paintings.cache_paintings();
                log_admin(Dm.text("[] has renamed a persistent painting author made by [] with id [] from [] to [].", key_name(user), chosen_painting.creator_name, chosen_painting.md5, old_name, chosen_painting.creator_name));
                return TRUE;
            }

            case "dumpit":
                //Modify the metadata
                chosen_painting.patron_name = "";
                chosen_painting.patron_ckey = "";
                chosen_painting.credit_value = 0;
                chosen_painting.frame_type = Dm.str(Dm.initial(typeof(datum_painting), (datum_painting p) => p.frame_type));
                SSpersistent_paintings.cache_paintings();
                log_admin(Dm.text("[] has reset patronage data on a persistent painting made by [] with id [].", key_name(user), chosen_painting.creator_ckey, chosen_painting.md5));
                return TRUE;

            case "remove_tag":
                if (chosen_painting.tags != null)
                    Dm.remove(ref chosen_painting.tags, @params["tag"]);
                SSpersistent_paintings.cache_paintings();
                log_admin(Dm.text("[] has removed tag [] from persistent painting made by [] with id [].", key_name(user), @params["tag"], chosen_painting.creator_ckey, chosen_painting.md5));
                return TRUE;

            case "add_tag":
            {
                object tag_name = await tgui_input_text(user, "New tag name?", "Add Tag", max_length: MAX_NAME_LEN);
                if (!Dm.truthy(tag_name))
                    return null;
                chosen_painting.tags ??= Dm.list();
                if (!Dm.@in(tag_name, chosen_painting.tags))
                    chosen_painting.tags.Add(tag_name);
                SSpersistent_paintings.cache_paintings();
                log_admin(Dm.text("[] has added tag [] to persistent painting made by [] with id [].", key_name(user), tag_name, chosen_painting.creator_ckey, chosen_painting.md5));
                return TRUE;
            }
        }
        return null;
    }
}
