using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Contyer.Core.Core;
using Contyer.Core.Math;
using Contyer.Core.Rendering;
using Contyer.Core.Sim;

namespace Contyer.CLI
{
    public sealed class SceneRunner : IDisposable
    {
        private readonly SceneModel _model;
        private readonly SoftwareRenderer _renderer;
        private readonly ISimulationScene _scene;

        public SceneRunner(SceneModel model)
        {
            _model = model;
            _renderer = new SoftwareRenderer(model.Width, model.Height);

            double v0 = GetParam("v0", 28.0);
            double angleDeg = GetParam("angle_deg", 45.0);
            double height = GetParam("height", 12.0);
            double gravity = GetParam("gravity", 9.81);

            _scene = new ProjectileScene(_renderer, v0, angleDeg, height, gravity);
        }

        private double GetParam(string key, double defaultValue)
        {
            return _model.Params.TryGetValue(key, out var v) ? v : defaultValue;
        }

        public async Task RenderFramesAsync(VideoPipe pipe, CancellationToken ct = default)
        {
            int totalFrames = _model.TotalFrames;
            double fps = _model.Fps;
            double dt = 1.0 / fps;
            double frameDuration = 1.0 / fps;

            byte[] frame = _renderer.BackBuffer;

            double simTime = 0.0;
            for (int i = 0; i < totalFrames; i++)
            {
                ct.ThrowIfCancellationRequested();

                float t = (float)simTime;
                float fdt = (float)frameDuration;
                _scene.Update(t, fdt);
                _scene.Render(_renderer);

                await pipe.WriteFrameAsync(frame, ct).ConfigureAwait(false);

                simTime += frameDuration;
            }

            await pipe.FlushAsync(ct).ConfigureAwait(false);
        }

        public void Dispose()
        {
            _renderer.Dispose();
        }
    }
}
