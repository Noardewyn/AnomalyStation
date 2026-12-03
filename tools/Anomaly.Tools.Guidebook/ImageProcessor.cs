using System.Diagnostics;
using System.IO;
using Anomaly.Tools.Icons;

namespace Anomaly.Tools.Guidebook;

/// <summary>
/// Writes the planned images through Godot headless (its Image class reads PNG and JPEG, scales and saves PNG or WebP;
/// images.gd): sprites and pixel art as PNG, screenshots and photos as lossy WebP (the planned name with .webp).
/// Godot does not read GIF, so a GIF's first frame is decoded here first (the icon tool's GifReader) and handed over as
/// a PNG. A PNG that needed no scaling keeps its original bytes when they are smaller than Godot's re-encoding.
/// </summary>
public static class ImageProcessor
{
    public static Dictionary<string, ImageRef> Run(IReadOnlyList<ImagePlan> plans, string outputFolder, string godot, TextWriter log)
    {
        string temp = Path.Combine(Path.GetTempPath(), "anomaly-guidebook-" + Environment.ProcessId);
        Directory.CreateDirectory(temp);
        try
        {
            var jobs = new List<string>();
            var byOutput = new Dictionary<string, ImagePlan>(StringComparer.Ordinal);
            for (int i = 0; i < plans.Count; i++)
            {
                ImagePlan plan = plans[i];
                string source = plan.Source;
                byte[] head = ReadHead(source);
                if (head.Length >= 4 && head[0] == 'G' && head[1] == 'I' && head[2] == 'F')
                {
                    try
                    {
                        source = Path.Combine(temp, i + ".png");
                        File.WriteAllBytes(source, FirstFrame(File.ReadAllBytes(plan.Source)));
                    }
                    catch (Exception e) when (e is InvalidDataException or IndexOutOfRangeException or ArgumentException)
                    {
                        log.WriteLine($"  left out {plan.Name}: unreadable GIF ({e.Message})");
                        continue;
                    }
                }
                string output = Path.GetFullPath(Path.Combine(outputFolder, plan.Output)).Replace('\\', '/');
                byOutput[output] = plan;
                jobs.Add($"{source.Replace('\\', '/')}\t{output}\t{GuidebookBuilder.MaxImageSide}");
            }
            string jobFile = Path.Combine(temp, "jobs.txt"), resultFile = Path.Combine(temp, "results.txt");
            File.WriteAllLines(jobFile, jobs);
            string script = Path.Combine(AppContext.BaseDirectory, "images.gd");
            var psi = new ProcessStartInfo(godot) { WorkingDirectory = temp, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (string a in new[] { "--headless", "--script", script, "--", jobFile, resultFile })
                psi.ArgumentList.Add(a);
            using (Process p = Process.Start(psi) ?? throw new InvalidOperationException("could not start " + godot))
            {
                var stdout = p.StandardOutput.ReadToEndAsync();
                var stderr = p.StandardError.ReadToEndAsync();
                p.WaitForExit();
                if (p.ExitCode != 0 || !File.Exists(resultFile))
                    throw new InvalidOperationException($"Godot failed ({p.ExitCode}): {stderr.Result}{stdout.Result}");
            }

            var written = new Dictionary<string, ImageRef>(StringComparer.Ordinal);
            var modes = new Dictionary<string, int>();
            var formats = new Dictionary<string, int>();
            foreach (string line in File.ReadAllLines(resultFile))
            {
                string[] f = line.Split('\t');
                if (!byOutput.TryGetValue(f[0], out ImagePlan plan))
                    continue;
                if (f[1] == "ERROR")
                {
                    log.WriteLine($"  left out {plan.Name}: Godot could not read or write it (error {f[2]})");
                    continue;
                }
                int w = int.Parse(f[1]), h = int.Parse(f[2]);
                string file = f[4];
                bool webp = file.EndsWith(".webp", StringComparison.Ordinal);
                modes[f[3]] = modes.GetValueOrDefault(f[3]) + 1;
                formats[webp ? "webp" : "png"] = formats.GetValueOrDefault(webp ? "webp" : "png") + 1;
                if (!webp && f[3] == "kept" && IsPng(plan.Source) && new FileInfo(plan.Source).Length < new FileInfo(file).Length)
                    File.Copy(plan.Source, file, overwrite: true);
                written[plan.Name] = new ImageRef(GuidebookBuilder.ImageResPath + Path.GetFileName(file), w, h);
            }
            log.WriteLine("  scaling: " + string.Join(", ", modes.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key} {kv.Value}")));
            log.WriteLine("  formats: " + string.Join(", ", formats.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key} {kv.Value}")));
            return written;
        }
        finally
        {
            try { Directory.Delete(temp, recursive: true); } catch (IOException) { }
        }
    }

    /// <summary>The GIF's first frame as a PNG (RGBA).</summary>
    public static byte[] FirstFrame(byte[] gif)
    {
        GifImage image = GifReader.Read(gif);
        if (image.Frames.Count == 0)
            throw new InvalidDataException("no frames");
        uint[] frame = image.Frames[0];
        var rgba = new byte[frame.Length * 4];
        for (int i = 0; i < frame.Length; i++)
        {
            uint c = frame[i];
            rgba[i * 4] = (byte)c;
            rgba[i * 4 + 1] = (byte)(c >> 8);
            rgba[i * 4 + 2] = (byte)(c >> 16);
            rgba[i * 4 + 3] = (byte)(c >> 24);
        }
        return PngWriter.Write(image.Width, image.Height, rgba);
    }

    private static byte[] ReadHead(string file)
    {
        using FileStream s = File.OpenRead(file);
        var b = new byte[8];
        int n = s.Read(b, 0, 8);
        return b[..n];
    }

    private static bool IsPng(string file)
    {
        byte[] h = ReadHead(file);
        return h.Length >= 4 && h[0] == 0x89 && h[1] == 'P' && h[2] == 'N' && h[3] == 'G';
    }
}
