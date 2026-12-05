using System;
using System.Numerics;
using Contyer.Core.Core;
using Contyer.Core.Math;

namespace Contyer.Core.Rendering
{
    public enum RenderMode
    {
        Wireframe,
        Solid,
        Textured
    }

    public enum ShadingMode
    {
        Flat,
        Gouraud
    }

    public class SoftwareRenderer : IDisposable
    {
        private readonly int _width;
        private readonly int _height;
        private readonly byte[] _backBuffer;
        private readonly float[] _depthBuffer;
        private readonly byte[] _clearBuffer;
        private bool _disposed;

        private Matrix4x4 _worldMatrix = Matrix4x4.Identity;
        private Matrix4x4 _viewMatrix = Matrix4x4.Identity;
        private Matrix4x4 _projectionMatrix = Matrix4x4.Identity;
        private Matrix4x4 _viewProjectionMatrix = Matrix4x4.Identity;

        public int Width => _width;
        public int Height => _height;
        public byte[] BackBuffer => _backBuffer;
        public float[] DepthBuffer => _depthBuffer;

        public RenderMode Mode { get; set; } = RenderMode.Solid;
        public ShadingMode Shading { get; set; } = ShadingMode.Gouraud;
        public bool EnableBackfaceCulling { get; set; } = true;
        public bool EnableDepthBuffer { get; set; } = true;
        public Color4 AmbientLight { get; set; } = new Color4(0.1f, 0.1f, 0.1f);
        public Core.Light[] Lights { get; set; } = Array.Empty<Core.Light>();

        // View-space handedness detection for robust near-plane clipping.
        private bool _viewSpaceZPositive = true;
        private float _viewSpaceNearZ = 0.1f;

        // Per-frame debug counters.
        public int TrianglesDrawnThisFrame { get; private set; }
        public int LinesDrawnThisFrame { get; private set; }

        public SoftwareRenderer(int width, int height)
        {
            _width = width;
            _height = height;
            _backBuffer = new byte[width * height * 4];
            _depthBuffer = new float[width * height];
            _clearBuffer = new byte[4];
            Clear();
        }

        public void Clear(Color4 color = default)
        {
            _clearBuffer[0] = (byte)(color.B * 255);
            _clearBuffer[1] = (byte)(color.G * 255);
            _clearBuffer[2] = (byte)(color.R * 255);
            _clearBuffer[3] = (byte)(color.A * 255);

            int total = _backBuffer.Length;
            int copied = 4;
            Buffer.BlockCopy(_clearBuffer, 0, _backBuffer, 0, 4);
            while (copied < total)
            {
                int toCopy = copied < total - copied ? copied : total - copied;
                Buffer.BlockCopy(_backBuffer, 0, _backBuffer, copied, toCopy);
                copied += toCopy;
            }

            if (EnableDepthBuffer)
                Array.Fill(_depthBuffer, float.MaxValue);

            TrianglesDrawnThisFrame = 0;
            LinesDrawnThisFrame = 0;
        }

        public void ClearDepth()
        {
            Array.Fill(_depthBuffer, float.MaxValue);
        }

        public void PutPixel(int x, int y, Color4 color, float depth = float.MaxValue)
        {
            if (x < 0 || x >= _width || y < 0 || y >= _height) return;
            int index = y * _width + x;
            if (depth < _depthBuffer[index])
            {
                _depthBuffer[index] = depth;
                int pi = index * 4;
                _backBuffer[pi] = (byte)(color.B * 255);
                _backBuffer[pi + 1] = (byte)(color.G * 255);
                _backBuffer[pi + 2] = (byte)(color.R * 255);
                _backBuffer[pi + 3] = (byte)(color.A * 255);
            }
        }

        public void PutPixel(int x, int y, byte b, byte g, byte r, byte a, float depth = float.MaxValue)
        {
            if (x < 0 || x >= _width || y < 0 || y >= _height) return;
            int index = y * _width + x;
            if (depth < _depthBuffer[index])
            {
                _depthBuffer[index] = depth;
                int pi = index * 4;
                _backBuffer[pi] = b;
                _backBuffer[pi + 1] = g;
                _backBuffer[pi + 2] = r;
                _backBuffer[pi + 3] = a;
            }
        }

        public bool DepthTest(int x, int y, float depth)
        {
            if (x < 0 || x >= _width || y < 0 || y >= _height) return false;
            return depth < _depthBuffer[y * _width + x];
        }

        public void DrawPoint(Vector3 point, Color4 color)
        {
            int x = (int)MathF.Round(point.X);
            int y = (int)MathF.Round(point.Y);
            PutPixel(x, y, color, point.Z);
        }

        public void DrawLine(Vector2 p1, Vector2 p2, Color4 color)
        {
            DrawLine((int)p1.X, (int)p1.Y, (int)p2.X, (int)p2.Y, color, 0f, 0f);
        }

        public void DrawLine(int x1, int y1, int x2, int y2, Color4 color, float z1 = 0f, float z2 = 0f)
        {
            int dx = System.Math.Abs(x2 - x1);
            int dy = System.Math.Abs(y2 - y1);
            int sx = x1 < x2 ? 1 : -1;
            int sy = y1 < y2 ? 1 : -1;
            int err = (dx > dy ? dx : -dy) / 2;

            float z = z1;
            int maxStep = System.Math.Max(dx, dy);
            float zStep = maxStep > 0 ? (z2 - z1) / maxStep : 0f;

            byte b = (byte)(color.B * 255);
            byte g = (byte)(color.G * 255);
            byte r = (byte)(color.R * 255);
            byte a = (byte)(color.A * 255);

            while (true)
            {
                if (x1 >= 0 && x1 < _width && y1 >= 0 && y1 < _height)
                {
                    int idx = y1 * _width + x1;
                    if (z < _depthBuffer[idx])
                    {
                        _depthBuffer[idx] = z;
                        int pi = idx * 4;
                        _backBuffer[pi] = b;
                        _backBuffer[pi + 1] = g;
                        _backBuffer[pi + 2] = r;
                        _backBuffer[pi + 3] = a;
                    }
                }

                if (x1 == x2 && y1 == y2) break;
                int e2 = err;
                if (e2 > -dx) { err -= dy; x1 += sx; z += zStep; }
                if (e2 < dy) { err += dx; y1 += sy; z += zStep; }
            }
        }

        public void DrawLineViewSpace(Vector3 view1, Vector3 view2, Color4 color)
        {
            // Near-plane clipping matched to view-space handedness.
            bool InFront(float z) => _viewSpaceZPositive ? (z > _viewSpaceNearZ) : (z < _viewSpaceNearZ);

            bool inFront1 = InFront(view1.Z);
            bool inFront2 = InFront(view2.Z);

            if (!inFront1 && !inFront2)
                return; // Both endpoints behind the near plane.

            if (!inFront1)
            {
                float t = (_viewSpaceNearZ - view1.Z) / (view2.Z - view1.Z);
                view1 = view1 + (view2 - view1) * t;
            }
            else if (!inFront2)
            {
                float t = (_viewSpaceNearZ - view1.Z) / (view2.Z - view1.Z);
                view2 = view1 + (view2 - view1) * t;
            }

            const float depthBias = 0.0002f; // keep lines slightly behind meshes at contact points

            var p1 = ProjectViewSpace(view1);
            var p2 = ProjectViewSpace(view2);

            DrawLine((int)MathF.Round(p1.X), (int)MathF.Round(p1.Y),
                (int)MathF.Round(p2.X), (int)MathF.Round(p2.Y), color, p1.Z + depthBias, p2.Z + depthBias);

            LinesDrawnThisFrame++;
        }

        public void SetMatrices(Matrix4x4 world, Matrix4x4 view, Matrix4x4 projection)
        {
            _worldMatrix = world;
            _viewMatrix = view;
            _projectionMatrix = projection;
            _viewProjectionMatrix = view * projection;
        }

        public void SetCamera(Core.Camera camera)
        {
            _viewMatrix = camera.ViewMatrix;
            _projectionMatrix = camera.ProjectionMatrix;
            _viewProjectionMatrix = _viewMatrix * _projectionMatrix;

            // Detect view-space Z handedness: the camera target is always in front.
            // Left-handed (DirectX) → target has +Z in view space.
            // Right-handed (OpenGL)   → target has -Z in view space.
            Vector3 viewTarget = Vector3.Transform(camera.Target, _viewMatrix);
            _viewSpaceZPositive = viewTarget.Z > 0f;
            _viewSpaceNearZ = _viewSpaceZPositive ? camera.NearPlane : -camera.NearPlane;
        }

        public Vector3 Project(Vector3 worldPoint)
        {
            Vector4 projCoord = Vector4.Transform(new Vector4(worldPoint, 1f), _viewProjectionMatrix);

            if (projCoord.W != 0f)
            {
                projCoord.X /= projCoord.W;
                projCoord.Y /= projCoord.W;
                projCoord.Z /= projCoord.W;
            }

            float x = (projCoord.X + 1f) * 0.5f * _width;
            float y = (-projCoord.Y + 1f) * 0.5f * _height;
            float z = projCoord.Z;

            return new Vector3(x, y, z);
        }

        public void Render(Core.Mesh mesh)
        {
            if (mesh.Vertices == null || mesh.Faces == null)
                return;

            Matrix4x4 world = mesh.WorldMatrix;
            Matrix4x4 worldView = world * _viewMatrix;
            Matrix4x4 worldViewProjection = worldView * _projectionMatrix;

            int vertexCount = mesh.Vertices.Length;
            Vector3[] transformedVertices = new Vector3[vertexCount];
            Vector3[] transformedNormals = new Vector3[vertexCount];
            Color4[] vertexColors = new Color4[vertexCount];

            for (int i = 0; i < vertexCount; i++)
            {
                Core.Vertex vertex = mesh.Vertices[i];
                transformedVertices[i] = ProjectVertex(vertex.Position, worldViewProjection);
                transformedNormals[i] = Vector3.TransformNormal(vertex.Normal, world);
                transformedNormals[i] = Vector3.Normalize(transformedNormals[i]);

                if (Shading == ShadingMode.Gouraud)
                {
                    vertexColors[i] = CalculateLighting(vertex.Position, vertex.Normal, world, vertex.Color);
                }
            }

            foreach (Core.Face face in mesh.Faces)
            {
                if (face.A >= vertexCount || face.B >= vertexCount || face.C >= vertexCount)
                    continue;

                Vector3 v1 = transformedVertices[face.A];
                Vector3 v2 = transformedVertices[face.B];
                Vector3 v3 = transformedVertices[face.C];

                if (EnableBackfaceCulling && IsBackface(v1, v2, v3))
                    continue;

                TrianglesDrawnThisFrame++;

                if (Mode == RenderMode.Wireframe)
                {
                    DrawWireframeTriangle(v1, v2, v3, Color4.White);
                }
                else
                {
                    Color4 faceColor = Color4.White;
                    if (Shading == ShadingMode.Flat)
                    {
                        Vector3 normal = CalculateFaceNormal(mesh.Vertices[face.A].Position,
                            mesh.Vertices[face.B].Position, mesh.Vertices[face.C].Position, world);
                        faceColor = CalculateLighting(mesh.Vertices[face.A].Position, normal, world, Color4.White);
                    }

                    Color4 c1 = Shading == ShadingMode.Gouraud ? vertexColors[face.A] : faceColor;
                    Color4 c2 = Shading == ShadingMode.Gouraud ? vertexColors[face.B] : faceColor;
                    Color4 c3 = Shading == ShadingMode.Gouraud ? vertexColors[face.C] : faceColor;

                    Vector2 uv1 = mesh.Vertices[face.A].TextureCoordinates;
                    Vector2 uv2 = mesh.Vertices[face.B].TextureCoordinates;
                    Vector2 uv3 = mesh.Vertices[face.C].TextureCoordinates;

                    DrawTriangle(v1, v2, v3, c1, c2, c3, uv1, uv2, uv3);
                }
            }
        }

        private Vector3 ProjectVertex(Vector3 vertex, Matrix4x4 worldViewProjection)
        {
            Vector4 projCoord = Vector4.Transform(new Vector4(vertex, 1f), worldViewProjection);

            if (projCoord.W > 0.0001f)
            {
                projCoord.X /= projCoord.W;
                projCoord.Y /= projCoord.W;
                projCoord.Z /= projCoord.W;
            }
            else
            {
                projCoord.X = 0f;
                projCoord.Y = 0f;
                projCoord.Z = 1f;
            }

            float x = (projCoord.X + 1f) * 0.5f * _width;
            float y = (-projCoord.Y + 1f) * 0.5f * _height;
            float z = projCoord.Z;

            return new Vector3(x, y, z);
        }

        public Vector3 ProjectViewSpace(Vector3 viewCoord)
        {
            Vector4 projCoord = Vector4.Transform(new Vector4(viewCoord, 1f), _projectionMatrix);

            if (projCoord.W > 0.0001f)
            {
                projCoord.X /= projCoord.W;
                projCoord.Y /= projCoord.W;
                projCoord.Z /= projCoord.W;
            }
            else
            {
                projCoord.X = 0f;
                projCoord.Y = 0f;
                projCoord.Z = 1f;
            }

            float x = (projCoord.X + 1f) * 0.5f * _width;
            float y = (-projCoord.Y + 1f) * 0.5f * _height;
            float z = projCoord.Z;

            return new Vector3(x, y, z);
        }

        private bool IsBackface(Vector3 v1, Vector3 v2, Vector3 v3)
        {
            Vector3 edge1 = v2 - v1;
            Vector3 edge2 = v3 - v1;
            Vector3 normal = Vector3.Cross(edge1, edge2);
            return normal.Z > 0;
        }

        private Vector3 CalculateFaceNormal(Vector3 p1, Vector3 p2, Vector3 p3, Matrix4x4 world)
        {
            Vector3 wp1 = Vector3.Transform(p1, world);
            Vector3 wp2 = Vector3.Transform(p2, world);
            Vector3 wp3 = Vector3.Transform(p3, world);

            Vector3 edge1 = wp2 - wp1;
            Vector3 edge2 = wp3 - wp1;
            Vector3 normal = Vector3.Cross(edge1, edge2);

            return Vector3.Normalize(normal);
        }

        private Color4 CalculateLighting(Vector3 worldPosition, Vector3 worldNormal, Matrix4x4 world, Color4 baseColor)
        {
            Color4 finalColor = AmbientLight * baseColor;

            foreach (Core.Light light in Lights)
            {
                Vector3 lightDir = light.GetDirection(worldPosition);
                if (lightDir == Vector3.Zero)
                    continue;

                float diff = MathHelper.Max(0f, Vector3.Dot(worldNormal, lightDir));
                Color4 lightColor = light.GetColor(worldPosition);
                finalColor += baseColor * lightColor * diff;
            }

            return new Color4(
                MathHelper.Clamp(finalColor.R, 0f, 1f),
                MathHelper.Clamp(finalColor.G, 0f, 1f),
                MathHelper.Clamp(finalColor.B, 0f, 1f),
                baseColor.A
            );
        }

        private void DrawWireframeTriangle(Vector3 v1, Vector3 v2, Vector3 v3, Color4 color)
        {
            DrawLine((int)MathF.Round(v1.X), (int)MathF.Round(v1.Y),
                (int)MathF.Round(v2.X), (int)MathF.Round(v2.Y), color, v1.Z, v2.Z);
            DrawLine((int)MathF.Round(v2.X), (int)MathF.Round(v2.Y),
                (int)MathF.Round(v3.X), (int)MathF.Round(v3.Y), color, v2.Z, v3.Z);
            DrawLine((int)MathF.Round(v3.X), (int)MathF.Round(v3.Y),
                (int)MathF.Round(v1.X), (int)MathF.Round(v1.Y), color, v3.Z, v1.Z);
        }

        private static void Swap<T>(ref T a, ref T b)
        {
            T temp = a;
            a = b;
            b = temp;
        }

        private static float Edge(Vector3 a, Vector3 b, Vector3 c)
        {
            return (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        }

        private void DrawTriangle(Vector3 v1, Vector3 v2, Vector3 v3,
            Color4 c1, Color4 c2, Color4 c3,
            Vector2 uv1, Vector2 uv2, Vector2 uv3)
        {
            // Guard against NaN/Infinity in vertex positions.
            if (float.IsNaN(v1.X) || float.IsNaN(v1.Y) || float.IsNaN(v1.Z) ||
                float.IsNaN(v2.X) || float.IsNaN(v2.Y) || float.IsNaN(v2.Z) ||
                float.IsNaN(v3.X) || float.IsNaN(v3.Y) || float.IsNaN(v3.Z) ||
                float.IsInfinity(v1.X) || float.IsInfinity(v1.Y) || float.IsInfinity(v1.Z) ||
                float.IsInfinity(v2.X) || float.IsInfinity(v2.Y) || float.IsInfinity(v2.Z) ||
                float.IsInfinity(v3.X) || float.IsInfinity(v3.Y) || float.IsInfinity(v3.Z))
                return;

            // Compute signed 2D area. Degenerate triangles are skipped.
            float area = Edge(v1, v2, v3);
            if (MathF.Abs(area) < 1e-4f)
                return;

            // Bounding box, clamped to screen.
            float minX = MathF.Min(v1.X, MathF.Min(v2.X, v3.X));
            float maxX = MathF.Max(v1.X, MathF.Max(v2.X, v3.X));
            float minY = MathF.Min(v1.Y, MathF.Min(v2.Y, v3.Y));
            float maxY = MathF.Max(v1.Y, MathF.Max(v2.Y, v3.Y));

            int minXi = System.Math.Max(0, (int)MathF.Floor(minX));
            int maxXi = System.Math.Min(_width - 1, (int)MathF.Ceiling(maxX));
            int minYi = System.Math.Max(0, (int)MathF.Floor(minY));
            int maxYi = System.Math.Min(_height - 1, (int)MathF.Ceiling(maxY));

            if (minXi > maxXi || minYi > maxYi)
                return;

            float invArea = 1f / area;

            for (int y = minYi; y <= maxYi; y++)
            {
                float fy = y + 0.5f;
                int rowBase = y * _width;
                int bufferRowBase = rowBase * 4;

                for (int x = minXi; x <= maxXi; x++)
                {
                    float fx = x + 0.5f;
                    Vector3 p = new Vector3(fx, fy, 0f);

                    float w0 = Edge(v2, v3, p) * invArea;
                    float w1 = Edge(v3, v1, p) * invArea;
                    float w2 = Edge(v1, v2, p) * invArea;

                    if (w0 >= 0f && w1 >= 0f && w2 >= 0f)
                    {
                        float z = w0 * v1.Z + w1 * v2.Z + w2 * v3.Z;

                        int depthIndex = rowBase + x;
                        if (z >= _depthBuffer[depthIndex])
                            continue;

                        _depthBuffer[depthIndex] = z;

                        Color4 color = new Color4(
                            c1.R * w0 + c2.R * w1 + c3.R * w2,
                            c1.G * w0 + c2.G * w1 + c3.G * w2,
                            c1.B * w0 + c2.B * w1 + c3.B * w2,
                            c1.A * w0 + c2.A * w1 + c3.A * w2
                        );

                        int pi = bufferRowBase + x * 4;
                        _backBuffer[pi] = (byte)(color.B * 255);
                        _backBuffer[pi + 1] = (byte)(color.G * 255);
                        _backBuffer[pi + 2] = (byte)(color.R * 255);
                        _backBuffer[pi + 3] = (byte)(color.A * 255);
                    }
                }
            }
        }

        private static readonly Dictionary<char, byte[]> Font5x7 = new()
        {
            [' '] = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 },
            ['A'] = new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
            ['B'] = new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E },
            ['C'] = new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E },
            ['D'] = new byte[] { 0x1E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x1E },
            ['E'] = new byte[] { 0x1F, 0x10, 0x1E, 0x10, 0x10, 0x10, 0x1F },
            ['F'] = new byte[] { 0x1F, 0x10, 0x1E, 0x10, 0x10, 0x10, 0x10 },
            ['G'] = new byte[] { 0x0E, 0x11, 0x10, 0x16, 0x11, 0x11, 0x0E },
            ['H'] = new byte[] { 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11, 0x11 },
            ['I'] = new byte[] { 0x1E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x1E },
            ['J'] = new byte[] { 0x04, 0x04, 0x04, 0x04, 0x04, 0x11, 0x0E },
            ['K'] = new byte[] { 0x11, 0x13, 0x15, 0x19, 0x11, 0x11, 0x11 },
            ['L'] = new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F },
            ['M'] = new byte[] { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 },
            ['N'] = new byte[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 },
            ['O'] = new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
            ['P'] = new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 },
            ['Q'] = new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x15, 0x11, 0x0E },
            ['R'] = new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 },
            ['S'] = new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x11, 0x0E },
            ['T'] = new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 },
            ['U'] = new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
            ['V'] = new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 },
            ['W'] = new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11 },
            ['X'] = new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11 },
            ['Y'] = new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04 },
            ['Z'] = new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F },
            ['0'] = new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E },
            ['1'] = new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E },
            ['2'] = new byte[] { 0x0E, 0x11, 0x01, 0x0E, 0x10, 0x10, 0x1F },
            ['3'] = new byte[] { 0x0E, 0x11, 0x01, 0x0E, 0x01, 0x11, 0x0E },
            ['4'] = new byte[] { 0x01, 0x03, 0x05, 0x09, 0x1F, 0x01, 0x01 },
            ['5'] = new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E },
            ['6'] = new byte[] { 0x0E, 0x11, 0x10, 0x1E, 0x11, 0x11, 0x0E },
            ['7'] = new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 },
            ['8'] = new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E },
            ['9'] = new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x01, 0x0E },
            [':'] = new byte[] { 0x00, 0x0A, 0x0A, 0x00, 0x0A, 0x0A, 0x00 },
            ['.'] = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x0A, 0x0A, 0x00 },
            ['='] = new byte[] { 0x00, 0x00, 0x1E, 0x00, 0x1E, 0x00, 0x00 },
            ['-'] = new byte[] { 0x00, 0x00, 0x00, 0x1E, 0x00, 0x00, 0x00 },
            ['/'] = new byte[] { 0x10, 0x08, 0x04, 0x02, 0x01, 0x00, 0x00 },
            ['?'] = new byte[] { 0x0E, 0x11, 0x01, 0x02, 0x04, 0x00, 0x04 },
        };

        public void DrawString(string text, int x, int y, Color4 color)
        {
            byte b = (byte)(color.B * 255);
            byte g = (byte)(color.G * 255);
            byte r = (byte)(color.R * 255);
            byte a = (byte)(color.A * 255);

            const int scale = 2;
            const int charAdvance = 6 * scale;

            int cx = x;
            foreach (char c in text)
            {
                byte[] rows;
                if (c == ' ')
                {
                    cx += charAdvance;
                    continue;
                }
                if (!Font5x7.TryGetValue(c, out rows))
                    rows = Font5x7['?']!;

                for (int row = 0; row < 7; row++)
                {
                    byte rowData = rows[row];
                    for (int col = 0; col < 5; col++)
                    {
                        if ((rowData & (1 << (4 - col))) != 0)
                        {
                            for (int dy = 0; dy < scale; dy++)
                            {
                                int py = y + row * scale + dy;
                                if (py < 0 || py >= _height) continue;
                                int rowBase = py * _width * 4;
                                for (int dx = 0; dx < scale; dx++)
                                {
                                    int px = cx + col * scale + dx;
                                    if (px < 0 || px >= _width) continue;
                                    int idx = rowBase + px * 4;
                                    _backBuffer[idx] = b;
                                    _backBuffer[idx + 1] = g;
                                    _backBuffer[idx + 2] = r;
                                    _backBuffer[idx + 3] = a;
                                }
                            }
                        }
                    }
                }
                cx += charAdvance;
            }
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
            }
        }
    }
}
