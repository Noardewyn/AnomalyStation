using System.Globalization;
using System.Linq;
using Godot;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Audio;
using Anomaly.Client.Shared.Speech;
using Anomaly.Client.Shared.World;
using Anomaly.Client.Speech;
using I18n = Anomaly.Core.DmShim.I18n;

namespace Anomaly.Client.Hud;

/// <summary>
/// The Settings window (D70, D53; D282: the client's own options only, in tabs, opened by F10, the Esc menu and the lobby's Settings):
/// Gameplay (the camera, the highlights, the chat translator), Controls (the mouse and the keys: click an action, press the new key;
/// Escape cancels), Graphics (the display, the quality preset, the post-processing), Audio (D296), TTS/STT, Interface (the HUD, the
/// windows and their scales), Accessibility (the colourblind palette of the health HUD, the zone labels and the hatching, the strength
/// limit of fullscreen effects) and Developer, as most games group them (the owner, 2026-11-08). Changes apply at once and are announced with
/// <see cref="Changed"/> so that the scene can save the file. It is moved, resized and closed as every window (<see cref="WindowChrome"/>).
/// </summary>
public partial class OptionsPanel : PanelContainer
{
    private PlayOptions _options;
    private PlayAction? _capturing;
    private readonly ModifierTap _modifierCapture = new(); // ui-overhaul.md section 5: a Shift or Ctrl binds itself only when it was alone
    private readonly Dictionary<PlayAction, Button> _bindButtons = new();
    private readonly Dictionary<PlayAction, Control> _bindRows = new();
    private bool _bothKeyModes; // the keys page also lists the inventory keys of the mode the server is not running
    private Label _hint;
    // the rows whose explanation names a key: rewritten when the bindings change (RefreshKeyTips)
    private (Control Eat, Control Sit, Control Walk, Control Preset, Control Cursor, Control ActionRow) _keyTipRows;
    private Label _ttsStatus;
    private Label _sttStatus;
    private Button _ttsDelete;
    private Button _sttDelete;
    private Label _translationStatus;
    private Button _translationDelete;
    private bool _building;
    private readonly List<Action> _groupHeaders = new();

    /// <summary>An option or a binding changed.</summary>
    public event Action Changed;

    /// <summary>D309: Test pressed; true: as heard over the radio.</summary>
    public event Action<bool> VoiceTested;

    /// <summary>The achievement sound was picked: play it once (tg's sound_achievement apply_to_client_updated).</summary>
    public event Action<string> AchievementSoundTested;

    /// <summary>D310: the player asked to delete a model's downloaded files (the scene lets its engine go, then deletes them).</summary>
    public event Action<SpeechModel> ModelDeleteRequested;

    public bool IsOpen => Visible;

    public void Bind(PlayOptions options, WindowChrome chrome)
    {
        _options = options;
        Name = "Settings";
        Visible = false;
        _building = true;
        AddThemeStyleboxOverride("panel", PanelStyle.Dark());
        Theme = MenuStyle.Theme; // the Esc menu's look (the owner, 2026-10-28)
        chrome.MinSize = new Vector2(420, 300);
        var column = new VBoxContainer();
        AddChild(column);
        column.AddChild(_titleBar = MenuStyle.Restyle(chrome.TitleBar("Settings", () => Visible = false))); // DV740: retinted with the theme
        var tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddChild(tabs);
        column.AddChild(chrome.Grip());

        // the owner (2026-11-08): the tabs of most games, each setting in its own one
        VBoxContainer gameplay = Tab(tabs, "Gameplay");
        VBoxContainer camera = Group(gameplay, "gameplay.camera", I18n.T("Camera"), true);
        camera.AddChild(Slider("Field of view", PlayOptions.MinFov, PlayOptions.MaxFov, 1, options.FovDegrees, v => options.FovDegrees = (float)v, " deg"));
        camera.AddChild(Check("Head bob", options.HeadBob, v => options.HeadBob = v));
        camera.AddChild(Check("Camera shake", options.CameraShake, v => options.CameraShake = v));
        VBoxContainer views = Group(gameplay, "gameplay.zero_gravity", I18n.T("Zero gravity and third person"), false);
        views.AddChild(Level("Zero gravity: the eye floats", options.ZeroGBob, v => options.ZeroGBob = v));
        views.AddChild(Level("Zero gravity: the view leans into a glide", options.ZeroGRoll, v => options.ZeroGRoll = v));
        views.AddChild(Check("Third person: shade what your character cannot see", options.ThirdPersonFov, v => options.ThirdPersonFov = v));
        views.AddChild(Slider("Third person free look: face the aim after a shot", 0, PlayOptions.MaxAimFacingSeconds, 0.1, options.AimFacingSeconds, v => options.AimFacingSeconds = (float)v, " s"));
        VBoxContainer highlights = Group(gameplay, "gameplay.highlights", I18n.T("Highlights"), true);
        highlights.AddChild(Check("Names over other players' heads", options.PlayerNames, v => options.PlayerNames = v));
        highlights.AddChild(Check("Outline the floor tile under the crosshair", options.HighlightTile, v => options.HighlightTile = v));
        highlights.AddChild(Check("Outline the thing under the crosshair", options.HighlightThing, v => options.HighlightThing = v));
        // D319: the chat translator, off until turned on; turning it on downloads the chosen language's models
        VBoxContainer chat = Group(gameplay, "gameplay.chat_translation", I18n.T("Chat translation"), false);
        chat.AddChild(Check("Translate other players' chat lines, the original under the translation (Tencent's Hy-MT3 model, Apache-2.0)", options.ChatTranslation, v =>
        {
            options.ChatTranslation = v;
            if (v)
                EnsureTranslation();
        }));
        var translation = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach ((string code, string name) in ChatTranslation.Targets)
        {
            translation.AddItem(name);
            translation.SetItemMetadata(translation.ItemCount - 1, code);
            if (code == options.ChatTranslationLanguage)
                translation.Selected = translation.ItemCount - 1;
        }
        translation.ItemSelected += index => Apply(() => options.ChatTranslationLanguage = translation.GetItemMetadata((int)index).AsString());
        chat.AddChild(Row("Translate the chat into", translation));
        chat.AddChild(_translationStatus = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart });
        _translationDelete = new Button { Text = "Delete the downloaded translation files", FocusMode = FocusModeEnum.None, Visible = false, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        _translationDelete.Pressed += () =>
        {
            if (SpeechDownloads.CanDelete(ChatTranslation.Model))
                ModelDeleteRequested?.Invoke(ChatTranslation.Model);
        };
        chat.AddChild(_translationDelete);

        VBoxContainer controls = Tab(tabs, "Controls");
        controls.AddChild(Slider("Mouse sensitivity", 1, 60, 1, options.MouseSensitivity * 10000, v => options.MouseSensitivity = (float)(v / 10000.0), string.Empty));
        // DV720: a preset loads its keys over the player's, as "Default keys" does; Default is the port's own keys
        var preset = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        preset.AddItem("SS14-style (default)");
        preset.AddItem("Classic TG");
        preset.AddItem("SS14 faithful"); // DV871
        preset.Selected = (int)options.ControlPreset;
        // DV723, DV724: the SS14-style preset's fill-ins; a preset sets them, the player may change them after
        CheckButton eat = Tip(Check("Use in hand: eat, drink, open", options.UseInHandOnSelf, v => options.UseInHandOnSelf = v), SettingsHints.UseInHand(options.Bindings));
        CheckButton sit = Tip(Check("Interact to sit", options.InteractToSit, v => options.InteractToSit = v), SettingsHints.InteractToSit(options.Bindings));
        _keyTipRows.Eat = eat;
        _keyTipRows.Sit = sit;
        CheckButton walkHold = Tip(Check("Hold to switch walk and run", options.WalkHold, v => options.WalkHold = v), SettingsHints.WalkHold(options.Bindings));
        _keyTipRows.Walk = walkHold;
        preset.ItemSelected += index => Apply(() =>
        {
            options.LoadControlPreset((ControlPreset)index);
            eat.SetPressedNoSignal(options.UseInHandOnSelf);
            sit.SetPressedNoSignal(options.InteractToSit);
            walkHold.SetPressedNoSignal(options.WalkHold);
            RefreshBindings();
        });
        controls.AddChild(_keyTipRows.Preset = Tip(Row("Control preset", preset), SettingsHints.Presets()));
        controls.AddChild(walkHold);
        controls.AddChild(eat);
        controls.AddChild(sit);
        controls.AddChild(_keyTipRows.Cursor = Tip(Check("Hold for free cursor", options.FreeCursorHold, v => options.FreeCursorHold = v), SettingsHints.FreeCursor(options.Bindings))); // DV721

        controls.AddChild(Heading("Keys: click an action, then press a key or a mouse button"));
        // the belt hotbar's ten keys and the slot keys' six are one function in two server modes; the page lists the mode in use (the Hotbar keys with
        // the belt hotbar, the Slot keys with the slot keys), and this lists both
        var bothModes = new CheckButton { Text = I18n.T("Also list the other inventory key mode"), TooltipText = I18n.T("The server runs either the belt hotbar (Hotbar 1 to 0) or the slot keys (Slot: ...); only the keys of the one running are listed. Turn this on to see and change the other's too.") };
        bothModes.Toggled += pressed =>
        {
            _bothKeyModes = pressed;
            ShowBindingRows();
        };
        controls.AddChild(bothModes);
        VBoxContainer rows = controls;
        string category = null;
        foreach (PlayAction action in KeyBindings.AllActions)
        {
            if (action == PlayAction.BlobBlobbernaut) // DV918: the blob keys, a group of their own
                controls.AddChild(Tip(Heading("Blob"), "Only while you are the blob's overmind, where they come before the keys above; they may share a key with what only a body does (drop, interact, quick equip, stop pulling, the belt bar)."));
            // D430: tg's keybinding datums the game has no key of its own for, a folding group per tg category (the emotes are many: folded at first)
            if (TgKeybindings.Of(action) is TgKeybinding kb && kb.Category != category)
            {
                category = kb.Category;
                rows = Group(controls, "controls.tg." + category.ToLowerInvariant(), TgKeybindings.CategoryTitle(category), category != TgKeybindings.EmoteCategory);
            }
            var row = new HBoxContainer();
            row.AddChild(new Label { Text = KeyBindings.TitleOf(action), CustomMinimumSize = new Vector2(240, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart });
            var button = new Button { CustomMinimumSize = new Vector2(200, 0), Text = KeysText(action) };
            button.SetMeta(KeyRowMeta, true); // a folded group counts its keys as settings
            PlayAction captured = action;
            button.Pressed += () => BeginCapture(captured);
            row.AddChild(button);
            _bindButtons[action] = button;
            _bindRows[action] = row;
            // two small buttons: back to the preset's own keys for this action, and no key at all
            row.AddChild(SmallButton("↺", "Restore this action's keys of the control preset", () => RestoreKeys(captured)));
            row.AddChild(SmallButton("✕", "Unbind: no key does this action", () => UnbindKeys(captured)));
            rows.AddChild(row);
        }
        _hint = new Label { Text = string.Empty };
        controls.AddChild(_hint);
        var defaults = new Button { Text = "Default keys", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        defaults.Pressed += () =>
        {
            _options.Bindings = KeyBindings.Preset(_options.ControlPreset);
            RefreshBindings();
            Changed?.Invoke();
        };
        controls.AddChild(defaults);

        // D288: a preset sets every setting under it; changing one of them makes the player's own set, custom
        VBoxContainer graphics = Tab(tabs, "Graphics");
        Group(graphics, "graphics.display", I18n.T("Display"), true).AddChild(Row("Fullscreen resolution", Resolutions(options)));
        string[] qualityNames = RenderPreset.All.Select(p => p.Name).Append(RenderPreset.CustomName).ToArray();
        var quality = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (string name in qualityNames)
            quality.AddItem(name);
        quality.Selected = Math.Max(0, Array.IndexOf(qualityNames, options.Quality));
        Group(graphics, "graphics.quality", I18n.T("Quality"), true).AddChild(Row("Preset", quality));
        VBoxContainer details = Group(graphics, "graphics.quality_details", I18n.T("Quality details"), false);
        var picks = new List<(GraphicsSetting Setting, OptionButton Pick)>();
        void ShowSettings()
        {
            foreach ((GraphicsSetting setting, OptionButton pick) in picks)
                pick.Selected = Math.Max(0, Array.FindIndex(setting.Choices, c => c.Value == setting.Get(options.Graphics)));
        }
        foreach (GraphicsSetting setting in GraphicsSetting.All)
        {
            var pick = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            foreach ((string label, int _) in setting.Choices)
                pick.AddItem(label);
            pick.ItemSelected += index => Apply(() =>
            {
                options.SetGraphics(setting, setting.Choices[(int)index].Value);
                quality.Selected = qualityNames.Length - 1;
            });
            picks.Add((setting, pick));
            details.AddChild(Row(setting.Title, pick));
        }
        ShowSettings();
        quality.ItemSelected += index => Apply(() =>
        {
            options.Quality = qualityNames[(int)index];
            ShowSettings();
        });
        // D298: the post-processing look, a style beside the preset
        VBoxContainer picture = Group(graphics, "graphics.picture", I18n.T("Picture"), true);
        picture.AddChild(Choice("Tonemapping", PostLook.Tonemaps, options.Tonemap, v => options.Tonemap = v));
        picture.AddChild(Slider("Bloom strength", 0, 300, 10, options.BloomPercent, v => options.BloomPercent = (int)v, "%"));
        VBoxContainer effects = Group(graphics, "graphics.effects", I18n.T("Color and effects"), false);
        effects.AddChild(Slider("Saturation", 0, 200, 5, options.SaturationPercent, v => options.SaturationPercent = (int)v, "%"));
        effects.AddChild(Slider("Contrast", 50, 150, 5, options.ContrastPercent, v => options.ContrastPercent = (int)v, "%"));
        effects.AddChild(Slider("Cool shadows, warm lights", 0, 100, 5, options.SplitTonePercent, v => options.SplitTonePercent = (int)v, "%"));
        effects.AddChild(Choice("Darkness in the distance", PostLook.Fogs, options.FogTiles, v => options.FogTiles = v));
        effects.AddChild(Slider("Film grain", 0, 100, 5, options.GrainPercent, v => options.GrainPercent = (int)v, "%"));
        effects.AddChild(Slider("Vignette", 0, 100, 5, options.VignettePercent, v => options.VignettePercent = (int)v, "%"));
        effects.AddChild(Choice("Bloom threshold", PostLook.BloomThresholds, options.BloomThresholdPercent, v => options.BloomThresholdPercent = v));
        effects.AddChild(Choice("Edge outlines", PostLook.Outlines, options.OutlineWidth, v => options.OutlineWidth = v));
        effects.AddChild(Slider("Edge outline strength", 0, 100, 5, options.OutlinePercent, v => options.OutlinePercent = (int)v, "%"));

        VBoxContainer audio = Tab(tabs, "Audio");
        audio.AddChild(Heading(I18n.T("Volume")));
        VBoxContainer volume = Framed(audio);
        volume.AddChild(Slider("Master", 0, 100, 5, options.MasterVolumePercent, v => options.MasterVolumePercent = (int)v, "%"));
        volume.AddChild(Slider("Effects (steps, doors, weapons, machines)", 0, 100, 5, options.EffectsVolumePercent, v => options.EffectsVolumePercent = (int)v, "%"));
        volume.AddChild(Slider("Ambience (the area's tracks and odd noises)", 0, 100, 5, options.AmbienceVolumePercent, v => options.AmbienceVolumePercent = (int)v, "%"));
        volume.AddChild(Slider("Ship hum", 0, 100, 5, options.ShipHumVolumePercent, v => options.ShipHumVolumePercent = (int)v, "%"));
        volume.AddChild(Slider("Music", 0, 100, 5, options.MusicVolumePercent, v => options.MusicVolumePercent = (int)v, "%"));
        volume.AddChild(Slider("Interface", 0, 100, 5, options.InterfaceVolumePercent, v => options.InterfaceVolumePercent = (int)v, "%"));
        volume.AddChild(Slider("OOC message ping (0: off)", 0, 100, 5, options.OocPingVolumePercent, v => options.OocPingVolumePercent = (int)v, "%"));
        volume.AddChild(Check("Room echo (reverb)", options.Reverb, v => options.Reverb = v));
        var achievement = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (string choice in AchievementSounds.Choices)
            achievement.AddItem(choice);
        achievement.Selected = Math.Max(0, Array.IndexOf(AchievementSounds.Choices, options.AchievementSound));
        achievement.ItemSelected += index => Apply(() =>
        {
            options.AchievementSound = AchievementSounds.Choices[index];
            AchievementSoundTested?.Invoke(options.AchievementSound);
        });
        volume.AddChild(Row("Achievement sound", achievement));

        // D307: both are off until the player turns them on; turning one on downloads its model
        VBoxContainer speech = Tab(tabs, "TTS/STT");
        VBoxContainer tts = Group(speech, "speech.text_to_speech", I18n.T("Text to speech"), true);
        tts.AddChild(Check("Text to speech: voice what characters say", options.TextToSpeech, v =>
        {
            options.TextToSpeech = v;
            if (v)
                SpeechDownloads.Ensure(SpeechModel.Tts);
        }));
        tts.AddChild(_ttsStatus = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart });
        tts.AddChild(_ttsDelete = DeleteButton(SpeechModel.Tts));
        tts.AddChild(Slider("Voices volume", 0, 100, 5, options.SpeechVolumePercent, v => options.SpeechVolumePercent = (int)v, "%"));
        // D309: hear the voice and the radio's effect; the voice and its pitch are the character's (Character Setup, D311)
        tts.AddChild(new Label { Text = "Test (your character's voice once it has spoken, else a sample voice)", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var tests = new HBoxContainer();
        var test = new Button { Text = "Test voice", FocusMode = FocusModeEnum.None };
        test.Pressed += () => VoiceTested?.Invoke(false);
        var testRadio = new Button { Text = "Test over the radio", FocusMode = FocusModeEnum.None };
        testRadio.Pressed += () => VoiceTested?.Invoke(true);
        tests.AddChild(test);
        tests.AddChild(testRadio);
        tts.AddChild(tests);
        // D308: tg's radio TTS preferences
        var radio = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        radio.AddItem("All channels", (int)RadioSpeech.All);
        radio.AddItem("Departmental channels only", (int)RadioSpeech.Departmental);
        radio.AddItem("Off", (int)RadioSpeech.Off);
        radio.Selected = (int)options.RadioSpeech;
        radio.ItemSelected += index => Apply(() => options.RadioSpeech = (RadioSpeech)(int)index);
        VBoxContainer radioVoices = Group(speech, "speech.radio_voices", I18n.T("Radio voices"), false);
        radioVoices.AddChild(Row("Voice the radio", radio));
        radioVoices.AddChild(Slider("Radio voices volume", 0, 100, 5, options.RadioSpeechVolumePercent, v => options.RadioSpeechVolumePercent = (int)v, "%"));
        radioVoices.AddChild(Check("Hear your own radio lines", options.HearOwnRadio, v => options.HearOwnRadio = v));
        VBoxContainer stt = Group(speech, "speech.speech_to_text", I18n.T("Speech to text"), true);
        stt.AddChild(Check("Speech to text: hold the push to talk key and speak to type", options.SpeechToText, v =>
        {
            options.SpeechToText = v;
            if (v)
                SpeechDownloads.Ensure(SpeechModel.SttFor(options.RecognitionLanguages()));
        }));
        stt.AddChild(_sttStatus = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart });
        _sttDelete = new Button { Text = "Delete the downloaded speech to text files", FocusMode = FocusModeEnum.None, Visible = false, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        _sttDelete.Pressed += () =>
        {
            foreach (SpeechModel model in SttModels.Where(SpeechDownloads.CanDelete))
                ModelDeleteRequested?.Invoke(model);
        };
        stt.AddChild(_sttDelete);
        // D313: speech to text in one chosen language, or the closest picked one
        _recognition = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _recognition.ItemSelected += index => Apply(() => options.SpeechToTextLanguage = _recognition.GetItemMetadata((int)index).AsString());
        stt.AddChild(Row("Speech to text language", _recognition));
        VBoxContainer voiced = Group(speech, "speech.languages", I18n.T("Languages"), false);
        voiced.AddChild(new Label { Text = "Languages to voice and recognize (a line in another language is not voiced)", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var languages = new GridContainer { Columns = 3 };
        Describe(languages, "Languages to voice and recognize", () => "any of " + string.Join(", ", SpeechLanguages.All.Select(l => l.Name)));
        foreach ((string code, string name) in SpeechLanguages.All)
        {
            var pick = new CheckBox { Text = name, ButtonPressed = options.SpeechLanguageCodes.Contains(code) };
            pick.Toggled += on => Apply(() =>
            {
                options.SpeechLanguageCodes.Remove(code);
                if (on)
                    options.SpeechLanguageCodes.Add(code);
                FillRecognitionLanguages(options);
            });
            languages.AddChild(pick);
        }
        voiced.AddChild(languages);
        FillRecognitionLanguages(options);

        BuildInterfaceTab(Tab(tabs, "Interface"), options); // OptionsPanel.Interface.cs: its sections and each feature's rows
        BuildChatTab(Tab(tabs, "Chat"), options); // OptionsPanel.Highlights.cs: tg's chat panel settings (chat.md 7.3)

        VBoxContainer access = Tab(tabs, "Accessibility");
        var palette = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        palette.AddItem("Standard: green to red", (int)ColorblindMode.Off);
        palette.AddItem("Colourblind: red-green", (int)ColorblindMode.RedGreen);
        palette.AddItem("Colourblind: blue-yellow", (int)ColorblindMode.BlueYellow);
        palette.AddItem("Colourblind: grey", (int)ColorblindMode.Mono);
        palette.Selected = (int)options.Colorblind;
        palette.ItemSelected += index => Apply(() => options.Colorblind = (ColorblindMode)(int)index);
        access.AddChild(Row("Health HUD colours", palette));
        access.AddChild(Check("Health doll: text label per zone", options.ZoneLabels, v => options.ZoneLabels = v));
        access.AddChild(Check("Health doll: hatching by level", options.HatchCues, v => options.HatchCues = v));
        access.AddChild(Slider("Fullscreen effects strength", 0, 100, 5, options.FullscreenStrengthPercent, v => options.FullscreenStrengthPercent = (int)v, "%"));

        VBoxContainer developer = Tab(tabs, "Developer");
        developer.AddChild(Check("Port status: what you aim at (type, sprite) and coloured port balls", options.PortStatus, v => options.PortStatus = v));
        developer.AddChild(Slider("Dev windows scale", 50, 400, 10, options.DevUiScalePercent, v => options.DevUiScalePercent = (int)v, "%"));

        Vector2 screen = GetViewportRect().Size;
        var size = new Vector2(600, 620);
        chrome.Place((screen - size) / 2f, size);
        ApplyInterfaceTheme(); // DV740: the theme already in use (a later round of the same run raises no change)
        _groupHeaders.ForEach(show => show());
        _building = false;
    }

    // A tab of the window: its page scrolls when the window is smaller than it.
    private VBoxContainer Tab(TabContainer tabs, string title)
    {
        (_describeTab, _describeGroup) = (title, ""); // the guidebook's Settings page (OptionsPanel.Guidebook.cs)
        var scroll = new WheelScrollContainer { Name = title.Replace('/', ' '), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; // a node name has no '/'
        var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (string side in new[] { "margin_left", "margin_top", "margin_right", "margin_bottom" })
            margin.AddThemeConstantOverride(side, 8);
        scroll.AddChild(margin);
        var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 6);
        margin.AddChild(box);
        tabs.AddChild(scroll);
        tabs.SetTabTitle(tabs.GetTabCount() - 1, title);
        return box;
    }

    // A named group of rows that folds: the header has the heading's look with ▾ (open) or ▸ (folded), takes a click across its full width and
    // turns gold under the pointer as a button does; folded, it says how many settings are inside. The rows go in the returned box.
    // The window remembers a group the player opened or folded against how it starts (PlayOptions.GroupsOpen, by the id).
    private const string KeyRowMeta = "key_row";

    private VBoxContainer Group(VBoxContainer page, string id, string title, bool startsOpen)
    {
        bool open = _options.GroupsOpen.GetValueOrDefault(id, startsOpen);
        _describeGroup = title;
        if (page.GetChildCount() > 0)
            page.AddChild(new Control()); // one more separation: 12 above a header that follows rows
        var header = new HBoxContainer { MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.PointingHand };
        Label name = Heading(string.Empty);
        var count = new Label();
        count.AddThemeColorOverride("font_color", MenuStyle.Dim);
        header.AddChild(name);
        header.AddChild(count);
        page.AddChild(header);
        VBoxContainer body = Framed(page);
        var frame = (Control)body.GetParent();
        static int Settings(Node node) => node is CheckButton or CheckBox or Godot.Range or OptionButton || node.HasMeta(KeyRowMeta) ? 1 : node.GetChildren().Sum(Settings);
        void Show()
        {
            name.Text = SettingsGroups.Title(title, open);
            count.Text = " " + SettingsGroups.Count(Settings(body));
            count.Visible = !open;
            frame.Visible = open;
        }
        header.GuiInput += input =>
        {
            if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                return;
            open = !open;
            if (open == startsOpen)
                _options.GroupsOpen.Remove(id);
            else
                _options.GroupsOpen[id] = open;
            Show();
            header.AcceptEvent();
            Changed?.Invoke();
        };
        header.MouseEntered += () => name.AddThemeColorOverride("font_color", MenuStyle.Accent);
        header.MouseExited += () => name.AddThemeColorOverride("font_color", MenuStyle.Heading);
        _groupHeaders.Add(Show); // the count is known once the rows are in
        return body;
    }

    // rows in the faint frame of a group
    private static VBoxContainer Framed(VBoxContainer page)
    {
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", MenuStyle.Frame());
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 6);
        frame.AddChild(body);
        page.AddChild(frame);
        return body;
    }

    public void Toggle() => Visible = !Visible;

    public override void _Process(double delta)
    {
        // ui-overhaul.md section 5: a capture's modifier no longer down (its release went elsewhere, the window lost the focus) is dropped, so the next tap binds
        _modifierCapture.Frame(0, _modifierCapture.Waiting is string waiting && Enum.TryParse(waiting, out Key held) && Input.IsPhysicalKeyPressed(held));
        if (Visible)
        {
            RefreshAutoWords(); // chat.md 7.3: the server's player info may come while the window is open
            ShowBindingRows(); // the server's inventory key mode may change while it is open
        }
        if (!Visible || _ttsStatus == null)
            return;
        _ttsStatus.Text = SpeechDownloads.Status(SpeechModel.Tts);
        _sttStatus.Text = SpeechDownloads.Status(SpeechModel.SttFor(_options.RecognitionLanguages()));
        // D310: a model's files can go once its option is off
        _ttsDelete.Visible = !_options.TextToSpeech && SpeechDownloads.CanDelete(SpeechModel.Tts);
        _sttDelete.Visible = !_options.SpeechToText && SttModels.Any(SpeechDownloads.CanDelete);
        _translationStatus.Text = SpeechDownloads.Status(ChatTranslation.Model);
        _translationDelete.Visible = !_options.ChatTranslation && SpeechDownloads.CanDelete(ChatTranslation.Model);
    }

    private static readonly SpeechModel[] SttModels = { SpeechModel.Stt, SpeechModel.Whisper };

    private static void EnsureTranslation() => SpeechDownloads.Ensure(ChatTranslation.Model);

    private Button DeleteButton(SpeechModel model)
    {
        var button = new Button { Text = $"Delete the downloaded {model.Title} files", FocusMode = FocusModeEnum.None, Visible = false, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        button.Pressed += () => ModelDeleteRequested?.Invoke(model);
        return button;
    }

    public override void _Input(InputEvent @event)
    {
        if (_capturing == null || !Visible)
            return;
        string name = null;
        if (@event is InputEventKey { Echo: false, PhysicalKeycode: Key.Shift or Key.Ctrl or Key.Alt } modifier)
        {
            // M9 slice C: Shift or Ctrl (slice 4E: or Alt) held with a key or a mouse button binds the pair (Shift_T, Ctrl_Q, Ctrl_MouseLeft, Alt_E); let go it binds itself,
            // only when it was alone (ui-overhaul.md section 5, ModifierTap: no other modifier down as it went down, nothing pressed while held,
            // a refused mouse press included); else the panel keeps waiting
            string own = modifier.PhysicalKeycode.ToString();
            if (modifier.Pressed)
                _modifierCapture.Arm(own, ModifierTap.OtherModifiers(own, modifier.ShiftPressed, modifier.CtrlPressed, modifier.AltPressed, modifier.MetaPressed), 0);
            if (modifier.Pressed || !_modifierCapture.ReleaseAlone(own))
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            name = own;
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false } key)
        {
            _modifierCapture.AnyPress(key.PhysicalKeycode.ToString());
            if (key.PhysicalKeycode == Key.Escape)
            {
                EndCapture("Cancelled.");
                GetViewport().SetInputAsHandled();
                return;
            }
            name = KeyBindings.NameOf(key.PhysicalKeycode.ToString(), key.ShiftPressed, key.CtrlPressed, key.AltPressed); // slice 4E: Alt too (Alt_E)
            if (PlayOptions.IsWindowScalePair(key.PhysicalKeycode.ToString(), key.CtrlPressed))
            {
                GetViewport().SetInputAsHandled(); // the game takes Ctrl with =, - and 0 before the bindings (the window scale): the panel keeps waiting
                return;
            }
        }
        else if (@event is InputEventMouseButton { Pressed: true } mouse)
        {
            _modifierCapture.AnyPress("Mouse" + mouse.ButtonIndex); // any button and a wheel notch, a refused press too: a Shift or Ctrl held meanwhile does not bind itself
            name = mouse.ButtonIndex switch
            {
                MouseButton.Left => "MouseLeft",
                MouseButton.Right => "MouseRight",
                MouseButton.Middle => "MouseMiddle",
                _ => null,
            };
            if (name == null)
                return; // the wheel and the other buttons: the panel scrolls
            // ui-overhaul.md section 5: only a press the game acts on for this action (KeyBindings.MouseBindingName)
            name = KeyBindings.MouseBindingName(_capturing.Value, name, mouse.ShiftPressed, mouse.CtrlPressed);
            if (name == null)
            {
                GetViewport().SetInputAsHandled(); // not taken: the panel keeps waiting for a key (Escape cancels)
                return;
            }
        }
        if (name == null || !KeyBindings.IsValidKeyName(name))
            return;
        PlayAction action = _capturing.Value;
        EndCapture(KeyBindings.BoundMessage(name, action, _options.Bindings.Bind(action, name)));
        RefreshBindings();
        Changed?.Invoke();
        GetViewport().SetInputAsHandled();
    }

    private static Button SmallButton(string text, string tip, Action pressed)
    {
        var button = new Button { Text = text, TooltipText = tip, CustomMinimumSize = new Vector2(32, 0), FocusMode = FocusModeEnum.None };
        button.Pressed += pressed;
        return button;
    }

    private void RestoreKeys(PlayAction action)
    {
        if (_capturing != null)
            EndCapture("Cancelled.");
        List<PlayAction> losers = _options.Bindings.RestoreStock(action, KeyBindings.Preset(_options.ControlPreset));
        _hint.Text = losers.Count == 0 ? $"'{KeyBindings.TitleOf(action)}' is back on its keys." : $"'{KeyBindings.TitleOf(action)}' is back on its keys; unbound: {string.Join(", ", losers.Select(KeyBindings.TitleOf))}.";
        RefreshBindings();
        Changed?.Invoke();
    }

    private void UnbindKeys(PlayAction action)
    {
        if (_capturing != null)
            EndCapture("Cancelled.");
        _options.Bindings.Unbind(action);
        _hint.Text = $"'{KeyBindings.TitleOf(action)}' is unbound.";
        RefreshBindings();
        Changed?.Invoke();
    }

    private void BeginCapture(PlayAction action)
    {
        _capturing = action;
        _modifierCapture.Drop(); // a modifier held from before the capture does not bind itself on its release
        _bindButtons[action].Text = "press a key...";
        _hint.Text = $"Press the new key for '{KeyBindings.TitleOf(action)}' (Escape cancels).";
    }

    private void EndCapture(string message)
    {
        _capturing = null;
        _hint.Text = message;
        RefreshBindings();
    }

    private void ShowBindingRows()
    {
        foreach ((PlayAction action, Control row) in _bindRows)
        {
            bool listed = _options.Bindings.Listed(action, _bothKeyModes);
            if (row.Visible != listed)
                row.Visible = listed;
        }
    }

    private void RefreshBindings()
    {
        foreach (var pair in _bindButtons)
            pair.Value.Text = KeysText(pair.Key);
        RefreshKeyTips();
    }

    // DV795: the action row's explanation names its keys (SettingsHints.ActionRowKeys)
    private static string ActionRowTip(KeyBindings bindings)
        => I18n.T("The row of action slots at the top left ([]) shows its empty slots too, not only the ones holding an action. Drag an action from the actions menu onto any slot.",
            SettingsHints.ActionRowKeys(bindings));

    // the explanations that name a key follow the bindings (a preset or a rebind changes them)
    private void RefreshKeyTips()
    {
        if (_keyTipRows.Eat == null)
            return;
        SetTip(_keyTipRows.Eat, SettingsHints.UseInHand(_options.Bindings));
        SetTip(_keyTipRows.Sit, SettingsHints.InteractToSit(_options.Bindings));
        SetTip(_keyTipRows.Walk, SettingsHints.WalkHold(_options.Bindings));
        SetTip(_keyTipRows.Preset, SettingsHints.Presets());
        SetTip(_keyTipRows.Cursor, SettingsHints.FreeCursor(_options.Bindings));
        if (_keyTipRows.ActionRow != null)
            SetTip(_keyTipRows.ActionRow, ActionRowTip(_options.Bindings));
    }

    private string KeysText(PlayAction action)
    {
        IReadOnlyList<string> keys = _options.Bindings.KeysOf(action);
        return keys.Count == 0 ? "(unbound)" : string.Join(" / ", keys);
    }

    private void Apply(Action change)
    {
        if (_building)
            return;
        change();
        Changed?.Invoke();
    }

    private static Label Heading(string text)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", 17);
        label.AddThemeColorOverride("font_color", MenuStyle.Heading);
        return label;
    }

    // a short label's explanation as hover text on the whole row and the control in it
    private static T Tip<T>(T row, string text) where T : Control
    {
        SetTip(row, text);
        return row;
    }

    private static void SetTip(Control row, string text)
    {
        row.TooltipText = text;
        foreach (Node child in row.GetChildren())
        {
            if (child is Control control && control is not Label)
                control.TooltipText = text;
        }
    }

    // a switch, which reads as on or off on the dark panel (the theme's empty check box hardly shows there)
    private CheckButton Check(string text, bool value, Action<bool> set)
    {
        var box = new CheckButton { Text = text, ButtonPressed = value };
        box.Toggled += pressed => Apply(() => set(pressed));
        Describe(box, text, () => "on or off");
        return box;
    }

    // a labelled control on a row
    private OptionButton _recognition;

    // D313: Auto, then each picked language; a chosen language no longer picked shows as Auto (PlayOptions.RecognitionLanguages)
    private void FillRecognitionLanguages(PlayOptions options)
    {
        _recognition.Clear();
        _recognition.AddItem("Auto (the closest of the picked languages)");
        _recognition.SetItemMetadata(0, "");
        _recognition.Selected = 0;
        foreach ((string code, string name) in SpeechLanguages.All.Where(l => options.SpeechLanguageCodes.Contains(l.Code)))
        {
            _recognition.AddItem(name);
            _recognition.SetItemMetadata(_recognition.ItemCount - 1, code);
            if (code == options.SpeechToTextLanguage)
                _recognition.Selected = _recognition.ItemCount - 1;
        }
    }

    // one label column for the pickers, the sliders and the keys; a longer label wraps inside it
    private const float LabelWidth = 240;

    private static Label RowLabel(string text) => new() { Text = text, CustomMinimumSize = new Vector2(LabelWidth, 0), AutowrapMode = TextServer.AutowrapMode.WordSmart };

    private Control Row(string text, Control control)
    {
        var row = new HBoxContainer();
        row.AddChild(RowLabel(text));
        row.AddChild(control);
        Describe(row, text, Choices(control));
        return row;
    }

    // a setting of a few named values on a row (D298)
    private Control Choice(string text, (string Label, int Value)[] choices, int value, Action<int> set)
    {
        var pick = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach ((string label, int _) in choices)
            pick.AddItem(label);
        pick.Selected = Math.Max(0, Array.FindIndex(choices, c => c.Value == value));
        pick.ItemSelected += index => Apply(() => set(choices[(int)index].Value));
        return Row(text, pick);
    }

    // Godot lists no monitor modes, so the common ones that fit the monitor (the owner, 2026-10-30)
    private static readonly (int Width, int Height)[] CommonResolutions =
    {
        (3840, 2160), (2560, 1600), (2560, 1440), (1920, 1200), (1920, 1080), (1680, 1050), (1600, 900), (1440, 900), (1366, 768), (1280, 800), (1280, 720),
    };

    // The fullscreen resolution: the monitor's own first, then the common ones below it (and a saved one that is not common).
    private OptionButton Resolutions(PlayOptions options)
    {
        Vector2I screen = DisplayServer.ScreenGetSize();
        var choices = new List<(int Width, int Height)> { (0, 0) };
        choices.AddRange(CommonResolutions.Where(r => r.Width <= screen.X && r.Height <= screen.Y && (r.Width, r.Height) != (screen.X, screen.Y)));
        if (!choices.Contains(options.FullscreenResolution))
            choices.Add(options.FullscreenResolution);
        var pick = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach ((int width, int height) in choices)
            pick.AddItem(width == 0 ? $"Monitor's own ({screen.X} x {screen.Y})" : $"{width} x {height}");
        pick.Selected = choices.IndexOf(options.FullscreenResolution);
        pick.ItemSelected += index => Apply(() => options.FullscreenResolution = choices[(int)index]);
        return pick;
    }

    // M4c slice 7 (D70): a zero-gravity camera effect's level, off, reduced or on.
    private Control Level(string text, ZeroGLevel value, Action<ZeroGLevel> set)
    {
        var row = new HBoxContainer();
        row.AddChild(RowLabel(text));
        var pick = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        pick.AddItem("off", (int)ZeroGLevel.Off);
        pick.AddItem("reduced", (int)ZeroGLevel.Reduced);
        pick.AddItem("on", (int)ZeroGLevel.On);
        pick.Selected = (int)value;
        pick.ItemSelected += index => Apply(() => set((ZeroGLevel)(int)index));
        row.AddChild(pick);
        Describe(row, text, Choices(pick));
        return row;
    }

    private Control Slider(string text, double min, double max, double step, double value, Action<double> set, string unit)
    {
        var row = new HBoxContainer();
        var label = new Label { CustomMinimumSize = new Vector2(LabelWidth, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill }; // the label and the slider share the row
        string Format(double v) => text + ": " + v.ToString(max <= 60 && step < 1 ? "0.0" : "0", CultureInfo.InvariantCulture) + unit;
        label.Text = Format(value);
        var slider = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = value, CustomMinimumSize = new Vector2(240, 24), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        slider.ValueChanged += v =>
        {
            label.Text = Format(v);
            Apply(() => set(v));
        };
        row.AddChild(label);
        row.AddChild(slider);
        Describe(row, text, SliderRange(min, max, step, unit));
        return row;
    }
}

/// <summary>
/// The crosshair in the middle of the screen: a dot that opens into four ticks over a mob (D49: the ray from the camera), greener when it is within reach.
/// DV96 (the owner, 2026-11-21): with a gun in hand (protocol 92's GunSight) it is a shooter's crosshair, four lines as far apart as the gun's cone
/// looks (<see cref="GunSightGap"/>), opened by each own shot, and a hit marker when one of the own shots hits a living thing.
/// </summary>
public partial class Crosshair : Control
{
    private const double HitSeconds = 0.25;
    private bool _gun;
    private float _cone, _fov = 75f;
    private double _firedAt = -10, _hitAt = -10;
    private bool _target;
    private bool _reach;
    private double _pulseUntil = -1, _now;
    private float _scale = 1f;

    // protocol version 111: tg's mouse pointer icon shown in place of the drawing (GameScene.Pointer.cs), its hotspot in its pixels
    private Texture2D _pointer;
    private Vector2 _pointerHotspot;

    /// <summary>How far right of the middle the crosshair or the gun sight reaches on the screen, a shot's bloom and the shadow included (KeyChips.SightReach): the prompts start past it.</summary>
    public float Extent => _pointer != null
        ? (_pointer.GetWidth() - _pointerHotspot.X) * PointerIcons.PixelScale(GetViewportRect().Size.Y, _scale)
        : KeyChips.SightReach(_gun, _cone, _fov, GetViewportRect().Size.Y, _scale);

    /// <summary>Version 111: tg's pointer icon (one frame of it) to show in place of the crosshair's drawing, its hotspot on the aim; null for none.</summary>
    public void SetPointer(Texture2D texture, Vector2 hotspot)
    {
        if (texture == _pointer && hotspot == _pointerHotspot)
            return;
        _pointer = texture;
        _pointerHotspot = hotspot;
        QueueRedraw();
    }

    /// <summary>The crosshair's size as a multiple of its default (the options' crosshair size).</summary>
    public void SetScale(float scale)
    {
        if (Mathf.IsEqualApprox(scale, _scale))
            return;
        _scale = scale;
        QueueRedraw();
    }

    /// <summary>M4a P7: a click was sent: a short ring (local feedback, nothing is predicted).</summary>
    public void PulseNow(double now)
    {
        _pulseUntil = now + 0.16;
        QueueRedraw();
    }

    /// <summary>M4a P7: call every frame so that the ring animates and ends.</summary>
    public void Animate(double now)
    {
        _now = now;
        if (now < _pulseUntil + 0.02 || now - _firedAt < GunSightGap.BloomSeconds + 0.02 || now - _hitAt < HitSeconds + 0.02)
            QueueRedraw();
    }

    /// <summary>DV96: whether a gun is held, its cone (degrees off the aim) and the camera's vertical field of view.</summary>
    public void SetGun(bool gun, float coneDegrees, float fovDegrees)
    {
        if (gun == _gun && Mathf.IsEqualApprox(coneDegrees, _cone) && Mathf.IsEqualApprox(fovDegrees, _fov))
            return;
        (_gun, _cone, _fov) = (gun, coneDegrees, fovDegrees);
        QueueRedraw();
    }

    /// <summary>DV96: the own gun fired: the lines open and close again.</summary>
    public void Fired(double now)
    {
        _firedAt = now;
        QueueRedraw();
    }

    /// <summary>DV96: one of the own shots hit a living thing: the hit marker shows.</summary>
    public void Hit(double now)
    {
        _hitAt = now;
        QueueRedraw();
    }

    public void Set(bool target, bool inReach)
    {
        if (target == _target && inReach == _reach)
            return;
        _target = target;
        _reach = inReach;
        QueueRedraw();
    }

    public override void _Ready()
    {
        Name = "Crosshair";
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest; // a pointer icon's pixels
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        GetViewport().SizeChanged += QueueRedraw;
    }

    public override void _Draw()
    {
        // The middle of the window, whatever the size of this control is at the moment.
        Vector2 c = GetViewportRect().Size / 2f;
        if (_pointer != null)
        {
            // tg's pointer icon, sharp pixels at a whole multiple of the screen's height, the hotspot on the middle
            float k = PointerIcons.PixelScale(GetViewportRect().Size.Y, _scale);
            DrawSetTransform(c, 0f, new Vector2(k, k));
            DrawTexture(_pointer, -_pointerHotspot);
            return;
        }
        DrawSetTransform(c, 0f, new Vector2(_scale, _scale));
        c = Vector2.Zero;
        Color color = !_target ? new Color(1, 1, 1, 0.7f) : _reach ? new Color(0.45f, 1f, 0.5f, 0.95f) : new Color(1f, 0.8f, 0.35f, 0.95f);
        var shadow = new Color(0, 0, 0, 0.6f);
        if (_gun)
        {
            DrawGun(color, shadow);
            return;
        }
        DrawCircle(c, 3.5f, shadow);
        DrawCircle(c, 2f, color);
        if (_now < _pulseUntil)
        {
            float k = 1f - (float)((_pulseUntil - _now) / 0.16);
            DrawArc(c, 9f + 14f * k, 0, Mathf.Tau, 32, new Color(1f, 1f, 0.7f, 1f - k), 3f);
        }
        if (_target)
        {
            foreach (Vector2 d in new[] { Vector2.Left, Vector2.Right, Vector2.Up, Vector2.Down })
            {
                DrawLine(c + d * 8f, c + d * GunSightGap.ArmEndPixels, shadow, 4f);
                DrawLine(c + d * 8f, c + d * GunSightGap.ArmEndPixels, color, 2f);
            }
        }
    }

    // DV96: four lines out from the gap (in screen pixels: the drawing is scaled by the options' size, the gap is not), a small dot, and the hit
    // marker's four diagonal ticks, red and fading
    private void DrawGun(Color color, Color shadow)
    {
        float gap = GunSightGap.Pixels(_cone, _fov, GetViewportRect().Size.Y, _now - _firedAt) / _scale;
        const float length = GunSightGap.LinePixels;
        foreach (Vector2 d in new[] { Vector2.Left, Vector2.Right, Vector2.Up, Vector2.Down })
        {
            DrawLine(d * gap, d * (gap + length), shadow, 4f);
            DrawLine(d * gap, d * (gap + length), color, 2f);
        }
        DrawCircle(Vector2.Zero, 2f, shadow);
        DrawCircle(Vector2.Zero, 1f, color);
        double since = _now - _hitAt;
        if (since < 0 || since >= HitSeconds)
            return;
        var hit = new Color(1f, 0.25f, 0.2f, 1f - (float)(since / HitSeconds));
        foreach (Vector2 d in new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) })
        {
            Vector2 n = d.Normalized();
            DrawLine(n * 6f, n * 13f, new Color(0, 0, 0, hit.A * 0.6f), 4f);
            DrawLine(n * 6f, n * 13f, hit, 2f);
        }
    }
}
