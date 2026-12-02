using System.Collections.Generic;
using UnityEngine;

namespace BlindDriver.Game
{
    // Obstacle and mover models, built from primitives. Static ones are batched per colour.
    public class Batch
    {
        readonly Dictionary<Color, List<CombineInstance>> lists = new Dictionary<Color, List<CombineInstance>>();
        static readonly Dictionary<PrimitiveType, Mesh> prim = new Dictionary<PrimitiveType, Mesh>();
        static Mesh Pm(PrimitiveType pt)
        {
            if (!prim.ContainsKey(pt) || prim[pt] == null) { if (pt == PrimitiveType.Sphere) { prim[pt] = Props.LowSphere(); return prim[pt]; } var g = GameObject.CreatePrimitive(pt); prim[pt] = g.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(g); }
            return prim[pt];
        }
        public void Add(PrimitiveType pt, Vector3 pos, Vector3 scale, Quaternion rot, Color col)
        {
            if (!lists.ContainsKey(col)) lists[col] = new List<CombineInstance>();
            lists[col].Add(new CombineInstance { mesh = Pm(pt), transform = Matrix4x4.TRS(pos, rot, scale) });
        }
        readonly Dictionary<Material, List<CombineInstance>> mlists = new Dictionary<Material, List<CombineInstance>>();
        public bool AddModel(string nm, Vector3 pos, float yaw, float scl)
        {
            var parts = Props.PropParts(nm);
            if (parts == null || parts.Length == 0) return false;
            foreach (var pt in parts)
            {
                if (!mlists.ContainsKey(pt.mat)) mlists[pt.mat] = new List<CombineInstance>();
                mlists[pt.mat].Add(new CombineInstance { mesh = pt.mesh, transform = Matrix4x4.TRS(pos, Quaternion.Euler(0, yaw, 0), Vector3.one * scl) });
            }
            return true;
        }
        public void Build(Transform parent, string name)
        {
            int k = 0;
            foreach (var kv in mlists)
            {
                var m = new Mesh(); m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.CombineMeshes(kv.Value.ToArray(), true, true);
                var go = new GameObject(name + "m" + k++);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                go.AddComponent<MeshRenderer>().sharedMaterial = kv.Key;
                go.transform.SetParent(parent, false);
            }
            k = 0;
            foreach (var kv in lists)
            {
                var m = new Mesh(); m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.CombineMeshes(kv.Value.ToArray(), true, true);
                var go = new GameObject(name + k++);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var mat = new Material(Shader.Find("BlindDriver/FlatLit")); mat.color = kv.Key;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                go.transform.SetParent(parent, false);
            }
        }
    }

    public static class Props
    {
        public const int Drum = 0, Cone = 1, Jersey = 2, Block = 3, Tires = 4, Crate = 5, Pothole = 6, Barrier = 7, Hay = 8, Rock = 9;
        public const int MCross = 0, MOncoming = 1, MAnimal = 2, MPed = 3, MGate = 4, MHammer = 5, MFan = 6, MCrusher = 7, MSpin = 8;
        public static bool Fixed(int k) { return k >= 4; }

        static Mesh lowSphere;
        public static Mesh LowSphere()
        {
            if (lowSphere != null) return lowSphere;
            int seg = 12, ring = 7;
            var v = new List<Vector3>(); var tr = new List<int>();
            for (int r = 0; r <= ring; r++)
            {
                float a = Mathf.PI * r / ring;
                for (int sgi = 0; sgi <= seg; sgi++)
                {
                    float b = 2f * Mathf.PI * sgi / seg;
                    v.Add(new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b)) * 0.5f);
                }
            }
            for (int r = 0; r < ring; r++)
                for (int sgi = 0; sgi < seg; sgi++)
                {
                    int i0 = r * (seg + 1) + sgi, i1 = i0 + 1, i2 = i0 + seg + 1, i3 = i2 + 1;
                    tr.Add(i0); tr.Add(i1); tr.Add(i2); tr.Add(i1); tr.Add(i3); tr.Add(i2);
                }
            var m = new Mesh(); m.SetVertices(v); m.SetTriangles(tr, 0);
            var nn = new List<Vector3>(); foreach (var q in v) nn.Add(q.normalized); m.SetNormals(nn);
            lowSphere = m; return m;
        }

        public static float Radius(int t)
        {
            switch (t)
            {
                case Cone: return 0.45f; case Jersey: return 1.0f; case Block: return 0.95f; case Tires: return 0.8f;
                case Crate: return 0.8f; case Pothole: return 0.85f; case Barrier: return 1.1f; case Hay: return 1.0f; case Rock: return 1.0f;
                default: return 0.8f;
            }
        }

        static readonly Color orange = new Color(1f, 0.45f, 0.05f), white = new Color(0.95f, 0.95f, 0.95f), red = new Color(0.85f, 0.1f, 0.08f),
            concrete = new Color(0.62f, 0.62f, 0.6f), black = new Color(0.06f, 0.06f, 0.07f), wood = new Color(0.55f, 0.36f, 0.18f),
            woodD = new Color(0.38f, 0.24f, 0.12f), hay = new Color(0.88f, 0.75f, 0.35f);

        public static void AddStatic(Batch b, int type, Vector3 p, float yaw, Color themeCol)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            System.Func<Vector3, Vector3> W = l => p + rot * l;
            switch (type)
            {
                case Drum:
                    b.Add(PrimitiveType.Cylinder, p + Vector3.up * 0.6f, new Vector3(1.2f, 0.6f, 1.2f), Quaternion.identity, themeCol);
                    b.Add(PrimitiveType.Cylinder, p + Vector3.up * 0.75f, new Vector3(1.24f, 0.08f, 1.24f), Quaternion.identity, white);
                    b.Add(PrimitiveType.Cylinder, p + Vector3.up * 1.22f, new Vector3(1.0f, 0.03f, 1.0f), Quaternion.identity, black);
                    break;
                case Cone:
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 o = W(new Vector3((i - 1) * 0.7f, 0, (i == 1 ? 0.25f : -0.1f)));
                        b.Add(PrimitiveType.Cube, o + Vector3.up * 0.03f, new Vector3(0.5f, 0.06f, 0.5f), rot, black);
                        b.Add(PrimitiveType.Cylinder, o + Vector3.up * 0.34f, new Vector3(0.12f, 0.3f, 0.12f), Quaternion.identity, orange);
                        b.Add(PrimitiveType.Cylinder, o + Vector3.up * 0.4f, new Vector3(0.2f, 0.05f, 0.2f), Quaternion.identity, white);
                        b.Add(PrimitiveType.Cylinder, o + Vector3.up * 0.2f, new Vector3(0.34f, 0.1f, 0.34f), Quaternion.identity, orange);
                    }
                    break;
                case Jersey:
                    b.Add(PrimitiveType.Cube, W(new Vector3(0, 0.2f, 0)), new Vector3(0.7f, 0.4f, 3.0f), rot, concrete);
                    b.Add(PrimitiveType.Cube, W(new Vector3(0, 0.6f, 0)), new Vector3(0.38f, 0.5f, 3.0f), rot, concrete);
                    b.Add(PrimitiveType.Cube, W(new Vector3(0, 0.55f, 0)), new Vector3(0.42f, 0.12f, 3.02f), rot, orange);
                    break;
                case Block:
                    b.Add(PrimitiveType.Cube, W(new Vector3(0, 0.6f, 0)), new Vector3(1.5f, 1.2f, 1.5f), rot, concrete);
                    b.Add(PrimitiveType.Cube, W(new Vector3(0, 1.0f, 0)), new Vector3(1.56f, 0.18f, 1.56f), rot, yellowStripe);
                    break;
                case Tires:
                    if (b.AddModel("tirestack", p + Vector3.up * 0.31f, yaw, 1.0f)) break; // real stacked tyres (Sketchfab CC-BY), origin is 0.31 below the base
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 o = W(new Vector3(i == 2 ? 0f : (i == 0 ? -0.35f : 0.35f), 0.2f + (i == 2 ? 0.4f : 0), 0));
                        b.Add(PrimitiveType.Cylinder, o, new Vector3(0.8f, 0.2f, 0.8f), Quaternion.identity, black);
                        b.Add(PrimitiveType.Cylinder, o + Vector3.up * 0.18f, new Vector3(0.45f, 0.03f, 0.45f), Quaternion.identity, new Color(0.25f, 0.25f, 0.27f));
                    }
                    break;
                case Crate:
                    if (b.AddModel("wooden_crate_01", p, yaw, 2.0f) && b.AddModel("wooden_crate_01", p + Vector3.up * 0.66f, yaw + 35f, 1.7f)) break;
                    b.Add(PrimitiveType.Cube, W(new Vector3(0, 0.55f, 0)), new Vector3(1.1f, 1.1f, 1.1f), rot, wood);
                    b.Add(PrimitiveType.Cube, W(new Vector3(0, 0.55f, 0)), new Vector3(1.14f, 0.12f, 1.14f), rot, woodD);
                    b.Add(PrimitiveType.Cube, W(new Vector3(0, 0.55f, 0)), new Vector3(0.12f, 1.14f, 1.14f), rot, woodD);
                    b.Add(PrimitiveType.Cube, W(new Vector3(0.7f, 0.3f, 0.5f)), new Vector3(0.7f, 0.6f, 0.7f), rot * Quaternion.Euler(0, 25, 0), wood);
                    break;
                case Pothole:
                    b.Add(PrimitiveType.Cylinder, p + Vector3.up * 0.03f, new Vector3(2.2f, 0.01f, 1.8f), rot, new Color(0.16f, 0.15f, 0.15f));
                    b.Add(PrimitiveType.Cylinder, p + Vector3.up * 0.04f, new Vector3(1.6f, 0.01f, 1.25f), rot, new Color(0.13f, 0.11f, 0.1f));
                    b.Add(PrimitiveType.Cylinder, p + Vector3.up * 0.05f, new Vector3(1.1f, 0.01f, 0.85f), rot, new Color(0.04f, 0.035f, 0.03f));
                    for (int k = 0; k < 7; k++)
                        b.Add(PrimitiveType.Cube, p + rot * (Quaternion.Euler(0, k * 51f, 0) * new Vector3(0, 0.06f, 1.15f)), new Vector3(0.07f, 0.01f, 0.75f), rot * Quaternion.Euler(0, k * 51f + 8f, 0), new Color(0.03f, 0.03f, 0.03f));
                    for (int k = 0; k < 6; k++)
                        b.Add(PrimitiveType.Sphere, p + rot * (Quaternion.Euler(0, k * 60f + 20f, 0) * new Vector3(0, 0.07f, 1.0f)), new Vector3(0.28f, 0.1f, 0.22f), rot, new Color(0.3f, 0.29f, 0.28f));
                    break;
                case Barrier:
                    b.Add(PrimitiveType.Cube, W(new Vector3(-0.9f, 0.45f, 0)), new Vector3(0.12f, 0.9f, 0.12f), rot, white);
                    b.Add(PrimitiveType.Cube, W(new Vector3(0.9f, 0.45f, 0)), new Vector3(0.12f, 0.9f, 0.12f), rot, white);
                    for (int i = 0; i < 6; i++)
                        b.Add(PrimitiveType.Cube, W(new Vector3(-0.75f + i * 0.3f, 0.95f, 0)), new Vector3(0.3f, 0.2f, 0.08f), rot, i % 2 == 0 ? red : white);
                    for (int i = 0; i < 6; i++)
                        b.Add(PrimitiveType.Cube, W(new Vector3(-0.75f + i * 0.3f, 0.62f, 0)), new Vector3(0.3f, 0.2f, 0.08f), rot, i % 2 == 0 ? white : red);
                    b.Add(PrimitiveType.Sphere, W(new Vector3(0, 1.2f, 0)), new Vector3(0.22f, 0.22f, 0.22f), rot, new Color(1f, 0.8f, 0.1f));
                    break;
                case Hay:
                    b.Add(PrimitiveType.Cylinder, p + Vector3.up * 0.55f, new Vector3(1.4f, 0.55f, 1.4f), rot * Quaternion.Euler(90, 0, 0), hay);
                    b.Add(PrimitiveType.Cylinder, p + Vector3.up * 0.55f, new Vector3(1.0f, 0.57f, 1.0f), rot * Quaternion.Euler(90, 0, 0), new Color(0.78f, 0.62f, 0.25f));
                    break;
                default: // Rock
                    b.Add(PrimitiveType.Sphere, p + Vector3.up * 0.5f, new Vector3(1.7f, 1.1f, 1.4f), rot, new Color(0.42f, 0.4f, 0.38f));
                    b.Add(PrimitiveType.Sphere, p + rot * new Vector3(0.6f, 0.3f, 0.4f), new Vector3(0.8f, 0.6f, 0.8f), rot, new Color(0.5f, 0.48f, 0.45f));
                    break;
            }
        }
        static Color Dim(Color c, float f) { return new Color(c.r * f, c.g * f, c.b * f, 1f); }
        static readonly Color yellowStripe = new Color(0.95f, 0.8f, 0.1f);

        // ---------- movers (own GameObjects, moved every frame) ----------
        static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
        static Material Mt(Color c)
        {
            if (!mats.TryGetValue(c, out var m) || m == null) { m = new Material(Shader.Find("BlindDriver/FlatLit")); m.color = c; mats[c] = m; }
            return m;
        }
        static GameObject Pr(Transform parent, PrimitiveType pt, Vector3 pos, Vector3 scale, Color c, Vector3 euler = default)
        {
            var g = GameObject.CreatePrimitive(pt);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localEulerAngles = euler;
            g.GetComponent<Renderer>().sharedMaterial = Mt(c);
            return g;
        }

        [System.Serializable] class TMat { public float[] col; public string tex; public string alpha; public int emis; }
        [System.Serializable] class TMeta { public TMat[] m; }
        static readonly Dictionary<string, KeyValuePair<Mesh, int>[]> tmeshes = new Dictionary<string, KeyValuePair<Mesh, int>[]>();
        static readonly Dictionary<string, Material[]> tmats = new Dictionary<string, Material[]>();


        // ---- real scanned/photo models (Poly Haven CC0, decimated offline) loaded as static mesh parts
        public class PropPart { public Mesh mesh; public Material mat; }
        static readonly Dictionary<string, PropPart[]> propCache = new Dictionary<string, PropPart[]>();
        public static PropPart[] PropParts(string nm)
        {
            PropPart[] res;
            if (propCache.TryGetValue(nm, out res)) return res;
            var list = new List<PropPart>();
            try
            {
                string dir = "Props/";
                var meta = JsonUtility.FromJson<TMeta>(Resources.Load<TextAsset>(dir + nm + "/mats").text);
                var mats = new Material[meta.m.Length];
                for (int i = 0; i < mats.Length; i++)
                {
                    var mm = meta.m[i];
                    var m = new Material(Shader.Find("BlindDriver/FlatLit")); if (nm == "stopsign") m.SetFloat("_Cull", 2f);
                    if (!string.IsNullOrEmpty(mm.tex)) m.mainTexture = Resources.Load<Texture2D>(dir + nm + "/" + mm.tex);
                    if (mm.alpha == "MASK") m.SetFloat("_Cut", 1f); // cutout fronds/leaves, no dark solid cards
                    if (mm.emis == 1) { m.SetFloat("_Emis", 1f); m.SetFloat("_TexEm", 1f); } // self-lit (neon signs at night)
                    m.color = new Color(mm.col[0], mm.col[1], mm.col[2], 1f); mats[i] = m;
                }
                using (var br = new System.IO.BinaryReader(new System.IO.MemoryStream(Resources.Load<TextAsset>(dir + nm + "/model").bytes)))
                {
                    int n = br.ReadInt32();
                    for (int i = 0; i < n; i++)
                    {
                        int nl = br.ReadInt32(); int mi = br.ReadInt32();
                        string pn = System.Text.Encoding.UTF8.GetString(br.ReadBytes(nl));
                        int vc = br.ReadInt32(); int ic = br.ReadInt32();
                        var v = new Vector3[vc]; var nr = new Vector3[vc]; var uv = new Vector2[vc]; var tr = new int[ic];
                        for (int k = 0; k < vc; k++) v[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                        for (int k = 0; k < vc; k++) nr[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                        for (int k = 0; k < vc; k++) { float uu = br.ReadSingle(), vv = br.ReadSingle(); uv[k] = new Vector2(uu, nm == "stopsign" ? 1f - vv : vv); }
                        for (int k = 0; k < ic; k++) tr[k] = (int)br.ReadUInt32();
                        var mesh = new Mesh(); mesh.name = pn;
                        if (vc > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                        mesh.vertices = v; mesh.normals = nr; mesh.uv = uv; mesh.triangles = tr; mesh.RecalculateBounds();
                        list.Add(new PropPart { mesh = mesh, mat = mats[Mathf.Clamp(mi, 0, mats.Length - 1)] });
                    }
                }
            }
            catch (System.Exception e) { Debug.Log("[BD-PROP] load failed " + nm + " " + e.Message); }
            res = list.ToArray(); propCache[nm] = res; return res;
        }

        public static GameObject MakeModelTraffic(string nm) { return MakeModelFolder("Cars/", nm); }

        public static GameObject MakeModelFolder(string dir, string nm)
        {
            string key = dir + nm;
            var root = new GameObject("TrafficModel");
            try
            {
                if (!tmats.ContainsKey(key))
                {
                    var meta = JsonUtility.FromJson<TMeta>(Resources.Load<TextAsset>(dir + nm + "/mats").text);
                    var mats = new Material[meta.m.Length];
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var mm = meta.m[i];
                        var m = new Material(Shader.Find("BlindDriver/FlatLit")); if (nm == "stopsign") m.SetFloat("_Cull", 2f);
                        Color col = new Color(mm.col[0], mm.col[1], mm.col[2], mm.col[3]);
                        if (!string.IsNullOrEmpty(mm.tex)) m.mainTexture = Resources.Load<Texture2D>(dir + nm + "/" + mm.tex);
                        if (mm.alpha == "BLEND" && col.a < 0.99f) { col.a = 0.22f; m.SetFloat("_ZW", 0f); m.renderQueue = 3000; }
                        if (mm.alpha == "MASK") { m.SetFloat("_Cut", 1f); col.a = 1f; }
                        m.color = col; mats[i] = m;
                    }
                    var list = new List<KeyValuePair<Mesh, int>>();
                    using (var br = new System.IO.BinaryReader(new System.IO.MemoryStream(Resources.Load<TextAsset>(dir + nm + "/model").bytes)))
                    {
                        int n = br.ReadInt32();
                        for (int i = 0; i < n; i++)
                        {
                            int nl = br.ReadInt32(); int mi = br.ReadInt32();
                            string pn = System.Text.Encoding.UTF8.GetString(br.ReadBytes(nl));
                            int vc = br.ReadInt32(); int ic = br.ReadInt32();
                            var v = new Vector3[vc]; var nr = new Vector3[vc]; var uv = new Vector2[vc]; var tr = new int[ic];
                            for (int k = 0; k < vc; k++) v[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                            for (int k = 0; k < vc; k++) nr[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                            for (int k = 0; k < vc; k++) { float uu = br.ReadSingle(), vv = br.ReadSingle(); uv[k] = new Vector2(uu, nm == "stopsign" ? 1f - vv : vv); }
                            for (int k = 0; k < ic; k++) tr[k] = (int)br.ReadUInt32();
                            string ln = pn.ToLower();
                            if (ln.Contains("numberplate") || ln.Contains("badges") || ln.Contains("steering")) continue;
                            var mesh = new Mesh(); mesh.name = pn;
                            if (vc > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                            mesh.vertices = v; mesh.normals = nr; mesh.uv = uv; mesh.triangles = tr; mesh.RecalculateBounds();
                            list.Add(new KeyValuePair<Mesh, int>(mesh, mi));
                        }
                    }
                    tmeshes[key] = list.ToArray(); tmats[key] = mats;
                }
                var ms = tmats[key];
                foreach (var kv in tmeshes[key])
                {
                    var go = new GameObject(kv.Key.name);
                    go.transform.SetParent(root.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = kv.Key;
                    go.AddComponent<MeshRenderer>().sharedMaterial = kv.Value >= 0 && kv.Value < ms.Length ? ms[kv.Value] : ms[0];
                }
            }
            catch (System.Exception) { Object.Destroy(root); return null; }
            return root;
        }

        public static GameObject MakeTrafficCar(Color body, bool truck)
        {
            var r = new GameObject("TrafficCar").transform;
            float L = truck ? 5.2f : 4.2f;
            Pr(r, PrimitiveType.Cube, new Vector3(0, 0.62f, 0), new Vector3(1.8f, 0.7f, L), body);
            if (!truck)
            {
                Pr(r, PrimitiveType.Cube, new Vector3(0, 1.17f, -0.2f), new Vector3(1.6f, 0.5f, 2.2f), Dim(body, 0.92f));
                Pr(r, PrimitiveType.Cube, new Vector3(0, 1.2f, -0.2f), new Vector3(1.63f, 0.36f, 2.0f), new Color(0.15f, 0.22f, 0.3f));
            }
            else
            {
                Pr(r, PrimitiveType.Cube, new Vector3(0, 1.4f, 0.9f), new Vector3(1.9f, 1.4f, 1.5f), Dim(body, 0.9f));
                Pr(r, PrimitiveType.Cube, new Vector3(0, 1.75f, -0.9f), new Vector3(2.0f, 1.9f, 3.1f), new Color(0.9f, 0.9f, 0.88f));
            }
            foreach (float sx in new[] { -0.92f, 0.92f })
                foreach (float sz in new[] { -L * 0.32f, L * 0.32f })
                    Pr(r, PrimitiveType.Cylinder, new Vector3(sx, 0.36f, sz), new Vector3(0.72f, 0.12f, 0.72f), new Color(0.05f, 0.05f, 0.06f), new Vector3(0, 0, 90));
            Pr(r, PrimitiveType.Cube, new Vector3(-0.6f, 0.7f, L / 2f), new Vector3(0.35f, 0.18f, 0.05f), new Color(1f, 0.95f, 0.7f));
            Pr(r, PrimitiveType.Cube, new Vector3(0.6f, 0.7f, L / 2f), new Vector3(0.35f, 0.18f, 0.05f), new Color(1f, 0.95f, 0.7f));
            Pr(r, PrimitiveType.Cube, new Vector3(-0.6f, 0.7f, -L / 2f), new Vector3(0.35f, 0.18f, 0.05f), new Color(0.9f, 0.1f, 0.1f));
            Pr(r, PrimitiveType.Cube, new Vector3(0.6f, 0.7f, -L / 2f), new Vector3(0.35f, 0.18f, 0.05f), new Color(0.9f, 0.1f, 0.1f));
            return r.gameObject;
        }

        // kind: 0 camel, 1 sheep, 2 cow
        static readonly string[] animalNames = { "camel", "sheep", "cow", "goat", "horse", "donkey" };
        public static GameObject MakeAnimal(int kind)
        {
            if (kind >= 0 && kind < animalNames.Length)
            {
                var mg = MakeModelFolder("Animals/", animalNames[kind]);
                if (mg != null) return mg;
            }
            if (kind > 2) kind = 1;
            var r = new GameObject("Animal").transform;
            Color dark = new Color(0.16f, 0.14f, 0.13f);
            if (kind == 1)
            {
                // fluffy sheep
                Color wool = new Color(0.96f, 0.95f, 0.9f);
                float[] ox = { 0f, 0.18f, -0.18f, 0f, 0.15f, -0.15f };
                float[] oy = { 0.75f, 0.72f, 0.72f, 0.95f, 0.9f, 0.9f };
                float[] oz = { 0f, 0.3f, 0.3f, -0.1f, -0.35f, -0.35f };
                for (int i = 0; i < 6; i++) Pr(r, PrimitiveType.Sphere, new Vector3(ox[i], oy[i], oz[i]), new Vector3(0.62f, 0.6f, 0.62f), wool);
                Pr(r, PrimitiveType.Sphere, new Vector3(0, 0.88f, 0.62f), new Vector3(0.3f, 0.32f, 0.38f), dark);
                Pr(r, PrimitiveType.Sphere, new Vector3(-0.17f, 0.95f, 0.55f), new Vector3(0.18f, 0.08f, 0.12f), dark);
                Pr(r, PrimitiveType.Sphere, new Vector3(0.17f, 0.95f, 0.55f), new Vector3(0.18f, 0.08f, 0.12f), dark);
                Pr(r, PrimitiveType.Sphere, new Vector3(-0.07f, 0.95f, 0.78f), new Vector3(0.06f, 0.06f, 0.04f), Color.white);
                Pr(r, PrimitiveType.Sphere, new Vector3(0.07f, 0.95f, 0.78f), new Vector3(0.06f, 0.06f, 0.04f), Color.white);
                foreach (float sx in new[] { -0.2f, 0.2f })
                    foreach (float sz in new[] { -0.3f, 0.3f })
                        Pr(r, PrimitiveType.Cylinder, new Vector3(sx, 0.22f, sz), new Vector3(0.1f, 0.24f, 0.1f), dark);
                return r.gameObject;
            }
            if (kind == 0)
            {
                Color fur = new Color(0.8f, 0.62f, 0.38f), furD = new Color(0.66f, 0.5f, 0.3f);
                Pr(r, PrimitiveType.Capsule, new Vector3(0, 1.45f, 0), new Vector3(0.85f, 0.95f, 0.85f), fur, new Vector3(90, 0, 0));
                Pr(r, PrimitiveType.Sphere, new Vector3(0, 2.05f, -0.15f), new Vector3(0.6f, 0.7f, 0.65f), fur);
                Limb(r, new Vector3(0, 1.55f, 0.7f), new Vector3(0, 2.2f, 1.2f), 0.45f, fur);
                Pr(r, PrimitiveType.Sphere, new Vector3(0, 2.28f, 1.33f), new Vector3(0.4f, 0.36f, 0.55f), fur);
                Pr(r, PrimitiveType.Sphere, new Vector3(0, 2.15f, 1.68f), new Vector3(0.3f, 0.26f, 0.32f), furD);
                Pr(r, PrimitiveType.Sphere, new Vector3(-0.19f, 2.38f, 1.45f), new Vector3(0.07f, 0.07f, 0.05f), dark);
                Pr(r, PrimitiveType.Sphere, new Vector3(0.19f, 2.38f, 1.45f), new Vector3(0.07f, 0.07f, 0.05f), dark);
                Pr(r, PrimitiveType.Sphere, new Vector3(-0.17f, 2.5f, 1.15f), new Vector3(0.1f, 0.18f, 0.08f), furD);
                Pr(r, PrimitiveType.Sphere, new Vector3(0.17f, 2.5f, 1.15f), new Vector3(0.1f, 0.18f, 0.08f), furD);
                Limb(r, new Vector3(0, 1.5f, -0.95f), new Vector3(0, 0.9f, -1.2f), 0.08f, furD);
                foreach (float sx in new[] { -0.32f, 0.32f })
                    foreach (float sz in new[] { -0.7f, 0.7f })
                    {
                        Limb(r, new Vector3(sx, 1.25f, sz), new Vector3(sx, 0.55f, sz), 0.2f, furD);
                        Limb(r, new Vector3(sx, 0.6f, sz), new Vector3(sx, 0.05f, sz), 0.13f, furD);
                    }
                return r.gameObject;
            }
            else
            {
                Color hide = new Color(0.97f, 0.97f, 0.95f), pink = new Color(0.95f, 0.7f, 0.7f);
                Pr(r, PrimitiveType.Capsule, new Vector3(0, 1.0f, 0), new Vector3(0.8f, 0.85f, 0.8f), hide, new Vector3(90, 0, 0));
                Pr(r, PrimitiveType.Sphere, new Vector3(0.28f, 1.12f, 0.2f), new Vector3(0.55f, 0.45f, 0.55f), dark);
                Pr(r, PrimitiveType.Sphere, new Vector3(-0.3f, 1.2f, -0.35f), new Vector3(0.5f, 0.45f, 0.45f), dark);
                Pr(r, PrimitiveType.Sphere, new Vector3(0.1f, 0.6f, -0.4f), new Vector3(0.3f, 0.2f, 0.3f), pink);
                Limb(r, new Vector3(0, 1.15f, 0.7f), new Vector3(0, 1.1f, 1.05f), 0.5f, hide);
                Pr(r, PrimitiveType.Sphere, new Vector3(0, 1.1f, 1.25f), new Vector3(0.45f, 0.45f, 0.55f), hide);
                Pr(r, PrimitiveType.Sphere, new Vector3(0, 0.98f, 1.52f), new Vector3(0.32f, 0.26f, 0.28f), pink);
                Pr(r, PrimitiveType.Sphere, new Vector3(-0.15f, 1.22f, 1.4f), new Vector3(0.07f, 0.07f, 0.05f), dark);
                Pr(r, PrimitiveType.Sphere, new Vector3(0.15f, 1.22f, 1.4f), new Vector3(0.07f, 0.07f, 0.05f), dark);
                Pr(r, PrimitiveType.Sphere, new Vector3(-0.3f, 1.25f, 1.15f), new Vector3(0.28f, 0.1f, 0.14f), dark);
                Pr(r, PrimitiveType.Sphere, new Vector3(0.3f, 1.25f, 1.15f), new Vector3(0.28f, 0.1f, 0.14f), dark);
                Limb(r, new Vector3(-0.17f, 1.38f, 1.08f), new Vector3(-0.27f, 1.55f, 1.05f), 0.07f, Color.white);
                Limb(r, new Vector3(0.17f, 1.38f, 1.08f), new Vector3(0.27f, 1.55f, 1.05f), 0.07f, Color.white);
                Limb(r, new Vector3(0, 1.3f, -0.8f), new Vector3(0, 0.7f, -0.95f), 0.07f, dark);
                foreach (float sx in new[] { -0.28f, 0.28f })
                    foreach (float sz in new[] { -0.55f, 0.55f })
                        Limb(r, new Vector3(sx, 0.75f, sz), new Vector3(sx, 0.05f, sz), 0.16f, hide);
                return r.gameObject;
            }
        }

        // cylinder between two local points
        static void Limb(Transform parent, Vector3 a, Vector3 b, float thick, Color c)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = (a + b) * 0.5f;
            g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
            g.transform.localScale = new Vector3(thick, (b - a).magnitude * 0.5f, thick);
            g.GetComponent<Renderer>().sharedMaterial = Mt(c);
        }

        public static GameObject MakePed(Color shirt)
        {
            var r = new GameObject("Pedestrian").transform;
            Pr(r, PrimitiveType.Capsule, new Vector3(0, 0.95f, 0), new Vector3(0.45f, 0.4f, 0.3f), shirt);
            Pr(r, PrimitiveType.Capsule, new Vector3(0, 0.4f, 0), new Vector3(0.3f, 0.4f, 0.25f), new Color(0.15f, 0.2f, 0.35f));
            Pr(r, PrimitiveType.Sphere, new Vector3(0, 1.5f, 0), new Vector3(0.28f, 0.3f, 0.28f), new Color(0.85f, 0.66f, 0.5f));
            Pr(r, PrimitiveType.Sphere, new Vector3(0, 1.58f, -0.03f), new Vector3(0.3f, 0.2f, 0.3f), new Color(0.1f, 0.07f, 0.05f));
            return r.gameObject;
        }

        // gate: root has children "Bar" (rotates) ; returns the root, bar through out
        public static GameObject MakeGate(float roadW, out Transform bar)
        {
            var r = new GameObject("Gate").transform;
            float h = roadW * 0.5f + 0.6f;
            Pr(r, PrimitiveType.Cube, new Vector3(-h, 0.9f, 0), new Vector3(0.3f, 1.8f, 0.3f), white);
            Pr(r, PrimitiveType.Cube, new Vector3(h, 0.9f, 0), new Vector3(0.3f, 1.8f, 0.3f), white);
            Pr(r, PrimitiveType.Sphere, new Vector3(-h, 1.9f, 0), new Vector3(0.45f, 0.45f, 0.45f), red);
            Pr(r, PrimitiveType.Sphere, new Vector3(h, 1.9f, 0), new Vector3(0.45f, 0.45f, 0.45f), red);
            var pivot = new GameObject("Bar").transform; pivot.SetParent(r, false); pivot.localPosition = new Vector3(-h, 1.3f, 0);
            float len = h * 2f;
            for (int i = 0; i < 8; i++)
                Pr(pivot, PrimitiveType.Cube, new Vector3((i + 0.5f) * len / 8f, 0, 0), new Vector3(len / 8f, 0.22f, 0.12f), i % 2 == 0 ? red : white);
            bar = pivot;
            return r.gameObject;
        }

        static readonly Color steel = new Color(0.5f, 0.54f, 0.6f), hazY = new Color(0.98f, 0.78f, 0.08f), hazK = new Color(0.1f, 0.1f, 0.12f);

        // swinging hammer: root at road centre, "Arm" pivots (rotate about local z)
        public static GameObject MakeHammer(float roadW, float L, out Transform arm)
        {
            var r = new GameObject("Hammer").transform;
            float h = roadW * 0.5f + 0.8f, H = L + 0.9f;
            Pr(r, PrimitiveType.Cube, new Vector3(-h, H * 0.5f, 0), new Vector3(0.6f, H + 0.6f, 0.6f), steel);
            Pr(r, PrimitiveType.Cube, new Vector3(h, H * 0.5f, 0), new Vector3(0.6f, H + 0.6f, 0.6f), steel);
            Pr(r, PrimitiveType.Cube, new Vector3(0, H + 0.2f, 0), new Vector3(h * 2f + 0.6f, 0.6f, 0.7f), hazY);
            for (int i = 0; i < 6; i++) Pr(r, PrimitiveType.Cube, new Vector3(-h + (i + 0.5f) * (h * 2f / 6f), H + 0.2f, -0.36f), new Vector3(h * 2f / 12f, 0.5f, 0.05f), hazK);
            var pivot = new GameObject("Arm").transform; pivot.SetParent(r, false); pivot.localPosition = new Vector3(0, H, 0);
            Pr(pivot, PrimitiveType.Cube, new Vector3(0, -L * 0.5f, 0), new Vector3(0.22f, L, 0.22f), steel);
            Pr(pivot, PrimitiveType.Cube, new Vector3(0, -L - 0.1f, 0), new Vector3(1.9f, 1.5f, 1.5f), red);
            Pr(pivot, PrimitiveType.Cube, new Vector3(0, -L - 0.1f, 0), new Vector3(2.0f, 0.3f, 1.6f), hazY);
            Pr(pivot, PrimitiveType.Cube, new Vector3(0, -L - 0.9f, 0), new Vector3(1.2f, 0.35f, 1.2f), black);
            arm = pivot;
            return r.gameObject;
        }

        // rotor with `blades` evenly spaced arms of length R. root at pivot, "Spin" rotates about Y
        public static GameObject MakeRotor(int blades, float R, float hubH, out Transform rotor)
        {
            var r = new GameObject("Rotor").transform;
            Pr(r, PrimitiveType.Cylinder, new Vector3(0, hubH * 0.5f, 0), new Vector3(0.7f, hubH * 0.5f, 0.7f), steel);
            var rot = new GameObject("Spin").transform; rot.SetParent(r, false); rot.localPosition = new Vector3(0, hubH, 0);
            Pr(rot, PrimitiveType.Cylinder, Vector3.zero, new Vector3(1.1f, 0.18f, 1.1f), hazY);
            int segs = 5;
            for (int b = 0; b < blades; b++)
            {
                var q = Quaternion.Euler(0, 360f * b / blades, 0);
                for (int i = 0; i < segs; i++)
                {
                    float u0 = (i + 0.5f) / segs * R;
                    var blade = Pr(rot, PrimitiveType.Cube, Vector3.zero, new Vector3(R / segs, 0.34f, 0.7f), i % 2 == 0 ? hazY : hazK);
                    blade.transform.localRotation = q; blade.transform.localPosition = q * new Vector3(u0, 0, 0);
                }
            }
            rotor = rot;
            return r.gameObject;
        }

        // crusher: block that drops across the road; "Block" moves vertically
        public static GameObject MakeCrusher(float roadW, out Transform block)
        {
            var r = new GameObject("Crusher").transform;
            float h = roadW * 0.5f + 0.6f;
            Pr(r, PrimitiveType.Cube, new Vector3(-h, 3f, 0), new Vector3(0.9f, 6f, 1.6f), steel);
            Pr(r, PrimitiveType.Cube, new Vector3(h, 3f, 0), new Vector3(0.9f, 6f, 1.6f), steel);
            Pr(r, PrimitiveType.Cube, new Vector3(0, 6.2f, 0), new Vector3(h * 2f + 0.9f, 0.7f, 1.8f), hazY);
            var b = new GameObject("Block").transform; b.SetParent(r, false); b.localPosition = new Vector3(0, 4.5f, 0);
            Pr(b, PrimitiveType.Cube, new Vector3(0, 0, 0), new Vector3(h * 2f - 0.6f, 1.5f, 1.3f), concrete);
            for (int i = 0; i < 8; i++) Pr(b, PrimitiveType.Cube, new Vector3(-h + 0.5f + (i + 0.5f) * ((h * 2f - 1f) / 8f), -0.85f, 0), new Vector3((h * 2f - 1f) / 16f, 0.3f, 1.0f), hazK);
            Pr(b, PrimitiveType.Cube, new Vector3(0, 0.8f, -0.67f), new Vector3(h * 2f - 0.6f, 0.4f, 0.05f), red);
            block = b;
            return r.gameObject;
        }
    }
}
