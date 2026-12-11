using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/PetBuilder.tsx: Pet Day's pet designer (the species and the
// pet, its name, gender, carrier colour and trick). The carriers' pictures are their GAGS icon and state (DV1336), drawn by the kit's icon
// box. Engine-free. Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class PetBuilder
{
    // tg: PetBuilder.tsx:62
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        IReadOnlyList<UiValue> petOptions = data.Arr("pet_options");
        List<string> petTypes = data.Arr("pet_types").Select(t => t.AsStr("")).ToList();
        IReadOnlyList<UiValue> carrierOptions = data.Arr("carrier_options");
        List<string> emotes = data.Arr("pet_possible_emotes").Select(e => e.AsStr("")).ToList();

        string specie = c.UseState("selectedSpecie", data.Str("pet_specie"));
        List<UiValue> filtered = petOptions.Where(p => p.Str("pet_specie") == specie).ToList();
        string path = c.UseState("selectedPath", data.Str("pet_path"));
        UiValue pet = filtered.FirstOrDefault(p => p.Str("pet_path") == path) ?? filtered.FirstOrDefault();
        string carrier = c.UseState("selectedCarrier", data.Str("pet_carrier"));
        string name = c.UseState("selectedName", data.Str("pet_name"));
        string gender = c.UseState("selectedGender", data.Str("pet_gender"));
        string trickName = c.UseState("trickName", data.Str("pet_trick_name"));
        string[] sequences = { c.UseState("move0", "none"), c.UseState("move1", "none"), c.UseState("move2", "none") };

        // tg: :104  ScrollPetSpecies: the next or previous species, its first pet
        void ScrollSpecies(int dir)
        {
            int at = petTypes.IndexOf(specie);
            string next = petTypes[(at + dir + petTypes.Count) % petTypes.Count];
            c.SetState("selectedSpecie", next);
            c.SetState("selectedPath", petOptions.FirstOrDefault(p => p.Str("pet_specie") == next)?.Str("pet_path") ?? "");
        }

        // tg: :115  ScrollPetOptions
        void ScrollPets(int dir)
        {
            if (pet == null)
                return;
            int at = filtered.IndexOf(pet);
            c.SetState("selectedPath", filtered[(at + dir + filtered.Count) % filtered.Count].Str("pet_path"));
        }

        UiNode finalize = new UiNode(UiKind.Button)
        {
            Key = "finalize", Color = "green", FontSize = "27px", Icon = "paw", Text = "Finalize Pet!",
            OnClick = () => c.Act("finalize_pet",
                ("selected_path", pet?.Str("pet_path")),
                ("selected_trick_name", trickName),
                ("selected_trick_moves", UiValue.ListOf(sequences.Select(UiValue.Of))),
                ("selected_pet_name", name),
                ("selected_gender", gender),
                ("selected_specie", specie),
                ("selected_carrier", carrier)),
        };

        return c.Window(665, 325, "Create Your Pet!", new UiNode(UiKind.Stack) { Key = "body" }.With(
            new UiNode(UiKind.StackItem) { Key = "left", Width = "50%" }.With(new UiNode(UiKind.Stack) { Vertical = true }.With(
                new UiNode(UiKind.StackItem) { Key = "selector" }.With(PetSelector(specie, pet, ScrollSpecies, ScrollPets)),
                new UiNode(UiKind.StackItem) { Key = "finalize" }.With(new UiNode(UiKind.Section) { TextAlign = "center" }.With(finalize)))),
            new UiNode(UiKind.StackItem) { Key = "right", Grow = 1 }.With(new UiNode(UiKind.Section) { Width = "350px" }.With(
                PetDetails(c, name, gender),
                new UiNode(UiKind.Stack) { Key = "bottom" }.With(
                    new UiNode(UiKind.StackItem) { Key = "carriers", Width = "80px" }.With(CarrierSelector(c, carrier, carrierOptions)),
                    new UiNode(UiKind.StackItem) { Key = "tricks", Grow = 1 }.With(TrickSequence(c, trickName, sequences, emotes)))))));
    }

    // tg: :190  PetSelector: the species with its arrows, the pet's picture with its arrows
    private static UiNode PetSelector(string specie, UiValue pet, Action<int> scrollSpecies, Action<int> scrollPets) =>
        new UiNode(UiKind.Section) { Key = "petSelector" }.With(new UiNode(UiKind.Stack) { Vertical = true }.With(
            new UiNode(UiKind.StackItem) { Key = "species" }.With(new UiNode(UiKind.Stack).With(
                new UiNode(UiKind.StackItem).With(new UiNode(UiKind.Button) { Key = "specie-prev", Color = "transparent", Icon = "arrow-left", OnClick = () => scrollSpecies(-1) }),
                new UiNode(UiKind.StackItem) { Grow = 1, TextAlign = "center" }.With(new UiNode(UiKind.Box) { Key = "specie", FontSize = "16px", TextAlign = "center", Text = specie }),
                new UiNode(UiKind.StackItem).With(new UiNode(UiKind.Button) { Key = "specie-next", Color = "transparent", Icon = "arrow-right", OnClick = () => scrollSpecies(1) }))),
            pet == null ? null : new UiNode(UiKind.StackItem) { Key = "pet" }.With(new UiNode(UiKind.Stack) { Align = "center" }.With(
                new UiNode(UiKind.StackItem).With(new UiNode(UiKind.Button) { Key = "pet-prev", Color = "transparent", Icon = "arrow-left", OnClick = () => scrollPets(-1) }),
                new UiNode(UiKind.StackItem) { Grow = 1, TextAlign = "center" }.With(new UiNode(UiKind.Box)
                {
                    Key = "pet-icon", DmIcon = pet.Str("pet_icon"), DmIconState = pet.Str("pet_icon_state"), Width = "11em", Height = "11em", Tooltip = pet.Str("pet_name"),
                }),
                new UiNode(UiKind.StackItem).With(new UiNode(UiKind.Button) { Key = "pet-next", Color = "transparent", Icon = "arrow-right", OnClick = () => scrollPets(1) })))));

    // tg: :262  PetDetails: the name and the gender
    private static UiNode PetDetails(TguiContext c, string name, string gender) => new UiNode(UiKind.Stack) { Key = "details", Vertical = true }.With(
        new UiNode(UiKind.StackItem) { Key = "name-label" }.With(new UiNode(UiKind.Box) { FontSize = "16px", Text = "Pet Name" }),
        new UiNode(UiKind.StackItem) { Key = "name" }.With(new UiNode(UiKind.Input)
        {
            Key = "pet-name", Width = "220px", MaxLength = 30, TextValue = name ?? "", OnInput = v => c.Local.SetQuiet("selectedName", v ?? ""),
        }),
        new UiNode(UiKind.StackItem) { Key = "gender-label" }.With(new UiNode(UiKind.Box) { FontSize = "16px", Text = "Pet Gender" }),
        new UiNode(UiKind.StackItem) { Key = "gender" }.With(new UiNode(UiKind.Stack).With(
            GenderButton(c, gender, "male", "mars"), GenderButton(c, gender, "female", "venus"), GenderButton(c, gender, "neuter", "neuter"))));

    private static UiNode GenderButton(TguiContext c, string gender, string value, string icon) => new UiNode(UiKind.StackItem) { Key = value, Grow = 1 }.With(
        new UiNode(UiKind.Button) { Key = "gender-" + value, Selected = gender == value, Icon = icon, OnClick = () => c.SetState("selectedGender", value) });

    // tg: :360  CarrierSelector: a button with each carrier colour's picture
    private static UiNode CarrierSelector(TguiContext c, string carrier, IReadOnlyList<UiValue> options) => new UiNode(UiKind.Stack) { Key = "carrierList", Vertical = true }.With(
        options.Select(option => new UiNode(UiKind.StackItem) { Key = "carrier:" + option.Str("carrier_color") }.With(new UiNode(UiKind.Button)
        {
            Key = "carrier-" + option.Str("carrier_color"),
            Selected = option.Str("carrier_color") == carrier,
            Tooltip = option.Str("carrier_color"),
            OnClick = () => c.SetState("selectedCarrier", option.Str("carrier_color")),
        }.With(new UiNode(UiKind.Box) { DmIcon = option.Str("carrier_icon"), DmIconState = option.Str("carrier_icon_state"), Width = "32px", Height = "32px" }))));

    // tg: :312  TrickSequence: the trick's name (renamed by its button) and its three moves
    private static UiNode TrickSequence(TguiContext c, string trickName, string[] sequences, List<string> emotes)
    {
        var moves = new UiNode(UiKind.LabeledList) { Key = "moves" };
        var options = new List<string> { "none" };
        options.AddRange(emotes);
        for (int i = 0; i < sequences.Length; i++)
        {
            int index = i;
            moves.With(new UiNode(UiKind.LabeledItem) { Key = "move" + i, Label = "Move " + (i + 1) }.With(new UiNode(UiKind.Dropdown)
            {
                Key = "move-dropdown" + i, Options = options, TextValue = sequences[i], OnSelected = v => c.SetState("move" + index, v),
            }));
        }
        return new UiNode(UiKind.Section)
        {
            Key = "trick",
            Title = trickName,
            // tg's Button.Input "Rename": the typed name is the trick's on Enter
            Buttons = new UiNode(UiKind.Input) { Key = "trick-name", TextValue = trickName, Tooltip = "Rename", OnInput = v => c.Local.SetQuiet("typedTrick", v ?? ""), OnEnter = () => c.SetState("trickName", c.UseState("typedTrick", trickName)) },
        }.With(moves);
    }
}
