using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Contyer.CLI
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            string? input = null;
            string? output = null;
            string? audio = null;

            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--input":
                        input = args[++i]; break;
                    case "--output":
                        output = args[++i]; break;
                    case "--audio":
                        audio = args[++i]; break;
                    case "--help":
                    case "-h":
                        PrintHelp();
                        return 0;
                }
            }

            if (input == null || output == null)
            {
                Console.Error.WriteLine("error: --input and --output are required.");
                PrintHelp();
                return 1;
            }

            if (!File.Exists(input))
            {
                Console.Error.WriteLine($"error: input scene file not found: {input}");
                return 1;
            }

            return RunAsync(input, output, audio);
        }

        private static int RunAsync(string input, string output, string? audio)
        {
            var json = File.ReadAllText(input);
            var model = JsonSerializer.Deserialize<SceneModel>(json)
                ?? throw new InvalidOperationException("Failed to deserialize scene JSON.");

            Console.WriteLine($"[Contyer.CLI] scene={model.Scene} {model.Width}x{model.Height} @{model.Fps}fps " +
                              $"{model.DurationSec}s ({model.TotalFrames} frames)");

            using var cts = new CancellationTokenSource();
            using var runner = new SceneRunner(model);
            using var pipe = new VideoPipe(output, model.Width, model.Height, model.Fps, audio);

            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                runner.RenderFramesAsync(pipe, cts.Token).Wait(cts.Token);
            }
            catch (OperationCanceledException)
            {
                Console.Error.WriteLine("render cancelled.");
                return 2;
            }
            catch (AggregateException agg)
            {
                foreach (var ex in agg.Flatten().InnerExceptions)
                    Console.Error.WriteLine($"error: {ex.Message}");
                return 3;
            }
            finally
            {
                sw.Stop();
            }

            int exitCode = pipe.WaitForExitAsync(cts.Token).Result;

            double totalSeconds = sw.Elapsed.TotalSeconds;
            double msPerFrame = model.TotalFrames > 0
                ? (totalSeconds * 1000.0) / model.TotalFrames
                : 0.0;

            Console.WriteLine($"[Contyer.CLI] done in {totalSeconds:F2}s " +
                              $"({msPerFrame:F1} ms/frame), exit code {exitCode}");

            if (File.Exists(output))
            {
                long size = new FileInfo(output).Length;
                Console.WriteLine($"[Contyer.CLI] output: {output} ({size / 1024.0:F1} KB)");
            }

            return exitCode == 0 ? 0 : 4;
        }

        private static void PrintHelp()
        {
            Console.WriteLine("Usage: Contyer.CLI --input <scene.json> --output <out.mp4> [--audio <narration.mp3>]");
        }
    }
}
