using System;
using System.Numerics;
using Contyer.Core.Core;
using Contyer.Core.Math;

namespace Contyer.Core.Math
{
    public static class ProceduralMeshes
    {
        public static Mesh CreateBox(string name = "Box", Vector3 size = default)
        {
            if (size == default) size = Vector3.One;
            float hx = size.X * 0.5f;
            float hy = size.Y * 0.5f;
            float hz = size.Z * 0.5f;

            var vertices = new Vertex[]
            {
                // Front (z=+hz), normal +Z
                new Vertex(new Vector3(-hx, -hy, hz), new Vector3(0, 0, 1), new Vector2(0, 1)),
                new Vertex(new Vector3(hx, -hy, hz), new Vector3(0, 0, 1), new Vector2(1, 1)),
                new Vertex(new Vector3(hx, hy, hz), new Vector3(0, 0, 1), new Vector2(1, 0)),
                new Vertex(new Vector3(-hx, hy, hz), new Vector3(0, 0, 1), new Vector2(0, 0)),
                // Back (z=-hz), normal -Z
                new Vertex(new Vector3(hx, -hy, -hz), new Vector3(0, 0, -1), new Vector2(0, 1)),
                new Vertex(new Vector3(-hx, -hy, -hz), new Vector3(0, 0, -1), new Vector2(1, 1)),
                new Vertex(new Vector3(-hx, hy, -hz), new Vector3(0, 0, -1), new Vector2(1, 0)),
                new Vertex(new Vector3(hx, hy, -hz), new Vector3(0, 0, -1), new Vector2(0, 0)),
                // Left (x=-hx), normal -X
                new Vertex(new Vector3(-hx, -hy, -hz), new Vector3(-1, 0, 0), new Vector2(0, 1)),
                new Vertex(new Vector3(-hx, -hy, hz), new Vector3(-1, 0, 0), new Vector2(1, 1)),
                new Vertex(new Vector3(-hx, hy, hz), new Vector3(-1, 0, 0), new Vector2(1, 0)),
                new Vertex(new Vector3(-hx, hy, -hz), new Vector3(-1, 0, 0), new Vector2(0, 0)),
                // Right (x=+hx), normal +X
                new Vertex(new Vector3(hx, -hy, hz), new Vector3(1, 0, 0), new Vector2(0, 1)),
                new Vertex(new Vector3(hx, -hy, -hz), new Vector3(1, 0, 0), new Vector2(1, 1)),
                new Vertex(new Vector3(hx, hy, -hz), new Vector3(1, 0, 0), new Vector2(1, 0)),
                new Vertex(new Vector3(hx, hy, hz), new Vector3(1, 0, 0), new Vector2(0, 0)),
                // Top (y=+hy), normal +Y
                new Vertex(new Vector3(-hx, hy, hz), new Vector3(0, 1, 0), new Vector2(0, 1)),
                new Vertex(new Vector3(hx, hy, hz), new Vector3(0, 1, 0), new Vector2(1, 1)),
                new Vertex(new Vector3(hx, hy, -hz), new Vector3(0, 1, 0), new Vector2(1, 0)),
                new Vertex(new Vector3(-hx, hy, -hz), new Vector3(0, 1, 0), new Vector2(0, 0)),
                // Bottom (y=-hy), normal -Y
                new Vertex(new Vector3(-hx, -hy, -hz), new Vector3(0, -1, 0), new Vector2(0, 1)),
                new Vertex(new Vector3(hx, -hy, -hz), new Vector3(0, -1, 0), new Vector2(1, 1)),
                new Vertex(new Vector3(hx, -hy, hz), new Vector3(0, -1, 0), new Vector2(1, 0)),
                new Vertex(new Vector3(-hx, -hy, hz), new Vector3(0, -1, 0), new Vector2(0, 0)),
            };

            var faces = new Face[]
            {
                new Face(0, 1, 2), new Face(0, 2, 3),
                new Face(4, 5, 6), new Face(4, 6, 7),
                new Face(8, 9, 10), new Face(8, 10, 11),
                new Face(12, 13, 14), new Face(12, 14, 15),
                new Face(16, 17, 18), new Face(16, 18, 19),
                new Face(20, 21, 22), new Face(20, 22, 23),
            };

            return new Mesh(name, vertices, faces);
        }

        public static Mesh CreateSphere(string name = "Sphere", float radius = 1f, int latitudeSegments = 12, int longitudeSegments = 16)
        {
            if (latitudeSegments < 2) latitudeSegments = 2;
            if (longitudeSegments < 3) longitudeSegments = 3;

            int vertexCount = (latitudeSegments + 1) * (longitudeSegments + 1);
            var vertices = new Vertex[vertexCount];

            int index = 0;
            for (int lat = 0; lat <= latitudeSegments; lat++)
            {
                float theta = MathF.PI * lat / latitudeSegments;
                float sinTheta = MathF.Sin(theta);
                float cosTheta = MathF.Cos(theta);

                for (int lon = 0; lon <= longitudeSegments; lon++)
                {
                    float phi = 2f * MathF.PI * lon / longitudeSegments;
                    float sinPhi = MathF.Sin(phi);
                    float cosPhi = MathF.Cos(phi);

                    float x = cosPhi * sinTheta;
                    float y = cosTheta;
                    float z = sinPhi * sinTheta;

                    Vector3 position = new Vector3(x, y, z) * radius;
                    Vector3 normal = Vector3.Normalize(position);
                    float u = (float)lon / longitudeSegments;
                    float v = (float)lat / latitudeSegments;

                    vertices[index++] = new Vertex(position, normal, new Vector2(u, v));
                }
            }

            int faceCount = latitudeSegments * longitudeSegments * 2;
            var faces = new Face[faceCount];
            int f = 0;
            for (int lat = 0; lat < latitudeSegments; lat++)
            {
                for (int lon = 0; lon < longitudeSegments; lon++)
                {
                    int i0 = lat * (longitudeSegments + 1) + lon;
                    int i1 = i0 + 1;
                    int i2 = (lat + 1) * (longitudeSegments + 1) + lon;
                    int i3 = i2 + 1;

                    faces[f++] = new Face(i0, i1, i2);
                    faces[f++] = new Face(i1, i3, i2);
                }
            }

            return new Mesh(name, vertices, faces);
        }

        public static Mesh CreateArrow(string name = "Arrow", float shaftLength = 1f, float shaftRadius = 0.05f,
            float headLength = 0.3f, float headRadius = 0.15f, int segments = 8)
        {
            if (segments < 3) segments = 3;
            var vertices = new System.Collections.Generic.List<Vertex>();
            var faces = new System.Collections.Generic.List<Face>();

            void AddVertex(Vector3 p, Vector3 n) => vertices.Add(new Vertex(p, n));

            // Shaft cylinder (along +Y from 0 to shaftLength)
            int shaftStart = vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float angle = 2f * MathF.PI * i / segments;
                float cx = MathF.Cos(angle) * shaftRadius;
                float cz = MathF.Sin(angle) * shaftRadius;
                Vector3 axis = new Vector3(cx, 0f, cz);
                AddVertex(new Vector3(cx, 0f, cz), Vector3.Normalize(axis));           // bottom
                AddVertex(new Vector3(cx, shaftLength, cz), Vector3.Normalize(axis)); // top
            }
            int shaftBottomBase = shaftStart;
            int shaftTopBase = shaftStart + 1;
            for (int i = 0; i < segments; i++)
            {
                int a0 = shaftBottomBase + i * 2;
                int a1 = shaftBottomBase + ((i + 1) % segments) * 2;
                int b0 = shaftTopBase + i * 2;
                int b1 = shaftTopBase + ((i + 1) % segments) * 2;
                faces.Add(new Face(a0, a1, b0));
                faces.Add(new Face(b0, a1, b1));
            }
            // Shaft caps
            int shaftBottomCenter = vertices.Count; AddVertex(Vector3.Zero, -Vector3.UnitY);
            int shaftTopCenter = vertices.Count; AddVertex(new Vector3(0, shaftLength, 0), Vector3.UnitY);
            for (int i = 0; i < segments; i++)
            {
                int a0 = shaftBottomBase + i * 2;
                int a1 = shaftBottomBase + ((i + 1) % segments) * 2;
                faces.Add(new Face(shaftBottomCenter, a1, a0));
                int b0 = shaftTopBase + i * 2;
                int b1 = shaftTopBase + ((i + 1) % segments) * 2;
                faces.Add(new Face(shaftTopCenter, b0, b1));
            }

            // Head cone (from shaftLength to shaftLength+headLength, radius headRadius->0)
            int headBase = vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float angle = 2f * MathF.PI * i / segments;
                float cx = MathF.Cos(angle) * headRadius;
                float cz = MathF.Sin(angle) * headRadius;
                Vector3 axis = new Vector3(cx, 0f, cz);
                AddVertex(new Vector3(cx, shaftLength, cz), Vector3.Normalize(new Vector3(cx, headRadius, cz)));
            }
            int headTip = vertices.Count; AddVertex(new Vector3(0, shaftLength + headLength, 0), Vector3.UnitY);
            for (int i = 0; i < segments; i++)
            {
                int a0 = headBase + i;
                int a1 = headBase + ((i + 1) % segments);
                faces.Add(new Face(a0, a1, headTip));
            }
            // Head base cap
            int headBottomCenter = vertices.Count; AddVertex(new Vector3(0, shaftLength, 0), -Vector3.UnitY);
            for (int i = 0; i < segments; i++)
            {
                int a0 = headBase + i;
                int a1 = headBase + ((i + 1) % segments);
                faces.Add(new Face(headBottomCenter, a0, a1));
            }

            return new Mesh(name, vertices.ToArray(), faces.ToArray());
        }
    }
}
