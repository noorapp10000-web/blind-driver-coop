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

        public int HitObstacle(Vector3 pos, float carR = 1.0f)
        {
            for (int i = 0; i < data.obstacles.Length; i++)
            {
                var o = data.obstacles[i];
                float dx = pos.x - o.x, dz = pos.z - o.y;
                float rr = carR + Props.Radius(ObstacleType(i));
                if (dx * dx + dz * dz < rr * rr) return i;
            }
            return -1;
        }
        public int ZoneAt(float s)
        {
            if (data.zones == null) return -1;
            for (int i = 0; i < data.zones.Length; i++) { float a = data.zones[i].f * Length; if (s >= a && s <= a + data.zones[i].len) return i; }
            return -1;
        }
        public float ZoneStart(int i) { return data.zones[i].f * Length; }

        void BuildZones(Transform parent)
        {
            if (data.zones == null) return;
            float hw = data.width * 0.5f;
            var shader = Shader.Find("BlindDriver/FlatLit");
            for (int zi = 0; zi < data.zones.Length; zi++)
            {
                var z = data.zones[zi];
                float s0 = z.f * Length, s1 = s0 + z.len;
                Color col = z.kind == 0 ? new Color(0.72f, 0.56f, 0.3f, 0.92f) : z.kind == 1 ? new Color(0.65f, 0.88f, 1f, 0.75f) : z.kind == 2 ? new Color(0.2f, 1f, 0.35f, 0.95f) : new Color(1f, 1f, 1f, 0.95f);
                var verts = new System.Collections.Generic.List<Vector3>(); var tris = new System.Collections.Generic.List<int>();
                float step = z.kind == 2 ? 1.5f : (z.kind == 3 ? 1.6f : 2f);
                for (float a = s0; a < s1 - 0.01f; a += step)
                {
                    if (z.kind == 2 && (int)((a - s0) / step) % 2 == 1) continue; // chevron stripes
                    float b = Mathf.Min(a + step, s1);
                    Vector3 ta, tb; Vector3 pa = AtStation(a, out ta); Vector3 pb = AtStation(b, out tb);
                    Vector3 ra = new Vector3(ta.z, 0, -ta.x), rb = new Vector3(tb.z, 0, -tb.x);
                    float w = hw * 0.97f;
                    int v0 = verts.Count;
                    float y = 0.05f + z.kind * 0.004f;
                    verts.Add(pa - ra * w + Vector3.up * y); verts.Add(pa + ra * w + Vector3.up * y); verts.Add(pb + rb * w + Vector3.up * y); verts.Add(pb - rb * w + Vector3.up * y);
                    tris.AddRange(new[] { v0, v0 + 1, v0 + 2, v0, v0 + 2, v0 + 3, v0, v0 + 2, v0 + 1, v0, v0 + 3, v0 + 2 });
                }
                var m = new Mesh(); m.SetVertices(verts); m.SetTriangles(tris, 0); var nrm = new System.Collections.Generic.List<Vector3>(); for (int ni = 0; ni < verts.Count; ni++) nrm.Add(Vector3.up); m.SetNormals(nrm);
                var go = new GameObject("Zone" + zi, typeof(MeshFilter), typeof(MeshRenderer));
                go.GetComponent<MeshFilter>().sharedMesh = m;
                var mat = new Material(shader); mat.color = col;
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.transform.SetParent(parent, false);
                if (z.kind == 3)
                {
                    Vector3 t0; Vector3 p0 = AtStation(s0, out t0);
                    Vector3 r0 = new Vector3(t0.z, 0, -t0.x);
                    foreach (int sd in new[] { -1, 1 })
                    {
                        var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(pole.GetComponent<Collider>());
                        pole.transform.position = p0 + r0 * sd * (hw + 0.7f) + Vector3.up * 1.2f; pole.transform.localScale = new Vector3(0.1f, 1.2f, 0.1f);
                        var pm = new Material(shader); pm.color = new Color(0.8f, 0.8f, 0.82f, 1f); pole.GetComponent<Renderer>().sharedMaterial = pm;
                        pole.transform.SetParent(parent, true);
                        var sign = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(sign.GetComponent<Collider>());
                        sign.transform.position = p0 + r0 * sd * (hw + 0.7f) + Vector3.up * 2.6f; sign.transform.localScale = new Vector3(0.95f, 0.04f, 0.95f);
                        sign.transform.rotation = Quaternion.LookRotation(-t0) * Quaternion.Euler(90, 0, 0);
                        var sm = new Material(shader); sm.color = new Color(0.85f, 0.08f, 0.08f, 1f); sign.GetComponent<Renderer>().sharedMaterial = sm;
                        sign.transform.SetParent(parent, true);
                        var band = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(band.GetComponent<Collider>());
                        band.transform.position = sign.transform.position + (-t0) * 0.03f; band.transform.rotation = Quaternion.LookRotation(t0); band.transform.localScale = new Vector3(0.75f, 0.16f, 0.03f);
                        var bm = new Material(shader); bm.color = Color.white; band.GetComponent<Renderer>().sharedMaterial = bm;
                        band.transform.SetParent(parent, true);
                    }
                }
            }
        }

        public int ObstacleType(int i) { return data.otype != null && i < data.otype.Length ? data.otype[i] : 0; }

        // ---------- moving hazards: position is a pure function of race time ----------
        public Vector3 AtStation(float s, out Vector3 tan)
        {
            s = Mathf.Clamp(s, 0f, Length);
            int lo = 0, hi = c.Length - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (cum[mid] <= s) lo = mid; else hi = mid; }
            tan = TangentAt(lo);
            float f = (s - cum[lo]) / Mathf.Max(0.001f, cum[hi] - cum[lo]);
            return Vector3.Lerp(c[lo], c[hi], f);
        }

        public bool CrusherDown(Mover m, float t) { return ((t * 0.17f + m.phase) % 1f) < 0.42f; }
        public float FanOff(Mover m) { return ((m.sub % 2) == 0 ? -1f : 1f) * data.width * 0.17f; }
        public float RotorR(Mover m) { return m.kind == Props.MSpin ? data.width * 0.5f + 0.4f : Mathf.Clamp(data.width * 0.3f, 1.4f, 2.1f); }
        public float RotorTheta(Mover m, float t) { return t * m.speed + m.phase * 6.2832f; }
        public const float HammerL = 4.2f;
        bool BladeHit(Vector3 pos, Vector3 pc, Vector3 tan, float theta, int n, float R, float thick)
        {
            Vector3 d = pos - pc; Vector3 right = new Vector3(tan.z, 0, -tan.x);
            float c = Vector3.Dot(d, right), a = Vector3.Dot(d, tan);
            if (c * c + a * a < 1.0f * 1.0f) return true;
            for (int k = 0; k < n; k++)
            {
                float ang = theta + 6.2832f * k / n; float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                float proj = c * ca + a * sa, dist = Mathf.Abs(a * ca - c * sa);
                if (proj > 0f && proj < R + 0.3f && dist < thick) return true;
            }
            return false;
        }

        public bool GateClosed(Mover m, float t) { return ((t * 0.1f + m.phase) % 1f) < 0.42f; }

        // world position + yaw of mover i at time t. active=false when it is not a collider right now.
        public Vector3 MoverPos(int i, float t, out float yaw, out bool solid)
        {
            Vector3 pr = RawMoverPos(i, t, out yaw, out solid);
            var mi = data.movers[i];
            if (Props.Fixed(mi.kind)) return pr;
            for (int j = 0; j < i; j++)
            {
                if (Props.Fixed(data.movers[j].kind)) continue;
                Vector3 pj = RawMoverPos(j, t, out _, out _);
                float dx = pj.x - pr.x, dz = pj.z - pr.z;
                if (dx * dx + dz * dz < 7.5f * 7.5f) { solid = false; return new Vector3(pr.x, -60f, pr.z); }
            }
            return pr;
        }

        Vector3 RawMoverPos(int i, float t, out float yaw, out bool solid)
        {
            var m = data.movers[i];
            float s0 = m.s * Length;
            solid = true;
            Vector3 tan;
            if (m.kind == Props.MOncoming)
            {
                float L = m.amp;
                float u = (t * m.speed + m.phase * 15f) % L;
                Vector3 p0 = AtStation(s0 + L - u, out tan);
                Vector3 right = new Vector3(tan.z, 0, -tan.x);
                yaw = Mathf.Atan2(-tan.x, -tan.z) * Mathf.Rad2Deg;
                return p0 - right * data.width * 0.24f;
            }
            Vector3 pc = AtStation(s0, out tan);
            Vector3 rt = new Vector3(tan.z, 0, -tan.x);
            if (m.kind == Props.MGate)
            {
                yaw = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg;
                solid = GateClosed(m, t);
                return pc;
            }
            if (m.kind == Props.MCrusher) { yaw = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg; solid = CrusherDown(m, t); return pc; }
            if (m.kind == Props.MSpin) { yaw = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg; return pc; }
            if (m.kind == Props.MFan) { yaw = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg; return pc + rt * FanOff(m); }
            float ph = t * m.speed + m.phase;
            float lat = m.amp * Mathf.Sin(ph);
            float vel = Mathf.Cos(ph) * (m.kind == Props.MCross ? 1f : 1f);
            Vector3 dir = rt * Mathf.Sign(vel == 0 ? 1 : vel);
            yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            return pc + rt * lat;
        }

        public int HitMover(Vector3 pos, float t, float carR = 1.0f)
        {
            if (data.movers == null) return -1;
            for (int i = 0; i < data.movers.Length; i++)
            {
                var m = data.movers[i];
                MoverPos(i, t, out _, out bool solid);
                if (!solid) continue;
                Vector3 p = MoverPos(i, t, out _, out _);
                float r = m.kind == Props.MHammer ? 1.2f : m.kind == Props.MOncoming || m.kind == Props.MCross ? 1.3f : (m.kind == Props.MPed ? 0.55f : (m.kind == Props.MGate ? 0.6f : 0.9f));
                if (m.kind == Props.MGate || m.kind == Props.MCrusher)
                {
                    Vector3 tan; AtStation(m.s * Length, out tan);
                    Vector3 d = pos - p;
                    float along = Vector3.Dot(d, tan), across = Mathf.Abs(Vector3.Dot(d, new Vector3(tan.z, 0, -tan.x)));
                    if (Mathf.Abs(along) < (m.kind == Props.MCrusher ? 1.5f : 0.9f) && across < data.width * 0.5f + 0.5f) return i;
                    continue;
                }
                if (m.kind == Props.MSpin || m.kind == Props.MFan)
                {
                    Vector3 tan; AtStation(m.s * Length, out tan);
                    bool spin = m.kind == Props.MSpin;
                    if (BladeHit(pos, p, tan, RotorTheta(m, t), spin ? 2 : 3, RotorR(m), 0.35f + carR * 0.6f)) return i;
                    continue;
                }
                float dx = pos.x - p.x, dz = pos.z - p.z;
                if (dx * dx + dz * dz < (carR + r) * (carR + r)) return i;
            }
            return -1;
        }

        GameObject[] moverGo; Transform[] gateBar;
        public void UpdateMovers(float t)
        {
            if (moverGo == null) return;
            for (int i = 0; i < moverGo.Length; i++)
            {
                if (moverGo[i] == null) continue;
                Vector3 p = MoverPos(i, t, out float yaw, out bool solid);
                moverGo[i].transform.position = p;
                moverGo[i].transform.rotation = Quaternion.Euler(0, yaw, 0);
                var m = data.movers[i];
                if (m.kind >= Props.MHammer && gateBar[i] != null)
                {
                    Vector3 htan; Vector3 pc0 = AtStation(m.s * Length, out htan);
                    if (m.kind == Props.MHammer)
                    {
                        Vector3 hr = new Vector3(htan.z, 0, -htan.x);
                        float lat = Vector3.Dot(p - pc0, hr);
                        moverGo[i].transform.position = pc0; moverGo[i].transform.rotation = Quaternion.Euler(0, Mathf.Atan2(htan.x, htan.z) * Mathf.Rad2Deg, 0);
                        gateBar[i].localRotation = Quaternion.Euler(0, 0, Mathf.Asin(Mathf.Clamp(lat / HammerL, -1f, 1f)) * Mathf.Rad2Deg);
                    }
                    else if (m.kind == Props.MCrusher)
                    {
                        var lp = gateBar[i].localPosition; lp.y = Mathf.Lerp(lp.y, solid ? 0.95f : 4.6f, solid ? 0.35f : 0.12f); gateBar[i].localPosition = lp;
                    }
                    else gateBar[i].localRotation = Quaternion.Euler(0, -RotorTheta(m, t) * Mathf.Rad2Deg, 0);
                    continue;
                }
                if (m.kind == Props.MGate && gateBar[i] != null)
                    gateBar[i].localRotation = Quaternion.Lerp(gateBar[i].localRotation, Quaternion.Euler(0, 0, solid ? 0f : 80f), 0.15f);
                else if (m.kind == Props.MAnimal || m.kind == Props.MPed)
                    moverGo[i].transform.position = p + Vector3.up * Mathf.Abs(Mathf.Sin(t * 6f + m.phase)) * 0.08f;
                if (m.kind != Props.MGate && Camera.main != null) { Vector3 cp = Camera.main.transform.position; Vector3 mp = moverGo[i].transform.position; float cdx = cp.x - mp.x, cdz = cp.z - mp.z; if (cdx * cdx + cdz * cdz < 4.5f * 4.5f && Mathf.Abs(cp.y - mp.y) < 4f) moverGo[i].transform.position = new Vector3(mp.x, -60f, mp.z); }
            }
        }

        void BuildMovers(Transform parent, Theme th)
        {
            if (data.movers == null) { moverGo = null; return; }
            moverGo = new GameObject[data.movers.Length]; gateBar = new Transform[data.movers.Length];
            Color[] carCols = { new Color(0.85f, 0.15f, 0.12f), new Color(0.15f, 0.35f, 0.8f), new Color(0.9f, 0.85f, 0.2f), new Color(0.2f, 0.65f, 0.35f), new Color(0.85f, 0.85f, 0.88f) };
            for (int i = 0; i < moverGo.Length; i++)
            {
                var m = data.movers[i];
                GameObject g;
                switch (m.kind)
                {
                    case Props.MCross: case Props.MOncoming: { string[] tn = { "taxi", "pickup", "van", "miata", "cop" }; g = Props.MakeModelTraffic(tn[(m.sub + i) % tn.Length]); if (g == null) g = Props.MakeTrafficCar(carCols[(m.sub + i) % carCols.Length], m.sub == 2); break; }
                    case Props.MAnimal: { bool desert = data.theme == 1 || data.theme == 7; int[] pool = desert ? new[] { 0, 0, 3, 0 } : new[] { 1, 2, 3, 4, 1, 2 }; g = Props.MakeAnimal(pool[(m.sub + i) % pool.Length]); break; }
                    case Props.MPed: g = Props.MakePed(carCols[(m.sub + i) % carCols.Length]); break;
                    case Props.MHammer: g = Props.MakeHammer(data.width, HammerL, out gateBar[i]); break;
                    case Props.MCrusher: g = Props.MakeCrusher(data.width, out gateBar[i]); break;
                    case Props.MSpin: g = Props.MakeRotor(2, RotorR(m), 0.9f, out gateBar[i]); break;
                    case Props.MFan: g = Props.MakeRotor(3, RotorR(m), 1.0f, out gateBar[i]); break;
                    default: g = Props.MakeGate(data.width, out gateBar[i]); break;
                }
                g.transform.SetParent(parent, false);
                moverGo[i] = g;
            }
            UpdateMovers(0f);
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
                for (int i = 0; i < mats.Count; i++) if (mats[i].mainTexture == null && mats[i].color == col) return i;
                var m = new Material(Shader.Find("BlindDriver/FlatLit")); m.color = col; mats.Add(m); return mats.Count - 1;
            };
            int curChunk = 0;
            var winIdx = new HashSet<int>();
            Texture2D winTex = null;
            System.Func<Color, int> matW = col =>
            {
                for (int i = 0; i < mats.Count; i++) if (winIdx.Contains(i) && mats[i].color == col) return i;
                if (winTex == null)
                {
                    int tw = 64, th2 = 128;
                    winTex = new Texture2D(tw, th2, TextureFormat.RGBA32, true);
                    var px = new Color[tw * th2];
                    for (int y = 0; y < th2; y++)
                        for (int x = 0; x < tw; x++)
                        {
                            int cx = x % 16, cy = y % 16;
                            bool win = cx >= 3 && cx < 13 && cy >= 4 && cy < 13;
                            Color cc = Color.white;
                            if (win)
                            {
                                bool lit = ((x / 16) * 7 + (y / 16) * 13) % 5 == 0;
                                cc = lit ? new Color(1f, 0.92f, 0.55f) : new Color(0.22f, 0.3f, 0.4f);
                            }
                            else if (cy < 2) cc = new Color(0.8f, 0.8f, 0.8f);
                            px[y * tw + x] = cc;
                        }
                    winTex.SetPixels(px); winTex.wrapMode = TextureWrapMode.Repeat; winTex.Apply();
                }
                var m = new Material(Shader.Find("BlindDriver/FlatLit")); m.color = col; m.mainTexture = winTex; mats.Add(m); winIdx.Add(mats.Count - 1); return mats.Count - 1;
            };
            var prim = new Dictionary<PrimitiveType, Mesh>();
            System.Func<PrimitiveType, Mesh> pm = pt =>
            {
                if (!prim.ContainsKey(pt)) { if (pt == PrimitiveType.Sphere) prim[pt] = Props.LowSphere(); else { var g = GameObject.CreatePrimitive(pt); prim[pt] = g.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(g); } }
                return prim[pt];
            };
            System.Action<PrimitiveType, Vector3, Vector3, Quaternion, Color> add = (pt, pos, scl, rot, col) =>
            {
                int k = matIdx(col) + curChunk * 1000;
                if (!lists.ContainsKey(k)) lists[k] = new List<CombineInstance>();
                lists[k].Add(new CombineInstance { mesh = pm(pt), transform = Matrix4x4.TRS(pos, rot, scl) });
            };
            Color trunk = new Color(0.32f, 0.22f, 0.13f);
            for (int i = 4; i < c.Length - 1; i += 4)
            {
                curChunk = i / 12;
                Vector3 tan = TangentAt(i), right = new Vector3(tan.z, 0, -tan.x);
                for (int side = -1; side <= 1; side += 2)
                {
                    if (rng.NextDouble() < 0.25) continue;
                    float dist = hw + 7f + (float)rng.NextDouble() * 24f;
                    Vector3 p = c[i] + right * side * dist + tan * ((float)rng.NextDouble() * 4f - 2f);
                    float rs = 0.8f + (float)rng.NextDouble() * 0.8f;
                    var rot = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
                    switch (th.props)
                    {
                        case 0: case 5:
                        {
                            float h = 6f + (float)rng.NextDouble() * (th.props == 0 ? 20f : 9f), w = 5f + (float)rng.NextDouble() * 5f;
                            Color bc = rng.NextDouble() < 0.5 ? th.propA : th.propB;
                            { int kb = matW(bc) + curChunk * 1000; if (!lists.ContainsKey(kb)) lists[kb] = new List<CombineInstance>(); lists[kb].Add(new CombineInstance { mesh = pm(PrimitiveType.Cube), transform = Matrix4x4.TRS(p + Vector3.up * h / 2f, rot, new Vector3(w, h, w)) }); }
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
            // distant rolling hills so the horizon is not flat
            {
                var hr = new System.Random(data.theme * 313 + 5);
                float hm = (data.theme == 5 || data.theme == 9 || data.theme == 3) ? 2.2f : 1f;
                int placed = 0;
                for (int i = 6; i < c.Length - 1 && placed < 22; i += 5)
                {
                    curChunk = i / 12;
                    Vector3 tan = TangentAt(i), right = new Vector3(tan.z, 0, -tan.x);
                    float side = hr.NextDouble() < 0.5 ? -1f : 1f;
                    float rad = 22f + (float)hr.NextDouble() * 26f;
                    Vector3 hp = c[i] + right * side * (hw + 40f + rad + (float)hr.NextDouble() * 50f);
                    bool ok = true;
                    for (int j = 0; j < c.Length; j += 2)
                    {
                        float dx = c[j].x - hp.x, dz = c[j].z - hp.z;
                        if (dx * dx + dz * dz < (rad + hw + 14f) * (rad + hw + 14f)) { ok = false; break; }
                    }
                    if (!ok) continue;
                    float hh = (5f + (float)hr.NextDouble() * 9f) * hm;
                    Color hc = Color.Lerp(th.groundTint * 0.7f, th.propA, 0.2f); hc.a = 1f;
                    add(PrimitiveType.Sphere, hp + Vector3.down * 0.5f, new Vector3(rad * 2f, hh * 2f, rad * 1.6f), Quaternion.Euler(0, (float)hr.NextDouble() * 360f, 0), hc);
                    placed++;
                }
            }
            foreach (var kv in lists)
            {
                var m = new Mesh(); m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.CombineMeshes(kv.Value.ToArray(), true, true);
                var go = new GameObject("Props" + kv.Key);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                go.AddComponent<MeshRenderer>().sharedMaterial = mats[kv.Key % 1000];
                go.transform.SetParent(parent, false);
            }
        }

        void AtStationNearest(Vector3 pos, out Vector3 tan)
        {
            Project(pos, out float s, out _);
            AtStation(s, out tan);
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

            // obstacles: real road objects (cones, barriers, blocks, tires, crates, potholes...)
            var ob = new Batch();
            for (int i = 0; i < data.obstacles.Length; i++)
            {
                var o = data.obstacles[i];
                Vector3 tan; AtStationNearest(new Vector3(o.x, 0, o.y), out tan);
                float yaw = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg;
                Props.AddStatic(ob, ObstacleType(i), new Vector3(o.x, 0, o.y), yaw, th.obstacle);
            }
            ob.Build(root.transform, "Obstacles");
            BuildMovers(root.transform, th);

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
            BuildZones(root.transform);
            return root;
        }
    }
}
