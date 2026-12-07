// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/spawn_menu.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using System.Text.RegularExpressions;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the Spawn Atom search window (tg's SpawnSearch, opened by the Spawn verb when its text names no single type). DEVIATION:
// tg's page fetches the JSON asset of every atom type and filters it in the browser (spawn_menu.dm:78, SpawnSearch.tsx); the atoms are
// over 25000 types, more than a window's data may hold, so the filter runs here (the same filter as the TSX) and the window gets
// the first matches.

public sealed partial class TgState
{
    // tg: code/modules/admin/spawn_menu.dm:81  generate()'s var/static/list/types_list (type -> name)
    internal DmList spawn_menu__types_list;
}

// tg: code/modules/admin/spawn_menu.dm:1
public partial class datum_spawn_menu : datum
{
    /// <summary>How many matches the window gets; the rest is only counted.</summary>
    private const int MAX_RESULTS = 200;

    /// <summary>The text of the search bar (the TSX's query state).</summary>
    public string query = "";

    // tg: code/modules/admin/spawn_menu.dm:13
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            query = Dm.truthy(init_value) ? Dm.str(init_value) : "";
            ui = Dm.@new<datum_tgui>(user, this, "SpawnSearch");
            await ui.open();
            // ui_data searches every atom type: it runs when an act changes the query or a toggle, not on every tgui tick
            ui.set_autoupdate(FALSE);
        }
        return null;
    }

    // tg: code/modules/admin/spawn_menu.dm:19
    public override object ui_state(mob user = null) => ADMIN_STATE(R_SPAWN);

    // tg: code/modules/admin/spawn_menu.dm:22
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot) || !Dm.truthy(check_rights_for(ui.user.client, R_SPAWN)))
            return FALSE;

        switch (Dm.str(action))
        {
            case "setRegexSearch":
                regex_search = Dm.truthy(@params["regexSearch"]) ? TRUE : FALSE;
                return TRUE;

            case "setNameSearch":
                name_search = Dm.truthy(@params["searchNames"]) ? TRUE : FALSE;
                return TRUE;

            case "setFancyTypes":
                fancy_types = Dm.truthy(@params["fancyTypes"]) ? TRUE : FALSE;
                return TRUE;

            case "setIncludeAbstracts":
                include_abstracts = Dm.truthy(@params["includeAbstracts"]) ? TRUE : FALSE;
                return TRUE;

            case "search":
                // the search bar's text, which the TSX keeps in the browser
                query = Dm.str(@params["query"]) ?? "";
                if (query.Length > 256)
                    query = query.Substring(0, 256);
                return TRUE;

            case "spawn":
            {
                Type path = @params["type"] is string text ? text2path(text) : null;
                // the window offers only atom types; a forged path to any other type is refused
                if (path == null || !ispath(path, typeof(atom)))
                    return TRUE;
                float amount = clamp(Dm.truthy(text2num(@params["amount"])) ? Dm.num(text2num(@params["amount"])) : 1, 1, ADMIN_SPAWN_CAP);
                turf target_turf = get_turf(ui.user);
                if (target_turf == null)
                    return TRUE;
                if (ispath(path, typeof(turf)))
                    await target_turf.ChangeTurf(path);
                else
                {
                    for (float i = 1; i <= amount; i++)
                    {
                        atom spawned = await Dm.new_async(path, target_turf) as atom;
                        if (spawned != null)
                            Dm.combine(ref spawned.flags_1, ADMIN_SPAWNED_1);
                    }
                }

                log_admin(Dm.text("[] spawned [] x [] at []", key_name(ui.user), amount, path, AREACOORD(ui.user)));
                SStgui.close_uis(this);
                return TRUE;
            }

            case "cancel":
                SStgui.close_uis(this);
                return TRUE;
        }
        return null;
    }

    // tg: code/modules/admin/spawn_menu.dm:64
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();
        data["initValue"] = init_value;
        data["searchNames"] = name_search;
        data["regexSearch"] = regex_search;
        data["fancyTypes"] = fancy_types;
        data["includeAbstracts"] = include_abstracts;
        data["query"] = query;
        search(data);
        return data;
    }

    // tg: code/modules/admin/spawn_menu.dm:73
    public override async DmTask<object> ui_assets(mob user = null)
    {
        // list(get_asset_datum(/datum/asset/json/spawn_menu)): the atoms are searched here (see the file's note), nothing is fetched
        return Dm.list();
    }

    // tg: code/modules/admin/spawn_menu.dm:81  /datum/asset/json/spawn_menu/generate(): the type -> name list
    private static DmList types_list()
    {
        ref DmList types_list = ref TgState.Current.spawn_menu__types_list;
        if (types_list == null)
        {
            DmList local_types = Dm.list();
            foreach (Type atom_type in Dm.each_cast<Type>(subtypesof(typeof(atom))))
                local_types[atom_type] = Dm.initial(atom_type, (atom p) => p.name) ?? "";
            types_list = local_types;
        }
        return types_list;
    }

    // tg: SpawnSearch.tsx:93-166  the amount suffix, the regex mode, the "*" and "!" finalizers, the name search and the abstract types;
    // fills "results" (the first matches: their path, the path as shown with the fancy replacements, their name, whether abstract),
    // "total" and "invalid"
    private void search(DmList data)
    {
        DmList results = Dm.list();
        float total = 0;
        bool invalid = false;
        float spawn_amount = 1;

        string filter_query = query;
        // the amount suffix (":5" of "query:5")
        Match amount_match = Regex.Match(query, @"^(.+):(\d+)$");
        string[] possible_amount_data = query.Split(':');
        string amount_element = possible_amount_data[possible_amount_data.Length - 1];
        if (possible_amount_data.Length > 1 && double.TryParse(amount_element, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double amount_number))
        {
            if (amount_number <= 0)
                invalid = true;
            else
                spawn_amount = (float)amount_number;
        }

        Regex query_regex = null;
        if (Dm.truthy(regex_search))
        {
            try
            {
                query_regex = new Regex(query.Length > 0 && amount_match.Success ? amount_match.Groups[1].Value.TrimEnd() : query, RegexOptions.NonBacktracking, TimeSpan.FromMilliseconds(50));
            }
            // NonBacktracking matches in linear time, so no pattern can stall the scan of every type; it refuses a few constructs
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
            {
                invalid = true;
            }
        }

        bool searchable = !invalid;
        if (amount_match.Success)
        {
            if (double.Parse(amount_match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) <= 0)
                searchable = false;
            filter_query = amount_match.Groups[1].Value.TrimEnd();
        }
        if (filter_query.Length == 0 || (Dm.truthy(regex_search) && query_regex == null))
            searchable = false;

        if (searchable)
        {
            Func<string, bool> matches;
            if (Dm.truthy(regex_search))
                matches = x => { try { return query_regex.IsMatch(x); } catch (RegexMatchTimeoutException) { return false; } };
            else
            {
                char finalizer = filter_query[filter_query.Length - 1];
                if (finalizer == '*' || finalizer == '!')
                    filter_query = filter_query.Substring(0, filter_query.Length - 1);
                string lowered = filter_query.ToLowerInvariant();
                if (finalizer == '!')
                    matches = x => x.ToLowerInvariant().Contains(lowered) && x.ToLowerInvariant().LastIndexOf(lowered, StringComparison.Ordinal) == x.Length - lowered.Length;
                else if (finalizer == '*')
                    matches = x => x.ToLowerInvariant().Contains(lowered) && !x.Substring(x.ToLowerInvariant().LastIndexOf(lowered, StringComparison.Ordinal)).Contains('/');
                else
                    matches = x => x.ToLowerInvariant().Contains(lowered);
            }

            DmList types = types_list();
            DmList abstracts = get_abstract_types() as DmList;
            foreach (object key in Dm.each(types))
            {
                string typepath = Dm.text("[]", key);
                string name = Dm.text("[]", types[key]);
                bool is_abstract = Dm.truthy(abstracts[key]);
                // the regex mode tests the path, and the name when the name search is on, and does not look at the abstract types
                bool hit = Dm.truthy(regex_search)
                    ? matches(typepath) || (Dm.truthy(name_search) && matches(name))
                    : (matches(typepath) || (Dm.truthy(name_search) && matches(name))) && (Dm.truthy(include_abstracts) || !is_abstract);
                if (!hit)
                    continue;
                total++;
                if (results.len < MAX_RESULTS)
                    results.Add(Dm.list(Dm.list(Dm.kv("typepath", typepath), Dm.kv("display", Dm.truthy(fancy_types) ? fancy_path(typepath) : typepath), Dm.kv("name", name), Dm.kv("abstract", is_abstract ? TRUE : FALSE))));
            }
        }

        data["results"] = results;
        data["total"] = total;
        data["invalid"] = invalid ? TRUE : FALSE;
        data["amount"] = spawn_amount;
    }

    // SpawnSearch.tsx:373  the path with the last prefix of the fancy replacements that starts it swapped for its fancy text
    private static string fancy_path(string typepath)
    {
        string matching_key = null;
        DmList replacements = GLOB.fancy_type_replacements;
        foreach (object key in Dm.each(replacements))
        {
            string text = Dm.text("[]", key);
            if (typepath.StartsWith(text, StringComparison.Ordinal))
                matching_key = text;
        }
        if (matching_key == null)
            return typepath;
        foreach (object key in Dm.each(replacements))
        {
            if (Dm.text("[]", key) == matching_key)
                return Dm.text("[]", replacements[key]) + typepath.Substring(matching_key.Length);
        }
        return typepath;
    }
}
