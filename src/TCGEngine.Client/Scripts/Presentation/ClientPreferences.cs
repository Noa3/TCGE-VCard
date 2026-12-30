// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Local device preferences. No match state or network credentials belong here.</summary>
public sealed record ClientPreferences
{
    public int Quality { get; init; } = 1;
    /// <summary>What the player set apart from <see cref="Quality"/>.</summary>
    public GraphicsOptions Graphics { get; init; } = new();
    public string TableStyle { get; init; } = UiLook.Edition?.TableStyle ?? TableTheme.DefaultId;
    public string Language { get; init; } = "auto";
    public int PreviewTextSize { get; init; } = 16;
    public bool ReducedMotion { get; init; }
    public bool FoilEffects { get; init; } = true;
    /// <summary>The quick pace of the bots (the round button at the top right of a match with a bot); saved on the device.</summary>
    public bool FastBots { get; init; }
    /// <summary>The light on a game's card versions: off, subtle (the default) or full.</summary>
    public int VCardHolo { get; init; } = VCardHoloLooks.Subtle;
    /// <summary>Whether the question about loading the card pictures in the background was answered (either way).</summary>
    public bool PicturesAnswered { get; init; }
    /// <summary>Whether the card pictures are loaded in the background.</summary>
    public bool BackgroundPictures { get; init; }
    /// <summary>Whether that goes on over a metered network (mobile data); off by default.</summary>
    public bool PicturesOnMobileData { get; init; }
    public float Volume { get; init; } = .75f;
    public float EffectsVolume { get; init; } = .7f;
    public float MusicVolume { get; init; } = .45f;
    public float AmbienceVolume { get; init; } = .5f;
    public bool Muted { get; init; }
    /// <summary>Whether a lesson that has a recorded voice is read aloud; switched on the lesson's own panel.</summary>
    public bool LessonVoice { get; init; } = true;
    public bool Vsync { get; init; } = true;
    /// <summary>As many frames as the display shows (<see cref="Fps"/>).</summary>
    public const int FpsOfDisplay = -1;
    /// <summary>The highest frame rate: a number, 0 for no limit, or <see cref="FpsOfDisplay"/>.</summary>
    /// <remarks>A number the display's rate cannot be divided by is shown unevenly: 144 frames on 165 refreshes hold every seventh picture twice as long.</remarks>
    public int Fps { get; init; } = FpsOfDisplay;
    public bool AlwaysOnTop { get; init; }
    public bool TurnNotifications { get; init; } = true;
    public int ChatIdleSeconds { get; init; } = 15;
    public int ChatIdleTransparencyPercent { get; init; } = 88;
    /// <summary>
    /// True restores the side list of every offered action. The default is acting on the cards themselves.
    /// </summary>
    public bool ClassicActionList { get; init; }
    /// <summary>
    /// True lets the client pass priority for the player in a combat step of a priority table where passing or tapping for mana is all
    /// they could do. On by default.
    /// </summary>
    public bool SkipEmptyCombatSteps { get; init; } = true;
    /// <summary>
    /// 3D miniatures on revealed cards in play (Visuals page of the match menu). On by default and kept for the next
    /// match. Scripted <c>--visual-check</c> runs ignore the saved value and start every match without them.
    /// </summary>
    public bool CardMiniatures { get; init; } = true;
    public bool Fullscreen { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public static bool IsVisualCheck => OS.GetCmdlineUserArgs().Contains("--visual-check");
    public static string Path => IsVisualCheck ? "user://device-check.cfg" : "user://device.cfg";

    /// <summary>
    /// The graphics level before the player chose one. Without a graphics card the processor draws and its memory holds the
    /// pictures: on Windows' software renderer the medium table asked for 5 GB and the game went down on a PC with 8 GB;
    /// the low one stays under 1 GB. That renderer is told by its name as well, because the copy of it that Windows lists
    /// for a PC without a graphics driver does not say that it is software.
    /// </summary>
    private static int FirstQuality() => GraphicsTier.FirstLevel(RenderingServer.GetVideoAdapterType() == RenderingDevice.DeviceType.Cpu
        || RenderingServer.GetVideoAdapterName().Contains("Basic Render Driver", StringComparison.OrdinalIgnoreCase), DeviceUi.IsMobile, Adapter, Memory);

    /// <summary>The graphics card's name; a scripted run may give another one.</summary>
    internal static string Adapter { get; } = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(GraphicsTier.AdapterSwitch, StringComparison.Ordinal))
        is { } given ? given[GraphicsTier.AdapterSwitch.Length..] : RenderingServer.GetVideoAdapterName();

    private static long Memory { get { using var memory = OS.GetMemoryInfo(); return memory.TryGetValue("physical", out var bytes) ? bytes.AsInt64() : 0; } }

    /// <summary>
    /// The saved graphics level. Before 2.2 every phone began with the medium one, and it was saved with the first other option a
    /// player changed; on a modest phone that value is taken for what it was, nobody's choice, once.
    /// </summary>
    private static int SavedQuality(int saved, bool known) => saved == 1 && !known && DeviceUi.IsMobile ? Math.Min(saved, FirstQuality()) : saved;

    /// <summary>
    /// Lights that come and go with an effect stay out: at the lowest level, and on graphics units that build every surface anew for
    /// them while the picture stands still.
    /// </summary>
    internal static bool SteadyLights { get; private set; }

    public static ClientPreferences Load()
    {
        using var config = new ConfigFile();
        var error = config.Load(Path);
        if (error != Error.Ok)
        {
            if (error != Error.FileNotFound) GD.PushWarning("Device preferences could not be loaded: " + error);
            return new() { Quality = FirstQuality() };
        }
        int Int(string key, int fallback) => config.GetValue("device", key, fallback).VariantType == Variant.Type.Int
            ? config.GetValue("device", key, fallback).AsInt32() : fallback;
        bool Bool(string key, bool fallback) => config.GetValue("device", key, fallback).VariantType == Variant.Type.Bool
            ? config.GetValue("device", key, fallback).AsBool() : fallback;
        var volume = config.GetValue("device", "volume", .75f);
        var level = volume.VariantType is Variant.Type.Float or Variant.Type.Int ? volume.AsSingle() : .75f;
        using var effects = config.GetValue("device", "effects_volume", .7f);
        var effectsLevel = effects.VariantType is Variant.Type.Float or Variant.Type.Int ? effects.AsSingle() : .7f;
        float Level(string key,float fallback)
        {
            using var value=config.GetValue("device",key,fallback);
            var number=value.VariantType is Variant.Type.Float or Variant.Type.Int?value.AsSingle():fallback;
            return float.IsFinite(number)?Math.Clamp(number,0,1):fallback;
        }
        return new ClientPreferences
        {
            Language = config.GetValue("device", "language", "auto").VariantType == Variant.Type.String
                ? config.GetValue("device", "language", "auto").AsString() : "auto",
            MusicVolume=Level("music_volume",.45f),AmbienceVolume=Level("ambience_volume",.5f),
            TableStyle = TableTheme.Resolve(config.GetValue("device", "table_theme", UiLook.Edition?.TableStyle ?? TableTheme.DefaultId).AsString()),
            Quality = SavedQuality(Math.Clamp(Int("quality", FirstQuality()), 0, 3), Bool("quality_known", false)), ReducedMotion = Bool("reduced_motion", false),
            Graphics = new GraphicsOptions
            {
                Antialiasing = Int("graphics_antialiasing", GraphicsOptions.Auto), Scale = Int("graphics_scale", GraphicsOptions.Auto),
                Shadows = Int("graphics_shadows", GraphicsOptions.Auto), Glow = Int("graphics_glow", GraphicsOptions.Auto),
                Occlusion = Int("graphics_occlusion", GraphicsOptions.Auto), Reflections = Int("graphics_reflections", GraphicsOptions.Auto),
            }.Checked(),
            FoilEffects = Bool("foil_effects", true), FastBots = Bool("fast_bots", false),
            VCardHolo = Math.Clamp(Int("vcard_holo", VCardHoloLooks.Subtle), VCardHoloLooks.Off, VCardHoloLooks.Full),
            PicturesAnswered = Bool("pictures_answered", false), BackgroundPictures = Bool("background_pictures", false),
            PicturesOnMobileData = Bool("pictures_on_mobile_data", false),
            PreviewTextSize = Math.Clamp(Int("preview_text_size", 16), 14, 28),
            EffectsVolume = float.IsFinite(effectsLevel) ? Math.Clamp(effectsLevel, 0, 1) : .7f,
            Volume = float.IsFinite(level) ? Math.Clamp(level, 0, 1) : .75f, Muted = Bool("muted", false), LessonVoice = Bool("lesson_voice", true),
            Vsync = Bool("vsync", true), Fps = FpsFrom(Int("fps", FpsOfDisplay), Bool("fps_of_display", false), Bool("vsync", true)),
            ChatIdleSeconds = Math.Clamp(Int("chat_idle_seconds", 15), 5, 120),
            ChatIdleTransparencyPercent = Math.Clamp(Int("chat_idle_transparency", 88), 0, 95),
            AlwaysOnTop = Bool("always_on_top", false), TurnNotifications = Bool("turn_notifications", true),
            ClassicActionList = Bool("classic_action_list", false),
            SkipEmptyCombatSteps = Bool("skip_empty_combat_steps", true),
            CardMiniatures = Bool("card_miniatures", true),
            Fullscreen = Bool("fullscreen", false), Width = Math.Clamp(Int("width", 0), 0, 7680), Height = Math.Clamp(Int("height", 0), 0, 4320),
        };
    }

    public Error Save()
    {
        using var config = new ConfigFile();
        var error = config.Load(Path);
        if (error != Error.Ok && error != Error.FileNotFound) return error;
        config.SetValue("device", "table_theme", TableStyle);
        config.SetValue("device", "quality", Quality); config.SetValue("device", "quality_known", true); config.SetValue("device", "reduced_motion", ReducedMotion);
        config.SetValue("device", "graphics_antialiasing", Graphics.Antialiasing); config.SetValue("device", "graphics_scale", Graphics.Scale);
        config.SetValue("device", "graphics_shadows", Graphics.Shadows); config.SetValue("device", "graphics_glow", Graphics.Glow);
        config.SetValue("device", "graphics_occlusion", Graphics.Occlusion); config.SetValue("device", "graphics_reflections", Graphics.Reflections);
        config.SetValue("device", "language", Language);
        config.SetValue("device", "preview_text_size", Math.Clamp(PreviewTextSize, 14, 28));
        config.SetValue("device", "foil_effects", FoilEffects); config.SetValue("device", "fast_bots", FastBots);
        config.SetValue("device", "vcard_holo", Math.Clamp(VCardHolo, VCardHoloLooks.Off, VCardHoloLooks.Full));
        config.SetValue("device", "pictures_answered", PicturesAnswered); config.SetValue("device", "background_pictures", BackgroundPictures);
        config.SetValue("device", "pictures_on_mobile_data", PicturesOnMobileData);
        config.SetValue("device", "effects_volume", EffectsVolume);
        config.SetValue("device","music_volume",MusicVolume);config.SetValue("device","ambience_volume",AmbienceVolume);
        config.SetValue("device", "volume", Volume); config.SetValue("device", "muted", Muted); config.SetValue("device", "lesson_voice", LessonVoice);
        config.SetValue("device", "vsync", Vsync); config.SetValue("device", "fps", Fps); config.SetValue("device", "fps_of_display", true);
        config.SetValue("device", "chat_idle_seconds", ChatIdleSeconds);
        config.SetValue("device", "chat_idle_transparency", Math.Clamp(ChatIdleTransparencyPercent, 0, 95));
        config.SetValue("device", "always_on_top", AlwaysOnTop);
        config.SetValue("device", "turn_notifications", TurnNotifications);
        config.SetValue("device", "classic_action_list", ClassicActionList);
        config.SetValue("device", "skip_empty_combat_steps", SkipEmptyCombatSteps);
        config.SetValue("device", "card_miniatures", CardMiniatures);
        config.SetValue("device", "fullscreen", Fullscreen); config.SetValue("device", "width", Width); config.SetValue("device", "height", Height);
        return config.SaveWhole(Path);
    }

    /// <summary>The device options were set or changed; for what plays or shows outside a match.</summary>
    public static event Action<ClientPreferences>? Applied;

    /// <summary>
    /// The saved limit. Until the display's own rate could be chosen, 120 stood in every file, and 144 and 240 were the way to ask for a
    /// fast display's rate; with VSync all three are read as that. <paramref name="known"/> marks a file written since then.
    /// </summary>
    internal static int FpsFrom(int saved, bool known, bool vsync) => saved switch
    {
        120 or 144 or 240 when !known && vsync => FpsOfDisplay,
        0 or 60 or 120 or 144 or 240 => saved,
        _ => FpsOfDisplay,
    };

    /// <summary>The engine's own limit for a setting. With VSync the display itself sets the pace: a second clock beside it would only disturb it.</summary>
    internal static int FrameCap(int fps, bool vsync, float refreshRate) =>
        fps != FpsOfDisplay ? fps : vsync ? 0 : refreshRate > 1 ? (int)MathF.Round(refreshRate) : 120;

    private static int _told = -1;

    public void ApplyDevice(bool includeWindow = false)
    {
        SteadyLights = Quality == 0 || GraphicsTier.BuildsWhileDrawing(Adapter);
        Applied?.Invoke(this);
        if (IsVisualCheck && _told != Quality) // pictures for others are only good from a run that says what it was drawn with
            GD.Print($"LOOK: graphics level {_told = Quality}, {RenderingServer.GetCurrentRenderingMethod()}");
        VCardHoloSettings.Apply(VCardHolo, Quality);
        CardFoilSettings.Apply(FoilEffects, ReducedMotion); UiMotion.Reduced = ReducedMotion;
        AudioServer.SetBusVolumeDb(0, Mathf.LinearToDb(Math.Max(.0001f, Volume)));
        AudioServer.SetBusMute(0, Muted || Volume <= 0);
        // This runs for every step of a volume slider, so the window is only spoken to when something about it is to change.
        var vsync = Vsync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled;
        if (DisplayServer.WindowGetVsyncMode() != vsync) DisplayServer.WindowSetVsyncMode(vsync);
        Engine.MaxFps = FrameCap(Fps, Vsync, DisplayServer.ScreenGetRefreshRate());
        KeepOnTop(AlwaysOnTop);
        if (!includeWindow) return;
        if (Fullscreen) DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
        else if (Width >= 1280 && Height >= 720)
        {
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
            var usable = DisplayServer.ScreenGetUsableRect();
            DisplayServer.WindowSetSize(new Vector2I(Math.Min(Width, usable.Size.X), Math.Min(Height, usable.Size.Y)));
        }
    }

    /// <summary>Sets the window above all others, or no longer.</summary>
    /// <remarks>
    /// On Windows the engine (4.8 and 4.9) takes two pixels off the height of a fullscreen window whenever this flag is set, even to
    /// the value it has: the window is then no fullscreen window any more, gets a title bar and goes on shrinking. So it is set only
    /// when it changes, and never while the window fills the screen.
    /// </remarks>
    private static void KeepOnTop(bool wanted)
    {
        if (DisplayServer.WindowGetFlag(DisplayServer.WindowFlags.AlwaysOnTop) == wanted) return;
        var mode = DisplayServer.WindowGetMode();
        var whole = mode is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
        if (whole) DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.AlwaysOnTop, wanted);
        if (whole) DisplayServer.WindowSetMode(mode);
    }
}
