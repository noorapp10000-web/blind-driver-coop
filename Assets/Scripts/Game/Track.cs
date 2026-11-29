using System.Collections.Generic;
using UnityEngine;

namespace BlindDriver.Game
{
    // Runtime track: centerline projection, off-road / obstacle tests, and visuals.
    public class Track
    {
        public readonly TrackData data;
        Vector3[] c;          // smoothed centerline (3D)
        float[] cum;          // cumulative station per point
        public float Length { get; private set; }

        public Track(TrackData d)
        {
            data = d;
            c = Smooth(d.pts, 6);
            cum = new float[c.Length];
            for (int i = 1; i < c.Length; i++) cum[i] = cum[i - 1] + Vector3.Distance(c[i - 1], c[i]);
            Length = cum[cum.Length - 1];
        }

        static Vector3[] Smooth(Vector2[] pts, int subdiv)
        {
            var p = new List<Vector3>();
            foreach (var q in pts) p.Add(new Vector3(q.x, 0, q.y));
            var outp = new List<Vector3>();
            for (int i = 0; i < p.Count - 1; i++)
            {
                Vector3 p0 = p[Mathf.Max(0, i - 1)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(p.Count - 1, i + 2)];
                for (int j = 0; j < subdiv; j++)
                {
                    float t = j / (float)subdiv, t2 = t * t, t3 = t2 * t;
                    outp.Add(0.5f * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3));
                }
            }
            outp.Add(p[p.Count - 1]);
            return outp.ToArray();
        }

        // Project world pos to nearest centerline point: station s, lateral offset (+ right of travel)
        public void Project(Vector3 pos, out float s, out float lat)
        {
            float best = float.MaxValue; int bi = 0;
            for (int i = 0; i < c.Length; i++)
            {
                float d = (c[i] - pos).sqrMagnitude;
                if (d < best) { best = d; bi = i; }
            }
            s = cum[bi];
            Vector3 tan = TangentAt(bi);
            Vector3 rel = pos - c[bi];
            Vector3 right = new Vector3(tan.z, 0, -tan.x);
            lat = Vector3.Dot(rel, right);
        }

        public Vector3 TangentAt(int i)
        {
            int a = Mathf.Max(0, i - 1), b = Mathf.Min(c.Length - 1, i + 1);
            return (c[b] - c[a]).normalized;
        }

        public bool IsOffRoad(Vector3 pos)
        {
            Project(pos, out _, out float lat);
            return Mathf.Abs(lat) > data.width * 0.5f;
        }

        public int HitObstacle(Vector3 pos, float carR = 1.1f)
        {
            for (int i = 0; i < data.obstacles.Length; i++)
            {
                var o = data.obstacles[i];
                float dx = pos.x - o.x, dz = pos.z - o.y;
                if (dx * dx + dz * dz < (carR + 0.8f) * (carR + 0.8f)) return i;
            }
            return -1;
        }

        public Vector3 StartPos { get { return c[0] + Vector3.up * 0.1f; } }
        public float StartHeading
        {
            get { var t = TangentAt(0); return Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg; }
        }

        // Checkpoint stations from waypoint indices (map original idx -> smoothed cum)
        public float CheckpointS(int wpIdx)
        {
            int si = Mathf.Min(wpIdx * 6, c.Length - 1);
            return cum[si];
        }
        public int CheckpointCount { get { return data.checkpointIdx.Length; } }


        // dashed center line + solid edge lines, one combined mesh
        void BuildLines(Transform parent, float hw)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            System.Action<int, int, float, float> strip = (a, b, off, wd) =>
            {
                for (int i = a; i < b; i++)
                {
                    Vector3 tan = TangentAt(i), right = new Vector3(tan.z, 0, -tan.x);
                    Vector3 tan2 = TangentAt(i + 1), right2 = new Vector3(tan2.z, 0, -tan2.x);
                    int k = v.Count;
                    v.Add(c[i] + right * (off - wd) + Vector3.up * 0.045f); v.Add(c[i] + right * (off + wd) + Vector3.up * 0.045f);
                    v.Add(c[i + 1] + right2 * (off - wd) + Vector3.up * 0.045f); v.Add(c[i + 1] + right2 * (off + wd) + Vector3.up * 0.045f);
                    t.Add(k); t.Add(k + 2); t.Add(k + 1); t.Add(k + 1); t.Add(k + 2); t.Add(k + 3);
                }
            };
            for (int i = 0; i + 1 < c.Length; i += 6) strip(i, Mathf.Min(i + 3, c.Length - 1), 0f, 0.09f);   // dashes
            strip(0, c.Length - 1, -hw + 0.25f, 0.07f);
            strip(0, c.Length - 1, hw - 0.25f, 0.07f);
            var m = new Mesh(); m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals();
            var go = new GameObject("Lines");
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mat = new Material(Shader.Find("BlindDriver/FlatLit")); mat.color = new Color(0.95f, 0.95f, 0.9f);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.transform.SetParent(parent, false);
        }

        // roadside scenery, batched into a few meshes (cheap on mid-range phones)
        void BuildProps(Transform parent, Theme th, float hw)
        {
            var rng = new System.Random(data.theme * 101 + 7);
            var lists = new Dictionary<int, List<CombineInstance>>();
            var mats = new List<Material>();
            System.Func<Color, int> matIdx = col =>
            {
                for (int i = 0; i < mats.Count; i++) if (mats[i].color == col) return i;
                var m = new Material(Shader.Find("BlindDriver/FlatLit")); m.color = col; mats.Add(m); return mats.Count - 1;
            };
            var prim = new Dictionary<PrimitiveType, Mesh>();
            System.Func<PrimitiveType, Mesh> pm = pt =>
            {
                if (!prim.ContainsKey(pt)) { var g = GameObject.CreatePrimitive(pt); prim[pt] = g.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(g); }
                return prim[pt];
            };
            System.Action<PrimitiveType, Vector3, Vector3, Quaternion, Color> add = (pt, pos, scl, rot, col) =>
            {
                int k = matIdx(col);
                if (!lists.ContainsKey(k)) lists[k] = new List<CombineInstance>();
                lists[k].Add(new CombineInstance { mesh = pm(pt), transform = Matrix4x4.TRS(pos, rot, scl) });
            };
            Color trunk = new Color(0.32f, 0.22f, 0.13f);
            for (int i = 4; i < c.Length - 1; i += 4)
            {
                Vector3 tan = TangentAt(i), right = new Vector3(tan.z, 0, -tan.x);
                for (int side = -1; side <= 1; side += 2)
                {
                    if (rng.NextDouble() < 0.25) continue;
                    float dist = hw + 3f + (float)rng.NextDouble() * 22f;
                    Vector3 p = c[i] + right * side * dist + tan * ((float)rng.NextDouble() * 4f - 2f);
                    float rs = 0.8f + (float)rng.NextDouble() * 0.8f;
                    var rot = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
                    switch (th.props)
                    {
                        case 0: case 5:
                        {
                            float h = 6f + (float)rng.NextDouble() * (th.props == 0 ? 20f : 9f), w = 5f + (float)rng.NextDouble() * 5f;
                            Color bc = rng.NextDouble() < 0.5 ? th.propA : th.propB;
                            add(PrimitiveType.Cube, p + Vector3.up * h / 2f, new Vector3(w, h, w), rot, bc);
                            if (th.props == 5) add(PrimitiveType.Cube, p + Vector3.up * (h + 0.6f), new Vector3(w + 0.8f, 1.2f, w + 0.8f), rot, th.propB);
                            if (th.props == 0 && th.sky.r < 0.2f) add(PrimitiveType.Cube, p + Vector3.up * h * 0.6f + new Vector3(0, 0, 0), new Vector3(w + 0.1f, 1.2f, w + 0.1f), rot, th.propB);
                            break;
                        }
                        case 1:
                        {
                            float h = 4f + (float)rng.NextDouble() * 3f;
                            add(PrimitiveType.Cylinder, p + Vector3.up * h / 2f, new Vector3(0.35f, h / 2f, 0.35f), rot, th.propB);
                            add(PrimitiveType.Sphere, p + Vector3.up * (h + 0.3f), new Vector3(3.2f, 1.2f, 3.2f), rot, th.propA);
                            break;
                        }
                        case 2:
                        {
                            float h = 5f + (float)rng.NextDouble() * 5f;
                            add(PrimitiveType.Cylinder, p + Vector3.up * 0.8f, new Vector3(0.4f, 0.8f, 0.4f), rot, trunk);
                            for (int l = 0; l < 3; l++)
                            {
                                float lw = (3.6f - l * 0.9f) * rs;
                                add(PrimitiveType.Sphere, p + Vector3.up * (1.8f + l * h * 0.22f), new Vector3(lw, h * 0.34f, lw), rot, l == 2 && th.snow ? th.propB : th.propA);
                            }
                            break;
                        }
                        case 3:
                        {
                            float h = 3.5f + (float)rng.NextDouble() * 2f;
                            add(PrimitiveType.Cylinder, p + Vector3.up * h / 2f, new Vector3(0.5f, h / 2f, 0.5f), rot, trunk);
                            add(PrimitiveType.Sphere, p + Vector3.up * (h + 1.5f), new Vector3(4.5f * rs, 4f * rs, 4.5f * rs), rot, th.propA);
                            break;
                        }
                        default:
                        {
                            float s2 = (1.5f + (float)rng.NextDouble() * 3.5f) * rs;
                            add(PrimitiveType.Sphere, p + Vector3.up * s2 * 0.3f, new Vector3(s2 * 1.6f, s2, s2 * 1.3f), rot, rng.NextDouble() < 0.7 ? th.propA : th.propB);
                            break;
                        }
                    }
                }
                // lamp posts near the road for city-like chapters
                if ((th.props == 0 || th.props == 5) && i % 8 == 0)
                {
                    Vector3 lp = c[i] + right * (hw + 1.2f);
                    add(PrimitiveType.Cylinder, lp + Vector3.up * 3f, new Vector3(0.12f, 3f, 0.12f), Quaternion.identity, new Color(0.2f, 0.2f, 0.22f));
                    add(PrimitiveType.Sphere, lp + Vector3.up * 6.1f, new Vector3(0.5f, 0.3f, 0.5f), Quaternion.identity, new Color(1f, 0.95f, 0.7f));
                }
            }
            foreach (var kv in lists)
            {
                var m = new Mesh(); m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.CombineMeshes(kv.Value.ToArray(), true, true);
                var go = new GameObject("Props" + kv.Key);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                go.AddComponent<MeshRenderer>().sharedMaterial = mats[kv.Key];
                go.transform.SetParent(parent, false);
            }
        }

        // ---------- visuals ----------
        public GameObject BuildVisual(Material roadMat, Material groundMat, Material obMat, Material cpMat)
        {
            var root = new GameObject("Track");

            var th = Theme.Get(data.theme);
            float minX = 1e9f, maxX = -1e9f, minZ = 1e9f, maxZ = -1e9f;
            foreach (var q in c) { minX = Mathf.Min(minX, q.x); maxX = Mathf.Max(maxX, q.x); minZ = Mathf.Min(minZ, q.z); maxZ = Mathf.Max(maxZ, q.z); }
            float gx = (minX + maxX) / 2f, gz = (minZ + maxZ) / 2f;
            float gsize = Mathf.Max(maxX - minX, maxZ - minZ) + 700f;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Object.Destroy(ground.GetComponent<Collider>());
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(gsize / 10f, 1, gsize / 10f);
            ground.transform.position = new Vector3(gx, -0.05f, gz);
            groundMat.mainTextureScale = new Vector2(gsize / 12f, gsize / 12f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;
            ground.transform.SetParent(root.transform, true);

            // road ribbon mesh
            var mesh = new Mesh();
            var verts = new List<Vector3>(); var tris = new List<int>(); var uvs = new List<Vector2>();
            float hw = data.width * 0.5f;
            for (int i = 0; i < c.Length; i++)
            {
                Vector3 tan = TangentAt(i);
                Vector3 right = new Vector3(tan.z, 0, -tan.x);
                verts.Add(c[i] - right * hw + Vector3.up * 0.02f);
                verts.Add(c[i] + right * hw + Vector3.up * 0.02f);
                uvs.Add(new Vector2(0, cum[i] / 5f)); uvs.Add(new Vector2(1, cum[i] / 5f));
                if (i > 0)
                {
                    int k = i * 2;
                    tris.Add(k - 2); tris.Add(k); tris.Add(k - 1);
                    tris.Add(k - 1); tris.Add(k); tris.Add(k + 1);
                }
            }
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.SetUVs(0, uvs); mesh.RecalculateNormals();
            var road = new GameObject("Road");
            var mf = road.AddComponent<MeshFilter>(); mf.sharedMesh = mesh;
            var mr = road.AddComponent<MeshRenderer>(); mr.sharedMaterial = roadMat;
            road.transform.SetParent(root.transform, false);

            BuildLines(root.transform, hw);
            BuildProps(root.transform, th, hw);

            // obstacles: red-white drums
            foreach (var o in data.obstacles)
            {
                var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.Destroy(cyl.GetComponent<Collider>());
                cyl.transform.position = new Vector3(o.x, 0.6f, o.y);
                cyl.transform.localScale = new Vector3(1.6f, 0.6f, 1.6f);
                cyl.GetComponent<Renderer>().sharedMaterial = obMat;
                cyl.transform.SetParent(root.transform, true);
            }

            // checkpoints: arches across road
            foreach (var idx in data.checkpointIdx)
            {
                int si = Mathf.Min(idx * 6, c.Length - 1);
                Vector3 tan = TangentAt(si);
                Vector3 right = new Vector3(tan.z, 0, -tan.x);
                var gate = new GameObject("Checkpoint");
                foreach (int side in new[]{ -1, 1 })
                {
                    var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(post.GetComponent<Collider>());
                    post.transform.position = c[si] + right * side * (hw + 0.4f) + Vector3.up * 1.75f;
                    post.transform.localScale = new Vector3(0.35f, 3.5f, 0.35f);
                    post.GetComponent<Renderer>().sharedMaterial = cpMat;
                    post.transform.SetParent(gate.transform, true);
                }
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(bar.GetComponent<Collider>());
                bar.transform.position = c[si] + Vector3.up * 3.6f;
                bar.transform.localScale = new Vector3(0.3f, 0.3f, (hw + 0.6f) * 2f);
                bar.transform.rotation = Quaternion.LookRotation(tan);
                bar.GetComponent<Renderer>().sharedMaterial = cpMat;
                bar.transform.SetParent(gate.transform, true);
                gate.transform.SetParent(root.transform, true);
            }
            return root;
        }
    }
}
