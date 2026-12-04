using System.Collections.Generic;
using UnityEngine;

namespace Procedural
{
    public static class ProceduralMeshBuilder
    {
        public static Mesh BuildBox(Vector3 size)
        {
            Mesh mesh = new Mesh();
            float x = size.x * 0.5f;
            float y = size.y * 0.5f;
            float z = size.z * 0.5f;

            // 24 vertices mapped strictly clockwise (Bottom-Left, Top-Left, Top-Right, Bottom-Right) 
            // from the perspective of looking directly at each face.
            Vector3[] vertices = new Vector3[24]
            {
                // Front (Z+)
                new Vector3(+x, -y, +z), new Vector3(+x, +y, +z), new Vector3(-x, +y, +z), new Vector3(-x, -y, +z),
                // Back (Z-)
                new Vector3(-x, -y, -z), new Vector3(-x, +y, -z), new Vector3(+x, +y, -z), new Vector3(+x, -y, -z),
                // Left (X-)
                new Vector3(-x, -y, +z), new Vector3(-x, +y, +z), new Vector3(-x, +y, -z), new Vector3(-x, -y, -z),
                // Right (X+)
                new Vector3(+x, -y, -z), new Vector3(+x, +y, -z), new Vector3(+x, +y, +z), new Vector3(+x, -y, +z),
                // Top (Y+)
                new Vector3(-x, +y, -z), new Vector3(-x, +y, +z), new Vector3(+x, +y, +z), new Vector3(+x, +y, -z),
                // Bottom (Y-)
                new Vector3(-x, -y, +z), new Vector3(-x, -y, -z), new Vector3(+x, -y, -z), new Vector3(+x, -y, +z)
            };

            int[] triangles = new int[36];
            Vector2[] uvs = new Vector2[24];

            for (int i = 0; i < 6; i++)
            {
                int v = i * 4;
                int t = i * 6;

                // Clockwise winding order: BL -> TL -> TR, BL -> TR -> BR
                triangles[t + 0] = v + 0;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v + 0;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;

                // Standard UV mapping for each face
                uvs[v + 0] = new Vector2(0, 0);
                uvs[v + 1] = new Vector2(0, 1);
                uvs[v + 2] = new Vector2(1, 1);
                uvs[v + 3] = new Vector2(1, 0);
            }

            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.uv = uvs;
            mesh.RecalculateNormals(); 
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh BuildPyramid(Vector3 size)
        {
            Mesh mesh = new Mesh();
            float x = size.x * 0.5f;
            float y = size.y * 0.5f;
            float z = size.z * 0.5f;

            Vector3 tip = new Vector3(0, y, 0);
            
            // Mapped clockwise: Top, Bottom-Right, Bottom-Left
            Vector3[] vertices = new Vector3[16]
            {
                // Front (Z+)
                tip, new Vector3(-x, -y, +z), new Vector3(+x, -y, +z), 
                // Back (Z-)
                tip, new Vector3(+x, -y, -z), new Vector3(-x, -y, -z), 
                // Left (X-)
                tip, new Vector3(-x, -y, -z), new Vector3(-x, -y, +z), 
                // Right (X+)
                tip, new Vector3(+x, -y, +z), new Vector3(+x, -y, -z), 
                // Bottom (Y-) - Quad: BL, TL, TR, BR
                new Vector3(-x, -y, +z), new Vector3(-x, -y, -z), new Vector3(+x, -y, -z), new Vector3(+x, -y, +z) 
            };

            int[] triangles = new int[18]
            {
                0, 1, 2,       // Front
                3, 4, 5,       // Back
                6, 7, 8,       // Left
                9, 10, 11,     // Right
                12, 13, 14, 12, 14, 15 // Bottom
            };

            Vector2[] uvs = new Vector2[16]
            {
                new Vector2(0.5f, 1), new Vector2(1, 0), new Vector2(0, 0),
                new Vector2(0.5f, 1), new Vector2(1, 0), new Vector2(0, 0),
                new Vector2(0.5f, 1), new Vector2(1, 0), new Vector2(0, 0),
                new Vector2(0.5f, 1), new Vector2(1, 0), new Vector2(0, 0),
                new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0)
            };

            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh BuildSphere(int segments, int rings, float radius)
        {
            segments = Mathf.Max(3, segments);
            rings = Mathf.Max(2, rings);

            Mesh mesh = new Mesh();
            List<Vector3> vertices = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> triangles = new List<int>();

            vertices.Add(new Vector3(0f, radius, 0f));
            uvs.Add(new Vector2(0.5f, 1f));

            for (int r = 0; r < rings - 1; r++)
            {
                float v = (float)(r + 1) / rings;
                float phi = Mathf.PI * v;
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);

                for (int s = 0; s < segments; s++)
                {
                    float u = (float)s / segments;
                    float theta = Mathf.PI * 2f * u; 

                    vertices.Add(new Vector3(
                        sinPhi * Mathf.Cos(theta) * radius,
                        cosPhi * radius,
                        sinPhi * Mathf.Sin(theta) * radius
                    ));
                    uvs.Add(new Vector2(u, 1f - v));
                }
            }

            int bottomIndex = vertices.Count;
            vertices.Add(new Vector3(0f, -radius, 0f));
            uvs.Add(new Vector2(0.5f, 0f));

            // Fixed Clockwise Winding Order for top cap
            for (int s = 0; s < segments; s++)
            {
                triangles.Add(0); 
                triangles.Add(1 + s);
                triangles.Add(1 + (s + 1) % segments);
            }

            for (int r = 0; r < rings - 2; r++)
            {
                int ring0 = 1 + r * segments;
                int ring1 = 1 + (r + 1) * segments;

                for (int s = 0; s < segments; s++)
                {
                    int v0 = ring0 + s;
                    int v1 = ring0 + (s + 1) % segments;
                    int v2 = ring1 + (s + 1) % segments;
                    int v3 = ring1 + s;

                    // Fixed Clockwise quads for the body
                    triangles.Add(v0); triangles.Add(v3); triangles.Add(v2);
                    triangles.Add(v0); triangles.Add(v2); triangles.Add(v1);
                }
            }

            // Fixed Clockwise Winding Order for bottom cap
            int lastRingStart = bottomIndex - segments;
            for (int s = 0; s < segments; s++)
            {
                triangles.Add(bottomIndex);
                triangles.Add(lastRingStart + (s + 1) % segments);
                triangles.Add(lastRingStart + s);
            }

            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);

            // Calculate mathematically perfect normals for smooth spheres
            Vector3[] normals = new Vector3[vertices.Count];
            for (int i = 0; i < vertices.Count; i++) normals[i] = vertices[i].normalized;
            mesh.normals = normals;
            
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}