using System.Collections.Generic;
using UnityEngine;

namespace GlukhoyMys.EditorTools
{
    // Accumulates axis-aligned boxes per material and emits one mesh (and mesh collider) per material.
    // UVs are world-projected in metres so textures line up across adjacent pieces.
    public class MeshBatch
    {
        class Bucket
        {
            public readonly List<Vector3> verts = new List<Vector3>();
            public readonly List<Vector3> normals = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<int> tris = new List<int>();
        }

        readonly Dictionary<Material, Bucket> buckets = new Dictionary<Material, Bucket>();

        Bucket For(Material m)
        {
            if (!buckets.TryGetValue(m, out var b)) buckets[m] = b = new Bucket();
            return b;
        }

        public void Box(Vector3 min, Vector3 max, Material mat)
        {
            if (max.x - min.x < 0.0005f || max.y - min.y < 0.0005f || max.z - min.z < 0.0005f) return;
            var b = For(mat);
            Vector3 a = min, c = max;
            // +X, -X
            Quad(b, new Vector3(c.x, a.y, a.z), new Vector3(c.x, c.y, a.z), new Vector3(c.x, c.y, c.z), new Vector3(c.x, a.y, c.z), Vector3.right);
            Quad(b, new Vector3(a.x, a.y, c.z), new Vector3(a.x, c.y, c.z), new Vector3(a.x, c.y, a.z), new Vector3(a.x, a.y, a.z), Vector3.left);
            // +Y, -Y
            Quad(b, new Vector3(a.x, c.y, a.z), new Vector3(a.x, c.y, c.z), new Vector3(c.x, c.y, c.z), new Vector3(c.x, c.y, a.z), Vector3.up);
            Quad(b, new Vector3(a.x, a.y, c.z), new Vector3(a.x, a.y, a.z), new Vector3(c.x, a.y, a.z), new Vector3(c.x, a.y, c.z), Vector3.down);
            // +Z, -Z
            Quad(b, new Vector3(c.x, a.y, c.z), new Vector3(c.x, c.y, c.z), new Vector3(a.x, c.y, c.z), new Vector3(a.x, a.y, c.z), Vector3.forward);
            Quad(b, new Vector3(a.x, a.y, a.z), new Vector3(a.x, c.y, a.z), new Vector3(c.x, c.y, a.z), new Vector3(c.x, a.y, a.z), Vector3.back);
        }

        public void BoxCS(Vector3 center, Vector3 size, Material mat) => Box(center - size * 0.5f, center + size * 0.5f, mat);

        static void Quad(Bucket b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n)
        {
            int i = b.verts.Count;
            b.verts.Add(p0); b.verts.Add(p1); b.verts.Add(p2); b.verts.Add(p3);
            for (int k = 0; k < 4; k++) b.normals.Add(n);
            b.uvs.Add(Project(p0, n)); b.uvs.Add(Project(p1, n)); b.uvs.Add(Project(p2, n)); b.uvs.Add(Project(p3, n));
            b.tris.Add(i); b.tris.Add(i + 1); b.tris.Add(i + 2);
            b.tris.Add(i); b.tris.Add(i + 2); b.tris.Add(i + 3);
        }

        static Vector2 Project(Vector3 p, Vector3 n)
        {
            if (Mathf.Abs(n.y) > 0.5f) return new Vector2(p.x, p.z);
            if (Mathf.Abs(n.x) > 0.5f) return new Vector2(p.z, p.y);
            return new Vector2(p.x, p.y);
        }

        public bool Empty => buckets.Count == 0;

        public GameObject Build(string name, Transform parent, int layer, bool collide, System.Func<Material, SurfaceKind> surfaceOf = null,
            bool castShadows = true)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.layer = layer;
            root.isStatic = true;
            foreach (var kv in buckets)
            {
                var b = kv.Value;
                var mesh = new Mesh { name = name + "_" + kv.Key.name };
                if (b.verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(b.verts);
                mesh.SetNormals(b.normals);
                mesh.SetUVs(0, b.uvs);
                mesh.SetTriangles(b.tris, 0);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                var go = new GameObject(kv.Key.name);
                go.transform.SetParent(root.transform, false);
                go.layer = layer;
                go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = kv.Key;
                r.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.TwoSided : UnityEngine.Rendering.ShadowCastingMode.Off;
                if (collide)
                {
                    go.AddComponent<MeshCollider>().sharedMesh = mesh;
                    if (surfaceOf != null) go.AddComponent<Surface>().kind = surfaceOf(kv.Key);
                }
            }
            return root;
        }
    }

    public static class Geo
    {
        // A box mesh in local space whose UVs are scaled to its size (metres), for rotated slabs.
        public static GameObject Slab(string name, Transform parent, Vector3 position, Quaternion rotation, Vector3 size, Material mat,
            int layer, bool collide, bool render = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.layer = layer;
            go.isStatic = true;
            if (render)
            {
                var mesh = new Mesh { name = name };
                Vector3 h = size * 0.5f;
                var v = new List<Vector3>();
                var n = new List<Vector3>();
                var uv = new List<Vector2>();
                var t = new List<int>();
                void Face(Vector3 normal, Vector3 right, Vector3 up, float w, float hgt, float depth)
                {
                    int i = v.Count;
                    Vector3 c = normal * depth;
                    v.Add(c - right * w - up * hgt); v.Add(c - right * w + up * hgt); v.Add(c + right * w + up * hgt); v.Add(c + right * w - up * hgt);
                    for (int k = 0; k < 4; k++) n.Add(normal);
                    uv.Add(new Vector2(-w, -hgt)); uv.Add(new Vector2(-w, hgt)); uv.Add(new Vector2(w, hgt)); uv.Add(new Vector2(w, -hgt));
                    // Winding must face along the normal.
                    if (Vector3.Dot(Vector3.Cross(up, right), normal) > 0f) { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
                    else { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
                }
                Face(Vector3.up, Vector3.right, Vector3.forward, h.x, h.z, h.y);
                Face(Vector3.down, Vector3.right, Vector3.forward, h.x, h.z, h.y);
                Face(Vector3.right, Vector3.forward, Vector3.up, h.z, h.y, h.x);
                Face(Vector3.left, Vector3.forward, Vector3.up, h.z, h.y, h.x);
                Face(Vector3.forward, Vector3.right, Vector3.up, h.x, h.y, h.z);
                Face(Vector3.back, Vector3.right, Vector3.up, h.x, h.y, h.z);
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            }
            if (collide) go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        // Triangular prism (gable end): triangle a-b-c in a vertical plane, extruded by thickness along the plane normal.
        public static GameObject Gable(string name, Transform parent, Vector3 a, Vector3 b, Vector3 apex, float thickness, Material mat, int layer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = layer;
            go.isStatic = true;
            Vector3 normal = Vector3.Cross(b - a, apex - a).normalized;
            Vector3 off = normal * (thickness * 0.5f);
            var mesh = new Mesh { name = name };
            var v = new List<Vector3> { a + off, b + off, apex + off, a - off, b - off, apex - off };
            var uv = new List<Vector2>();
            foreach (var p in v) uv.Add(Mathf.Abs(normal.x) > 0.5f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y));
            var t = new List<int> { 0, 1, 2, 3, 5, 4 };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        // Blender (x, y, z) to Unity local space for FBX exported with -Z forward / Y up.
        public static Vector3 B2U(float x, float y, float z) => new Vector3(-x, z, -y);

        public static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                var f = FindDeep(c, name);
                if (f != null) return f;
            }
            return null;
        }

        public static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }
    }
}
