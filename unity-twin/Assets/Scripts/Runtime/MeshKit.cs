using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmartFactory.Twin
{
    public sealed class MeshKit
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();

        public int VertexCount => vertices.Count;
        public bool IsEmpty => triangles.Count == 0;

        public void AddBox(Vector3 center, Vector3 size, Quaternion rotation)
        {
            Vector3 h = size * 0.5f;
            AddFace(center, rotation, Vector3.right, Vector3.forward, Vector3.up, h.x, h.z, h.y, size.x, size.z);
            AddFace(center, rotation, Vector3.right, Vector3.back, Vector3.down, h.x, h.z, h.y, size.x, size.z);
            AddFace(center, rotation, Vector3.right, Vector3.up, Vector3.back, h.x, h.y, h.z, size.x, size.y);
            AddFace(center, rotation, Vector3.left, Vector3.up, Vector3.forward, h.x, h.y, h.z, size.x, size.y);
            AddFace(center, rotation, Vector3.forward, Vector3.up, Vector3.right, h.z, h.y, h.x, size.z, size.y);
            AddFace(center, rotation, Vector3.back, Vector3.up, Vector3.left, h.z, h.y, h.x, size.z, size.y);
        }

        public void AddBox(Vector3 center, Vector3 size) => AddBox(center, size, Quaternion.identity);

        public void AddBeam(Vector3 a, Vector3 b, float width, float height)
        {
            Vector3 dir = (b - a).normalized;
            AddBeam(a, b, width, height, Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up);
        }

        public void AddBeam(Vector3 a, Vector3 b, float width, float height, Vector3 up)
        {
            Vector3 dir = b - a;
            float length = dir.magnitude;
            if (length < 1e-4f) return;
            var rot = Quaternion.LookRotation(dir / length, up);
            AddBox((a + b) * 0.5f, new Vector3(width, height, length), rot);
        }

        private void AddFace(Vector3 c, Quaternion r, Vector3 u, Vector3 v, Vector3 n, float hu, float hv, float hn,
                             float su, float sv)
        {
            int start = vertices.Count;
            Vector3 wn = r * n;
            Vector3 wu = r * u * hu;
            Vector3 wv = r * v * hv;
            Vector3 o = c + wn * hn;
            vertices.Add(o - wu - wv);
            vertices.Add(o + wu - wv);
            vertices.Add(o + wu + wv);
            vertices.Add(o - wu + wv);
            for (int i = 0; i < 4; i++) normals.Add(wn);
            uvs.Add(new Vector2(0, 0));
            uvs.Add(new Vector2(su, 0));
            uvs.Add(new Vector2(su, sv));
            uvs.Add(new Vector2(0, sv));
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 1);
            triangles.Add(start);
            triangles.Add(start + 3);
            triangles.Add(start + 2);
        }

        public void AddCylinder(Vector3 a, Vector3 b, float radius, int segments = 12, bool caps = true)
        {
            AddFrustum(a, b, radius, radius, segments, caps);
        }

        public void AddFrustum(Vector3 a, Vector3 b, float radiusA, float radiusB, int segments = 12, bool caps = true)
        {
            Vector3 axis = b - a;
            float length = axis.magnitude;
            if (length < 1e-5f) return;
            axis /= length;
            Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 up = Vector3.Cross(side, axis);
            float slope = (radiusA - radiusB) / length;
            int start = vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float ang = i * Mathf.PI * 2f / segments;
                Vector3 radial = side * Mathf.Cos(ang) + up * Mathf.Sin(ang);
                Vector3 n = (radial + axis * slope).normalized;
                vertices.Add(a + radial * radiusA);
                vertices.Add(b + radial * radiusB);
                normals.Add(n);
                normals.Add(n);
                float u = (float)i / segments * Mathf.PI * 2f * Mathf.Max(radiusA, radiusB);
                uvs.Add(new Vector2(u, 0));
                uvs.Add(new Vector2(u, length));
            }
            for (int i = 0; i < segments; i++)
            {
                int k = start + i * 2;
                triangles.Add(k);
                triangles.Add(k + 1);
                triangles.Add(k + 3);
                triangles.Add(k);
                triangles.Add(k + 3);
                triangles.Add(k + 2);
            }
            if (!caps) return;
            AddDisc(a, -axis, side, up, radiusA, segments);
            AddDisc(b, axis, side, up, radiusB, segments);
        }

        private void AddDisc(Vector3 center, Vector3 normal, Vector3 side, Vector3 up, float radius, int segments)
        {
            if (radius <= 0f) return;
            int c = vertices.Count;
            vertices.Add(center);
            normals.Add(normal);
            uvs.Add(Vector2.zero);
            for (int i = 0; i <= segments; i++)
            {
                float ang = i * Mathf.PI * 2f / segments;
                Vector3 radial = side * Mathf.Cos(ang) + up * Mathf.Sin(ang);
                vertices.Add(center + radial * radius);
                normals.Add(normal);
                uvs.Add(new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * radius);
            }
            bool flip = Vector3.Dot(Vector3.Cross(side, up), normal) < 0f;
            for (int i = 0; i < segments; i++)
            {
                triangles.Add(c);
                triangles.Add(flip ? c + 2 + i : c + 1 + i);
                triangles.Add(flip ? c + 1 + i : c + 2 + i);
            }
        }

        public void AddLathe(Vector3 center, Vector3 axis, IList<Vector2> profile, int segments, bool outward = true)
        {
            axis = axis.normalized;
            Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 up = Vector3.Cross(side, axis);
            var rings = new List<Vector3[]>();
            for (int p = 0; p < profile.Count; p++)
            {
                var ring = new Vector3[segments];
                for (int i = 0; i < segments; i++)
                {
                    float ang = i * Mathf.PI * 2f / segments;
                    Vector3 radial = side * Mathf.Cos(ang) + up * Mathf.Sin(ang);
                    ring[i] = center + axis * profile[p].y + radial * profile[p].x;
                }
                rings.Add(ring);
            }
            AddLoft(rings, true, outward);
        }

        public void AddLoft(IList<Vector3[]> rings, bool closedRing, bool flip)
        {
            int count = rings[0].Length;
            int start = vertices.Count;
            float v = 0f;
            for (int s = 0; s < rings.Count; s++)
            {
                if (s > 0) v += (rings[s][0] - rings[s - 1][0]).magnitude;
                float u = 0f;
                for (int i = 0; i < count; i++)
                {
                    if (i > 0) u += (rings[s][i] - rings[s][i - 1]).magnitude;
                    vertices.Add(rings[s][i]);
                    normals.Add(Vector3.zero);
                    uvs.Add(new Vector2(u, v));
                }
            }
            int segs = closedRing ? count : count - 1;
            int triStart = triangles.Count;
            for (int s = 0; s < rings.Count - 1; s++)
            {
                for (int i = 0; i < segs; i++)
                {
                    int i1 = (i + 1) % count;
                    int a = start + s * count + i;
                    int b = start + s * count + i1;
                    int c = start + (s + 1) * count + i;
                    int d = start + (s + 1) * count + i1;
                    if (flip)
                    {
                        triangles.Add(a); triangles.Add(c); triangles.Add(b);
                        triangles.Add(b); triangles.Add(c); triangles.Add(d);
                    }
                    else
                    {
                        triangles.Add(a); triangles.Add(b); triangles.Add(c);
                        triangles.Add(b); triangles.Add(d); triangles.Add(c);
                    }
                }
            }
            SmoothNormals(start, triStart);
        }

        public void AddFan(Vector3[] ring, Vector3 center, bool flip)
        {
            int start = vertices.Count;
            Vector3 n = Vector3.zero;
            for (int i = 0; i < ring.Length; i++)
            {
                n += Vector3.Cross(ring[i] - center, ring[(i + 1) % ring.Length] - center);
            }
            n = (flip ? -n : n).normalized;
            vertices.Add(center);
            normals.Add(n);
            uvs.Add(Vector2.zero);
            foreach (var p in ring)
            {
                vertices.Add(p);
                normals.Add(n);
                uvs.Add(new Vector2(p.x - center.x, p.y - center.y));
            }
            for (int i = 0; i < ring.Length; i++)
            {
                int a = start + 1 + i;
                int b = start + 1 + (i + 1) % ring.Length;
                triangles.Add(start);
                triangles.Add(flip ? b : a);
                triangles.Add(flip ? a : b);
            }
        }

        public void AddTriangles(IList<Vector3> verts, IList<Vector3> norms, IList<int> tris)
        {
            int start = vertices.Count;
            for (int i = 0; i < verts.Count; i++)
            {
                vertices.Add(verts[i]);
                normals.Add(norms[i]);
                uvs.Add(new Vector2(verts[i].x + verts[i].z, verts[i].y));
            }
            foreach (int t in tris) triangles.Add(start + t);
        }

        private void SmoothNormals(int vertexStart, int triStart)
        {
            for (int t = triStart; t < triangles.Count; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                Vector3 n = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                normals[a] += n;
                normals[b] += n;
                normals[c] += n;
            }
            for (int i = vertexStart; i < normals.Count; i++)
            {
                normals[i] = normals[i].sqrMagnitude > 1e-12f ? normals[i].normalized : Vector3.up;
            }
        }

        public void Append(MeshKit other, Matrix4x4 matrix)
        {
            int start = vertices.Count;
            for (int i = 0; i < other.vertices.Count; i++)
            {
                vertices.Add(matrix.MultiplyPoint3x4(other.vertices[i]));
                normals.Add(matrix.MultiplyVector(other.normals[i]).normalized);
                uvs.Add(other.uvs[i]);
            }
            foreach (int t in other.triangles) triangles.Add(start + t);
        }

        public static Mesh Combine(string name, params MeshKit[] kits)
        {
            var parts = new CombineInstance[kits.Length];
            for (int i = 0; i < kits.Length; i++)
            {
                parts[i] = new CombineInstance { mesh = kits[i].ToMesh(name + " " + i), transform = Matrix4x4.identity };
            }
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(parts, false, false);
            mesh.RecalculateBounds();
            foreach (var p in parts) Object.Destroy(p.mesh);
            mesh.UploadMeshData(false);
            return mesh;
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            mesh.UploadMeshData(false);
            return mesh;
        }
    }

    public sealed class MeshBatch
    {
        private readonly Dictionary<Material, MeshKit> kits = new Dictionary<Material, MeshKit>();
        private readonly List<Material> order = new List<Material>();

        public MeshKit this[Material material]
        {
            get
            {
                if (!kits.TryGetValue(material, out var kit))
                {
                    kit = new MeshKit();
                    kits[material] = kit;
                    order.Add(material);
                }
                return kit;
            }
        }

        public List<GameObject> Build(Transform parent, string name, ShadowCastingMode shadows = ShadowCastingMode.On)
        {
            var result = new List<GameObject>();
            foreach (var material in order)
            {
                var kit = kits[material];
                if (kit.IsEmpty) continue;
                var go = new GameObject(name + " " + material.name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = kit.ToMesh(go.name);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = shadows;
                go.isStatic = true;
                result.Add(go);
            }
            return result;
        }
    }
}
