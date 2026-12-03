using System.IO;

namespace Anomaly.Tools.Sounds;

/// <summary>
/// The tool's options: <c>--tg &lt;path to tgstation&gt; --out &lt;dir&gt; [--skip-nc] [--rendered &lt;dir&gt;]</c> copies the sounds;
/// <c>--tg &lt;path&gt; --render-midi --soundfont &lt;sf2&gt; [--rendered &lt;dir&gt;]</c> renders tg's MIDI notes (<see cref="MidiRenderer"/>).
/// </summary>
/// <param name="TgRoot">The tgstation clone (its <c>sound/</c> is read; never written).</param>
/// <param name="OutputDirectory">Where the sounds go (normally <c>godot/assets/tg</c>, git-ignored); unused by the render mode.</param>
/// <param name="SkipNonCommercial">True: files under a non-commercial licence are not copied and the index marks them absent.</param>
/// <param name="RenderedDirectory">The MIDI renders' folder (null: <see cref="DefaultRenderedDirectory"/>, the committed <c>rendered/</c> beside this tool).</param>
/// <param name="RenderMidi">True: the render mode instead of the copy.</param>
/// <param name="SoundFont">The render mode's General MIDI soundfont (.sf2).</param>
public sealed record SoundToolOptions(string TgRoot, string OutputDirectory, bool SkipNonCommercial = false, string RenderedDirectory = null,
    bool RenderMidi = false, string SoundFont = null)
{
    /// <summary>The usage text.</summary>
    public const string Usage =
        "Usage: Anomaly.Tools.Sounds --tg <path to tgstation> --out <dir> [--skip-nc] [--rendered <dir>]\n"
        + "       Anomaly.Tools.Sounds --tg <path to tgstation> --render-midi --soundfont <sf2> [--rendered <dir>]\n"
        + "  --tg PATH        the tgstation clone whose sound/**/*.ogg and *.mp3 are copied (read only)\n"
        + "  --out DIR        the output folder (godot/assets/tg): sound/<path>.ogg, sound/index.json, sound-nc/ for non-commercial files, tts/ (the TTS server's .wav sounds)\n"
        + "  --skip-nc        do not copy the files whose attribution names a non-commercial licence (the index marks them absent)\n"
        + "  --rendered DIR   the MIDI renders (default: tools/Anomaly.Tools.Sounds/rendered): the copy indexes each sound/<path>.mid with its render\n"
        + "  --render-midi    render tg's sound/**/*.mid to Ogg Vorbis under the renders' folder instead of copying\n"
        + "  --soundfont SF2  the General MIDI soundfont the render mode synthesizes with";

    /// <summary>The committed renders beside this tool's project: the folder above the build output that holds the project file, then its <c>rendered/</c>.</summary>
    public static string DefaultRenderedDirectory()
    {
        for (string dir = AppContext.BaseDirectory; dir != null; dir = Path.GetDirectoryName(dir))
        {
            if (File.Exists(Path.Combine(dir, "Anomaly.Tools.Sounds.csproj")))
                return Path.Combine(dir, "rendered");
            string inRepo = Path.Combine(dir, "tools", "Anomaly.Tools.Sounds");
            if (File.Exists(Path.Combine(inRepo, "Anomaly.Tools.Sounds.csproj")))
                return Path.Combine(inRepo, "rendered");
        }
        return null;
    }

    /// <summary>Parses the command line (<c>--key value</c> or <c>--key=value</c>); false with <paramref name="error"/> (null for <c>--help</c>).</summary>
    public static bool TryParse(IReadOnlyList<string> args, out SoundToolOptions options, out string error)
    {
        options = null;
        error = null;
        string tg = null, output = null, rendered = null, soundFont = null;
        bool skipNc = false, renderMidi = false;
        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];
            if (arg == "-h" || arg == "--help")
                return false;
            if (arg == "--skip-nc")
            {
                skipNc = true;
                continue;
            }
            if (arg == "--render-midi")
            {
                renderMidi = true;
                continue;
            }
            string name = arg, value = null;
            int eq = arg.IndexOf('=');
            if (arg.StartsWith("--", StringComparison.Ordinal) && eq > 2)
            {
                name = arg.Substring(0, eq);
                value = arg.Substring(eq + 1);
            }
            if (name != "--tg" && name != "--out" && name != "--rendered" && name != "--soundfont")
            {
                error = "unknown argument '" + arg + "'";
                return false;
            }
            if (value == null)
            {
                if (i + 1 >= args.Count)
                {
                    error = name + " needs a value";
                    return false;
                }
                value = args[++i];
            }
            switch (name)
            {
                case "--tg": tg = value; break;
                case "--out": output = value; break;
                case "--rendered": rendered = value; break;
                default: soundFont = value; break;
            }
        }
        if (renderMidi)
        {
            if (string.IsNullOrEmpty(tg) || string.IsNullOrEmpty(soundFont))
            {
                error = "--render-midi needs --tg and --soundfont";
                return false;
            }
        }
        else if (string.IsNullOrEmpty(tg) || string.IsNullOrEmpty(output))
        {
            error = "both --tg and --out are required";
            return false;
        }
        options = new SoundToolOptions(tg, output, skipNc, rendered, renderMidi, soundFont);
        return true;
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        if (!SoundToolOptions.TryParse(args, out SoundToolOptions options, out string error))
        {
            if (error != null) Console.Error.WriteLine("Anomaly.Tools.Sounds: " + error);
            Console.Error.WriteLine(SoundToolOptions.Usage);
            return error == null ? 0 : 2;
        }
        return options.RenderMidi
            ? MidiRenderer.Run(options, Console.Out, Console.Error)
            : SoundCopier.Run(options, Console.Out, Console.Error);
    }
}
