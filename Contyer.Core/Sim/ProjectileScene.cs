using System;
using System.Numerics;
using Contyer.Core.Core;
using Contyer.Core.Math;
using Contyer.Core.Rendering;

namespace Contyer.Core.Sim
{
    public class ProjectileScene : ISimulationScene
    {
        private readonly SoftwareRenderer _renderer;
        private readonly Camera _camera;

        private readonly float _v0;
        private readonly float _angleRad;
        private readonly float _height;
        private readonly float _gravity;

        private readonly float _vx;
        private readonly float _vy;

        private readonly float _flightTime;
        private readonly float _range;
        private readonly float _maxHeight;

        private readonly float _trailStep = 0.05f;
        private readonly Vector3[] _trailPoints;
        private readonly int _trailCount;

        private readonly Mesh _ledge;
        private readonly Mesh _sphere;

        private float _time;
        private int _frameIndex;
        private Vector3 _currentPosition;
        private Vector3 _currentVelocity;

        // High-contrast color palette for projector.
        private static readonly Color4 BgColor = new Color4(0.059f, 0.090f, 0.165f);      // #0F172A
        private static readonly Color4 GridColor = new Color4(0.200f, 0.255f, 0.333f, 0.6f); // #334155
        private static readonly Color4 LedgeColor = new Color4(0.231f, 0.510f, 0.965f);   // #3B82F6
        private static readonly Color4 SphereColor = new Color4(0.976f, 0.451f, 0.086f);   // #F97316
        private static readonly Color4 TrailColor = new Color4(0.980f, 0.804f, 0.082f, 0.9f); // #FACC15
        private static readonly Color4 PreviewColor = new Color4(0.980f, 0.804f, 0.082f, 0.25f); // faint
        private static readonly Color4 VelocityColor = new Color4(0.133f, 0.784f, 0.369f); // #22C55E
        private static readonly Color4 RingColor = new Color4(0.937f, 0.267f, 0.267f, 0.9f); // #EF4444

        public ProjectileScene(SoftwareRenderer renderer, double v0, double angleDeg, double height, double gravity)
        {
            _renderer = renderer;
            _v0 = (float)v0;
            _angleRad = MathF.PI * (float)angleDeg / 180f;
            _height = (float)height;
            _gravity = (float)gravity;

            _vx = _v0 * MathF.Cos(_angleRad);
            _vy = _v0 * MathF.Sin(_angleRad);

            // Analytical flight time: solve height + vy*t - 0.5*g*t^2 = 0
            float discriminant = _vy * _vy + 2f * _gravity * _height;
            _flightTime = (_vy + MathF.Sqrt(discriminant)) / _gravity;
            _range = _vx * _flightTime;
            _maxHeight = _height + (_vy * _vy) / (2f * _gravity);

            // Camera framing.
            _camera = new Camera(new Vector3(0, 0, 0), new Vector3(0, 0, 0))
            {
                FieldOfView = MathF.PI / 3f,
                AspectRatio = _renderer.Width / (float)_renderer.Height,
                NearPlane = 0.1f,
                FarPlane = 2000f
            };

            // Precompute full trajectory trail points.
            int count = (int)(_flightTime / _trailStep) + 1;
            _trailPoints = new Vector3[count];
            _trailCount = count;
            for (int i = 0; i < count; i++)
            {
                float t = i * _trailStep;
                if (t > _flightTime) t = _flightTime;
                _trailPoints[i] = PositionAt(t);
            }

            // Procedural geometry.
            float sphereRadius = MathHelper.Max(1.5f, _range * 0.025f);
            _sphere = ProceduralMeshes.CreateSphere("Projectile", sphereRadius, 10, 14);

            float ledgeWidth = _range * 0.08f;
            float ledgeDepth = _range * 0.12f;
            _ledge = ProceduralMeshes.CreateBox("Ledge", new Vector3(ledgeWidth, _height, ledgeDepth));
            _ledge.Position = new Vector3(0f, _height * 0.5f, 0f);

            // Wire mesh vertex RGB colors into the shader (base color modulated by lighting).
            for (int i = 0; i < _ledge.Vertices.Length; i++)
            {
                var v = _ledge.Vertices[i];
                v.Color = LedgeColor;
                _ledge.Vertices[i] = v;
            }
            for (int i = 0; i < _sphere.Vertices.Length; i++)
            {
                var v = _sphere.Vertices[i];
                v.Color = SphereColor;
                _sphere.Vertices[i] = v;
            }

            _time = 0f;
            _frameIndex = 0;
            _currentPosition = new Vector3(0f, _height, 0f);
            _currentVelocity = new Vector3(_vx, _vy, 0f);
        }

        public void Update(float t, float dt)
        {
            _time += dt;

            // Clamp simulation time so the ball stops at impact (y = 0) and holds.
            float simT = MathHelper.Min(_time, _flightTime);
            _currentPosition = PositionAt(simT);
            _currentVelocity = VelocityAt(simT);
            if (_currentPosition.Y <= 0f)
            {
                _currentPosition.Y = 0f;
                simT = _flightTime;
            }

            // Camera: steady elevation, gentle 30-degree horizontal arc (±15 deg).
            Vector3 target = new Vector3(_range * 0.5f, _maxHeight * 0.45f, 0f);
            float camHeight = _maxHeight * 0.9f;
            float camDist = MathHelper.Max(_range, _maxHeight * 2f) * 1.15f;
            float arcT = MathHelper.Clamp(_time / _flightTime, 0f, 1f);
            float sweep = MathF.Sin(arcT * MathF.PI) * MathF.PI * 0.25f;

            float camX = target.X + MathF.Sin(sweep) * camDist;
            float camZ = target.Z + MathF.Cos(sweep) * camDist;

            _camera.Position = new Vector3(camX, camHeight, camZ);
            _camera.Target = target;
            _camera.AspectRatio = _renderer.Width / (float)_renderer.Height;
        }

        public void Render(SoftwareRenderer renderer)
        {
            _frameIndex++;

            renderer.Clear(BgColor);
            renderer.ClearDepth();

            renderer.SetCamera(_camera);

            renderer.EnableBackfaceCulling = true;
            renderer.EnableDepthBuffer = true;
            renderer.Shading = ShadingMode.Gouraud;
            renderer.Mode = RenderMode.Solid;

            renderer.AmbientLight = new Color4(0.25f, 0.25f, 0.3f);
            renderer.Lights = new Core.Light[]
            {
                Core.Light.CreateDirectional(new Vector3(1f, -1f, 1f), Color4.White, 1.2f),
                Core.Light.CreatePoint(new Vector3(10f, 15f, -10f), new Color4(1f, 0.9f, 0.8f), 0.8f, 200f),
                Core.Light.CreateAmbient(new Color4(0.15f, 0.15f, 0.2f), 0.3f)
            };

            // Floor grid sized to trajectory.
            DrawFloorGrid();

            // Launch platform (wide solid box, blue).
            Matrix4x4 ledgeWorld = _ledge.WorldMatrix;
            renderer.SetMatrices(ledgeWorld, _camera.ViewMatrix, _camera.ProjectionMatrix);
            renderer.Render(_ledge);

            // Projectile sphere (orange).
            _sphere.Position = _currentPosition;
            renderer.SetMatrices(_sphere.WorldMatrix, _camera.ViewMatrix, _camera.ProjectionMatrix);
            renderer.Render(_sphere);

            // Velocity vector attached to the ball, drawn as 3D lines (green).
            // Hide cleanly once the ball lands (t >= flightTime or y <= 0).
            if (_time < _flightTime && _currentPosition.Y > 0f && _currentVelocity.LengthSquared() > 0.0001f)
            {
                Vector3 arrowDir = Vector3.Normalize(_currentVelocity);
                float arrowLength = _range * 0.14f;
                Vector3 arrowTip = _currentPosition + arrowDir * arrowLength;

                // Shaft
                DrawViewLine(_currentPosition, arrowTip, VelocityColor);

                // Arrowhead: two short lines fanning back from the tip.
                Vector3 headLeft = arrowTip - arrowDir * arrowLength * 0.25f + Vector3.Cross(arrowDir, Vector3.UnitZ) * arrowLength * 0.12f;
                Vector3 headRight = arrowTip - arrowDir * arrowLength * 0.25f - Vector3.Cross(arrowDir, Vector3.UnitZ) * arrowLength * 0.12f;
                DrawViewLine(arrowTip, headLeft, VelocityColor);
                DrawViewLine(arrowTip, headRight, VelocityColor);
            }

            // Faint dashed full trajectory preview arc (yellow).
            DrawPreviewArc();

            // Bright solid trail behind ball up to current time (yellow).
            DrawSolidTrail();

            // Landing marker ring on the floor at (range, 0, 0) (red).
            DrawLandingRing();

            // HUD overlay (white bitmap font, always on top).
            DrawHud();

            // One-line debug summary for frames 0, 60, 120.
            if (_frameIndex == 1 || _frameIndex == 61 || _frameIndex == 121)
            {
                Vector3 sphereScreen = renderer.Project(_currentPosition);
                // Sample the tip of the yellow arc at the same sim time.
                float simT = MathHelper.Min(_time, _flightTime);
                Vector3 arcTip = PositionAt(simT);
                Vector3 arcScreen = renderer.Project(arcTip);
                var wm = _sphere.WorldMatrix;
                Console.WriteLine(
                    $"[frame {_frameIndex - 1}] sphere world=({_currentPosition.X:F2},{_currentPosition.Y:F2},{_currentPosition.Z:F2}) screen=({sphereScreen.X:F1},{sphereScreen.Y:F1}) | " +
                    $"arc tip world=({arcTip.X:F2},{arcTip.Y:F2},{arcTip.Z:F2}) screen=({arcScreen.X:F1},{arcScreen.Y:F1}) | " +
                    $"worldM=({wm.M11:F2},{wm.M12:F2},{wm.M13:F2},{wm.M14:F2})({wm.M21:F2},{wm.M22:F2},{wm.M23:F2},{wm.M24:F2})({wm.M31:F2},{wm.M32:F2},{wm.M33:F2},{wm.M34:F2})({wm.M41:F2},{wm.M42:F2},{wm.M43:F2},{wm.M44:F2}) | " +
                    $"tris={renderer.TrianglesDrawnThisFrame} lines={renderer.LinesDrawnThisFrame}");
            }
        }

        private Vector3 PositionAt(float t)
        {
            return new Vector3(
                _vx * t,
                _height + _vy * t - 0.5f * _gravity * t * t,
                0f
            );
        }

        private Vector3 VelocityAt(float t)
        {
            return new Vector3(_vx, _vy - _gravity * t, 0f);
        }

        private void DrawViewLine(Vector3 w1, Vector3 w2, Color4 color)
        {
            Vector3 v1 = Vector3.Transform(w1, _camera.ViewMatrix);
            Vector3 v2 = Vector3.Transform(w2, _camera.ViewMatrix);
            _renderer.DrawLineViewSpace(v1, v2, color);
        }

        private void DrawFloorGrid()
        {
            float gridXMax = _range * 1.2f;
            float gridZHalf = _range * 0.6f;
            int step = 10;
            float y = 0f;

            float xStep = gridXMax / step;
            float zStep = (gridZHalf * 2f) / step;

            Color4 axisColor = new Color4(0.8f, 0.8f, 0.9f, 0.9f);

            // Lines parallel to Z (varying X).
            for (int i = 0; i <= step; i++)
            {
                float x = i * xStep;
                DrawViewLine(new Vector3(x, y, -gridZHalf), new Vector3(x, y, gridZHalf), GridColor);
            }

            // Lines parallel to X (varying Z).
            for (int i = 0; i <= step; i++)
            {
                float z = -gridZHalf + i * zStep;
                DrawViewLine(new Vector3(0f, y, z), new Vector3(gridXMax, y, z), GridColor);
            }

            // Center axes.
            DrawViewLine(new Vector3(0f, y, 0f), new Vector3(gridXMax, y, 0f), axisColor);
            DrawViewLine(new Vector3(0f, y, -gridZHalf), new Vector3(0f, y, gridZHalf), axisColor);
            DrawViewLine(new Vector3(0f, 0f, 0f), new Vector3(0f, _height * 1.5f, 0f), axisColor);
        }

        private void DrawPreviewArc()
        {
            Vector3? prev = null;
            for (int i = 0; i < _trailCount; i++)
            {
                if ((i % 2) == 0) { prev = null; continue; } // dashed
                Vector3 p = _trailPoints[i];
                if (prev.HasValue)
                    DrawViewLine(prev.Value, p, PreviewColor);
                prev = p;
            }
        }

        private void DrawSolidTrail()
        {
            int visible = (int)(_time / _trailStep) + 1;
            if (visible > _trailCount) visible = _trailCount;
            if (visible < 2) return;

            Vector3 prev = _trailPoints[0];
            for (int i = 1; i < visible; i++)
            {
                Vector3 p = _trailPoints[i];
                DrawViewLine(prev, p, TrailColor);
                prev = p;
            }
        }

        private void DrawLandingRing()
        {
            float ringRadius = MathHelper.Max(1.5f, _range * 0.02f);
            int segments = 32;
            Vector3 center = new Vector3(_range, 0f, 0f);

            Vector3? prev = null;
            for (int i = 0; i <= segments; i++)
            {
                float angle = 2f * MathF.PI * i / segments;
                Vector3 point = center + new Vector3(MathF.Cos(angle) * ringRadius, 0f, MathF.Sin(angle) * ringRadius);
                if (prev.HasValue)
                    DrawViewLine(prev.Value, point, RingColor);
                prev = point;
            }
        }

        private void DrawHud()
        {
            Color4 hudColor = Color4.White;
            int x = 20;
            int y = 20;
            int scale = 2;
            int lineHeight = 10 * scale; // 20 px per row, rows never touch

            _renderer.DrawString("PROJECTILE MOTION".ToUpperInvariant(), x, y, hudColor);
            y += lineHeight;
            _renderer.DrawString($"V0: {_v0:F1} M/S".ToUpperInvariant(), x, y, hudColor);
            y += lineHeight;
            _renderer.DrawString($"ANGLE: {_angleRad * 180f / MathF.PI:F1} DEG".ToUpperInvariant(), x, y, hudColor);
            y += lineHeight;
            // Clamp displayed T to flightTime once the ball lands so it freezes at impact.
            float displayT = MathHelper.Min(_time, _flightTime);
            _renderer.DrawString($"T: {displayT:F2} S".ToUpperInvariant(), x, y, hudColor);
            y += lineHeight;
            _renderer.DrawString($"X: {_currentPosition.X:F1} M".ToUpperInvariant(), x, y, hudColor);
            y += lineHeight;
            _renderer.DrawString($"Y: {_currentPosition.Y:F1} M".ToUpperInvariant(), x, y, hudColor);
            y += lineHeight;
            _renderer.DrawString($"SPEED: {_currentVelocity.Length():F1} M/S".ToUpperInvariant(), x, y, hudColor);
            y += lineHeight;
            _renderer.DrawString($"RANGE: {_range:F1} M".ToUpperInvariant(), x, y, hudColor);
            y += lineHeight;
            _renderer.DrawString($"MAX H: {_maxHeight:F1} M".ToUpperInvariant(), x, y, hudColor);
        }

        public Camera Camera => _camera;
        public float FlightTime => _flightTime;
        public float Range => _range;
        public float Time => _time;
    }
}
