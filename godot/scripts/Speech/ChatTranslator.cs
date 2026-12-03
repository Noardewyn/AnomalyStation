using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using LLama;
using LLama.Common;
using LLama.Native;
using LLama.Sampling;
using Anomaly.Client.Shared.Speech;

namespace Anomaly.Client.Speech;

/// <summary>
/// D319, D359: the chat translator, Hy-MT3 (<see cref="ChatTranslation.Model"/>) through llama.cpp (LLamaSharp) on the CPU, loaded on first
/// use; lines are translated one at a time off the main thread, each straight into the target language.
/// </summary>
public sealed class ChatTranslator : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private LLamaWeights _weights;
    private ModelParams _parameters;
    private bool _disposed;

    private readonly Dictionary<(string, string), Task<string>> _recent = new();

    // llama.cpp's libraries are found by LLamaSharp under runtimes/<rid>/native/<cpu level>/ of AppContext.BaseDirectory, which Godot
    // sets to the game's assemblies' folder (their own Location is empty: Godot loads them from memory). Its log is kept to errors; set
    // once, before the first native call.
    private static readonly Lazy<bool> Native = new(() =>
    {
        NativeLibraryConfig.All
            .WithLogCallback((level, message) =>
            {
                if (level == LLamaLogLevel.Error)
                    GD.PushWarning("[anomaly] translator: " + message.TrimEnd());
            });
        return true;
    });

    /// <summary>
    /// The words in <paramref name="target"/>, or null when they need no translation. Called on the main thread: the chat line, the text
    /// over the head and the voice of one line share one translation.
    /// </summary>
    public Task<string> Translate(string text, string target)
    {
        if (_recent.TryGetValue((text, target), out Task<string> known))
            return known;
        if (_recent.Count >= 64)
            _recent.Clear();
        return _recent[(text, target)] = Run(text, target);
    }

    private Task<string> Run(string text, string target) => Task.Run(async () =>
    {
        if (!ChatTranslation.NeedsTranslation(text, target))
            return null;
        await _gate.WaitAsync();
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_weights == null)
            {
                _ = Native.Value;
                // the context holds the prompt (a glossary and a line of at most 1024 characters) and its translation
                _parameters = new ModelParams(SpeechStore.PathOf(ChatTranslation.Model, ChatTranslation.Model.Files[0].Name))
                {
                    ContextSize = 2048, GpuLayerCount = 0, Threads = TtsEngine.Threads, BatchThreads = TtsEngine.Threads,
                };
                _weights = await LLamaWeights.LoadFromFileAsync(_parameters);
            }
            var template = new LLamaTemplate(_weights) { AddAssistant = true };
            template.Add("user", ChatTranslation.Prompt(text, target));
            var inference = new InferenceParams
            {
                // a translation is seldom more than twice the line's length in tokens; greedy, as one line must always read the same
                MaxTokens = Math.Min(1024, 32 + 2 * text.Length),
                SamplingPipeline = new DefaultSamplingPipeline { Temperature = 0f, RepeatPenalty = 1.05f },
            };
            var translated = new StringBuilder();
            await foreach (string piece in new StatelessExecutor(_weights, _parameters).InferAsync(Encoding.UTF8.GetString(template.Apply()), inference))
                translated.Append(piece);
            return translated.ToString().Trim();
        }
        finally
        {
            _gate.Release();
        }
    });

    public void Dispose()
    {
        _gate.Wait();
        try
        {
            _disposed = true;
            _weights?.Dispose();
            _weights = null;
        }
        finally
        {
            _gate.Release();
        }
    }
}
