using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Contyer.CLI
{
    public sealed class VideoPipe : IDisposable
    {
        private readonly Process _process;
        private readonly Stream _stdin;
        private readonly Task _stderrDrain;
        private bool _disposed;

        public VideoPipe(string outputPath, int width, int height, int fps, string? audioPath = null)
        {
            var psi = new ProcessStartInfo
            {
                FileName = "ffmpeg",
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            var args = new System.Collections.Generic.List<string>
            {
                "-y",
                "-f", "rawvideo",
                "-pixel_format", "bgra",
                "-video_size", $"{width}x{height}",
                "-framerate", fps.ToString(),
                "-i", "pipe:0"
            };

            if (!string.IsNullOrEmpty(audioPath))
            {
                args.Add("-i");
                args.Add(audioPath);
                args.Add("-map");
                args.Add("0:v:0");
                args.Add("-map");
                args.Add("1:a:0");
                args.Add("-c:a");
                args.Add("aac");
                args.Add("-shortest");
            }

            args.Add("-c:v");
            args.Add("libx264");
            args.Add("-preset");
            args.Add("ultrafast");
            args.Add("-crf");
            args.Add("23");
            args.Add("-pix_fmt");
            args.Add("yuv420p");
            args.Add(outputPath);

            foreach (var a in args)
                psi.ArgumentList.Add(a);

            _process = new Process { StartInfo = psi };
            _process.Start();

            _stdin = _process.StandardInput.BaseStream;

            // Drain stderr asynchronously so a full pipe buffer never deadlocks ffmpeg.
            _stderrDrain = Task.Run(() =>
            {
                using var sr = _process.StandardError;
                sr.ReadToEnd();
            });
        }

        public async Task WriteFrameAsync(byte[] frame, int byteCount, CancellationToken ct = default)
        {
            await _stdin.WriteAsync(frame, 0, byteCount, ct);
        }

        public async Task WriteFrameAsync(byte[] frame, CancellationToken ct = default)
        {
            await _stdin.WriteAsync(frame, 0, frame.Length, ct);
        }

        public async Task FlushAsync(CancellationToken ct = default)
        {
            await _stdin.FlushAsync(ct);
        }

        public async Task<int> WaitForExitAsync(CancellationToken ct = default)
        {
            // Close stdin to signal end of video stream to ffmpeg.
            if (!_disposed)
            {
                _stdin.Dispose();
                _disposed = true;
            }

            _process.WaitForExit();
            await _stderrDrain;
            return _process.ExitCode;
        }

        public void Dispose()
        {
            if (_disposed) return;
            try
            {
                if (!_process.HasExited)
                {
                    _stdin?.Dispose();
                    _process.Kill();
                }
            }
            catch { }
            _process.Dispose();
            _disposed = true;
        }
    }
}
