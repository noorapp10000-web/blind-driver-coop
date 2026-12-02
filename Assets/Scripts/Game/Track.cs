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

        class Alt { public Vector3[] p; public int i0; }
        readonly List<Alt> alts = new List<Alt>();
        static float Ramp(float u) { float x = u < 0.22f ? u / 0.22f : (u > 0.78f ? (1f - u) / 0.22f : 1f); x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        public int ForkCount { get { return alts.Count; } }
        public float ForkStartS(int q) { return cum[alts[q].i0]; }
        public float ForkEndS(int q) { return cum[alts[q].i0 + alts[q].p.Length - 1]; }
        bool InFork(int i) { foreach (var a in alts) if (i >= a.i0 && i < a.i0 + a.p.Length) return true; return false; }

        // lane 0 = main route, lane q = alternative route of fork q-1
        public Vector3 AtStationL(float s, int lane, out Vector3 tan)
        {
            if (lane <= 0 || lane > alts.Count) return AtStation(s, out tan);
            var a = alts[lane - 1];
            s = Mathf.Clamp(s, 0f, Length);
            int lo = 0, hi = c.Length - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (cum[mid] <= s) lo = mid; else hi = mid; }
            int j = lo - a.i0;
            if (j < 0 || j >= a.p.Length - 1) return AtStation(s, out tan);
            float f = (s - cum[lo]) / Mathf.Max(0.001f, cum[hi] - cum[lo]);
            tan = (a.p[j + 1] - a.p[j]).normalized;
            return Vector3.Lerp(a.p[j], a.p[j + 1], f);
        }

        public Track(TrackData d)
        {
            data = d;
            c = Smooth(d.pts, 6);
            if (d.forks != null)
                foreach (var fk in d.forks)
                {
                    int ia = Mathf.Clamp(fk.a * 6, 1, c.Length - 12), ib = Mathf.Clamp(fk.b * 6, ia + 8, c.Length - 2);
                    var orig = (Vector3[])c.Clone();
                    var altp = new Vector3[ib - ia + 1];
                    for (int i = ia; i <= ib; i++)
                    {
                        Vector3 tn = (orig[Mathf.Min(orig.Length - 1, i + 1)] - orig[Mathf.Max(0, i - 1)]).normalized; Vector3 rt = new Vector3(tn.z, 0, -tn.x);
                        float amt = fk.shift * Ramp((i - ia) / (float)(ib - ia));
                        altp[i - ia] = orig[i] + rt * amt; c[i] = orig[i] - rt * amt;
                    }
                    alts.Add(new Alt { p = altp, i0 = ia });
                }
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
            foreach (var a in alts)
            {
                int bj = -1; float bd = best;
                for (int j = 0; j < a.p.Length; j++) { float d2 = (a.p[j] - pos).sqrMagnitude; if (d2 < bd) { bd = d2; bj = j; } }
                if (bj >= 0)
                {
                    best = bd; s = cum[a.i0 + bj];
                    tan = (a.p[Mathf.Min(a.p.Length - 1, bj + 1)] - a.p[Mathf.Max(0, bj - 1)]).normalized;
                    rel = pos - a.p[bj];
                }
            }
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
                Color col = z.kind == 0 ? new Color(0.95f, 0.76f, 0.46f, 1f) : z.kind == 1 ? new Color(0.72f, 0.86f, 1f, 0.42f) : z.kind == 2 ? new Color(0.2f, 1f, 0.35f, 0.95f) : new Color(1f, 1f, 1f, 0.95f);
                var verts = new System.Collections.Generic.List<Vector3>(); var tris = new System.Collections.Generic.List<int>(); var uvs = new System.Collections.Generic.List<Vector2>();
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
                    uvs.Add(new Vector2(a * 0.2f, 0f)); uvs.Add(new Vector2(a * 0.2f, 1f)); uvs.Add(new Vector2(b * 0.2f, 1f)); uvs.Add(new Vector2(b * 0.2f, 0f));
                    tris.AddRange(new[] { v0, v0 + 1, v0 + 2, v0, v0 + 2, v0 + 3, v0, v0 + 2, v0 + 1, v0, v0 + 3, v0 + 2 });
                }
                var m = new Mesh(); m.SetVertices(verts); m.SetTriangles(tris, 0); var nrm = new System.Collections.Generic.List<Vector3>(); for (int ni = 0; ni < verts.Count; ni++) nrm.Add(Vector3.up); m.SetNormals(nrm); m.SetUVs(0, uvs);
                var go = new GameObject("Zone" + zi, typeof(MeshFilter), typeof(MeshRenderer));
                go.GetComponent<MeshFilter>().sharedMesh = m;
                var mat = new Material(shader); mat.color = col;
                if (z.kind == 1) { mat.mainTexture = Resources.Load<Texture2D>("Tex/PH_snow"); mat.SetFloat("_Det", 1f); } // frozen ruts so the ice zone is not a flat slab
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.transform.SetParent(parent, false);
                if (z.kind == 0)
                {   // sand drifts: low mounds scattered over the strip so it reads as loose sand
                    var zr = new System.Random(zi * 31 + 7);
                    var sandMat = new Material(shader); sandMat.color = new Color(1.1f, 0.86f, 0.55f, 1f);
                    var sandMat2 = new Material(shader); sandMat2.color = new Color(0.9f, 0.68f, 0.4f, 1f);
                    int nm = Mathf.Max(6, (int)(z.len * 0.9f));
                    for (int k = 0; k < nm; k++)
                    {
                        float ss = s0 + (float)zr.NextDouble() * z.len; Vector3 tt; Vector3 pp = AtStation(ss, out tt); Vector3 rr = new Vector3(tt.z, 0, -tt.x);
                        Vector3 mpos = pp + rr * ((float)zr.NextDouble() * 2f - 1f) * hw * 0.9f;
                        var mound = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(mound.GetComponent<Collider>());
                        float ms = 0.6f + (float)zr.NextDouble() * 1.1f;
                        mound.transform.position = mpos + Vector3.up * 0.03f; mound.transform.localScale = new Vector3(ms * 1.6f, 0.16f + ms * 0.08f, ms);
                        mound.transform.rotation = Quaternion.LookRotation(tt) * Quaternion.Euler(0, (float)zr.NextDouble() * 40f - 20f, 0);
                        mound.GetComponent<Renderer>().sharedMaterial = (k % 2 == 0) ? sandMat : sandMat2; mound.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        mound.transform.SetParent(parent, true);
                    }
                }
                if (z.kind == 3)
                {
                    Vector3 t0; Vector3 p0 = AtStation(s0, out t0);
                    Vector3 r0 = new Vector3(t0.z, 0, -t0.x);
                    foreach (int sd in new[] { -1, 1 })
                    {
                        var sgo = Props.MakeModelFolder("Props/", "stopsign"); // real stop sign (Sketchfab CC-BY)
                        if (sgo != null)
                        {
                            sgo.transform.position = p0 + r0 * sd * (hw + 0.9f);
                            sgo.transform.rotation = Quaternion.Euler(0, Mathf.Atan2(t0.x, t0.z) * Mathf.Rad2Deg + 180f, 0); // d_stop test: yaw 180 shows the face to the driver; text mirror fixed by flipping U in the loader
                            sgo.transform.localScale = Vector3.one * 0.011f;
                            sgo.transform.SetParent(parent, true);
                        }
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
            Vector3 pc = AtStationL(s0, m.lane, out tan);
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
                    Vector3 tan; AtStationL(m.s * Length, m.lane, out tan);
                    Vector3 d = pos - p;
                    float along = Vector3.Dot(d, tan), across = Mathf.Abs(Vector3.Dot(d, new Vector3(tan.z, 0, -tan.x)));
                    if (Mathf.Abs(along) < (m.kind == Props.MCrusher ? 1.5f : 0.9f) && across < data.width * 0.5f + 0.5f) return i;
                    continue;
                }
                if (m.kind == Props.MSpin || m.kind == Props.MFan)
                {
                    Vector3 tan; AtStationL(m.s * Length, m.lane, out tan);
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
                    Vector3 htan; Vector3 pc0 = AtStationL(m.s * Length, m.lane, out htan);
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
                    case Props.MAnimal: { bool desert = data.theme == 1 || data.theme == 7; int[] pool = desert ? new[] { 0, 0, 5, 3, 0 } : new[] { 1, 2, 3, 4, 1, 2 }; g = Props.MakeAnimal(pool[(m.sub + i) % pool.Length]); break; }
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

        // unit square-base pyramid: base 1x1 at y=0, apex y=0.75, flat faces, uv 0..1 per side
        static Mesh PyramidMesh()
        {
            var pyr = new Mesh { name = "pyramid" };
            var A = new Vector3(-0.5f, 0, -0.5f); var B = new Vector3(0.5f, 0, -0.5f); var D = new Vector3(0.5f, 0, 0.5f); var E = new Vector3(-0.5f, 0, 0.5f); var X = new Vector3(0, 0.75f, 0);
            pyr.vertices = new Vector3[] { A, X, B, B, X, D, D, X, E, E, X, A, D, B, A, A, E, D };
            pyr.uv = new Vector2[] { new Vector2(0, 0), new Vector2(0.5f, 1), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0.5f, 1), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0.5f, 1), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0.5f, 1), new Vector2(1, 0), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            pyr.triangles = new int[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17 };
            pyr.RecalculateNormals(); pyr.RecalculateBounds();
            return pyr;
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
            // baked facade texture per chapter (PIL-generated, in Resources/Tex)
            Texture2D winTex = Resources.Load<Texture2D>("Tex/" + (data.theme == 8 ? "facade_night" : data.theme == 6 ? "facade_town" : "facade_cairo"));
            System.Func<Color, int> matW = col =>
            {
                if (data.theme == 8) col = Color.white; // night: dark base baked into the texture
                for (int i = 0; i < mats.Count; i++) if (winIdx.Contains(i) && mats[i].color == col) return i;
                var m = new Material(Shader.Find("BlindDriver/FlatLit")); m.color = col; m.mainTexture = winTex;
                if (data.theme == 8) { m.SetFloat("_Emis", 0.6f); m.SetFloat("_TexEm", 1f); } // lit windows glow
                mats.Add(m); winIdx.Add(mats.Count - 1); return mats.Count - 1;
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
            var texMatIdx = new Dictionary<Material, int>();
            System.Func<System.Random, string> RockName = (rr) => { string[] rn = { "namaqualand_boulder_03", "namaqualand_boulder_05", "namaqualand_boulder_03", "namaqualand_boulder_05" }; return rn[rr.Next(rn.Length)]; };
            System.Action<string, Vector3, float, Vector3> addModelV = (nm, pos, yaw, sclV) =>
            {
                var parts = Props.PropParts(nm);
                foreach (var pt in parts)
                {
                    int mi;
                    if (!texMatIdx.TryGetValue(pt.mat, out mi)) { mats.Add(pt.mat); mi = mats.Count - 1; texMatIdx[pt.mat] = mi; }
                    int k = mi + curChunk * 1000;
                    if (!lists.ContainsKey(k)) lists[k] = new List<CombineInstance>();
                    lists[k].Add(new CombineInstance { mesh = pt.mesh, transform = Matrix4x4.TRS(pos, Quaternion.Euler(0, yaw, 0), sclV) });
                }
            };
            System.Action<string, Vector3, float, float> addModel = (nm, pos, yaw, scl) =>
            {
                addModelV(nm, pos, yaw, Vector3.one * scl);
            };
            Color trunk = new Color(0.32f, 0.22f, 0.13f);
            Material lavaMat = null, lavaCore = null, smokeMat = null;
            for (int i = 4; i < c.Length - 1; i += ((data.theme == 9 || data.theme == 5 || data.theme == 4 || data.theme == 3) ? 4 : (data.theme == 1 || th.props == 2 || th.props == 3 || th.props == 4 ? 2 : (data.theme == 11 ? 6 : 4))))
            {
                if (data.theme == 1 && i < 24) continue; // keep the start straight clear of boulders so the chase camera never ends up inside one
                curChunk = i / 12;
                Vector3 tan = TangentAt(i), right = new Vector3(tan.z, 0, -tan.x);
                Alt fa = null; foreach (var al in alts) if (i >= al.i0 && i < al.i0 + al.p.Length) fa = al;
                for (int side = -1; side <= 1; side += (fa != null ? 1 : 2))
                {
                    if (rng.NextDouble() < 0.15) continue;
                    float dist = hw + (th.props == 0 || th.props == 5 ? 12f : 6f) + (float)rng.NextDouble() * (th.props == 0 || th.props == 5 ? 16f : 24f); // town/city blocks sit further back so wide-FOV edges do not make them lean
                    Vector3 pbase = c[i];
                    if (fa != null && side > 0) pbase = fa.p[i - fa.i0];
                    if (fa != null && side == 0)
                    {
                        Vector3 pm0 = (c[i] + fa.p[i - fa.i0]) * 0.5f;
                        float s2i = 1.0f + (float)rng.NextDouble() * 1.4f;
                        addModel(RockName(rng), pm0 + right * ((float)rng.NextDouble() * 3f - 1.5f) + Vector3.up * 0.1f, (float)rng.NextDouble() * 360f, s2i * 0.55f);
                        continue;
                    }
                    Vector3 p = pbase + right * side * dist + tan * ((float)rng.NextDouble() * 4f - 2f);
                    float rs = 0.8f + (float)rng.NextDouble() * 0.8f;
                    if (data.theme == 7 && side > 0 && dist > data.width * 0.5f + 8f) continue; // sea is on +right: nothing may stand on or hang over the water
                    var rot = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
                    switch (th.props)
                    {
                        case 0: case 5:
                        {
                            float h = 6f + (float)rng.NextDouble() * (th.props == 0 ? 20f : 6f), w = 5f + (float)rng.NextDouble() * 5f;
                            Color bc = rng.NextDouble() < 0.5 ? th.propA : th.propB;
                            { int kb = matW(bc) + curChunk * 1000; if (!lists.ContainsKey(kb)) lists[kb] = new List<CombineInstance>(); lists[kb].Add(new CombineInstance { mesh = pm(PrimitiveType.Cube), transform = Matrix4x4.TRS(p + Vector3.up * h / 2f, rot, new Vector3(w, h, w)) }); }
                            if (th.props == 5) add(PrimitiveType.Cube, p + Vector3.up * (h + 0.6f), new Vector3(w + 0.8f, 1.2f, w + 0.8f), rot, th.propB);
                            if (th.props == 0 && th.sky.r < 0.2f) add(PrimitiveType.Cube, p + Vector3.up * h * 0.6f + new Vector3(0, 0, 0), new Vector3(w + 0.1f, 1.2f, w + 0.1f), rot, th.propB);
                            break;
                        }
                        case 1:
                        {
                            double kd = rng.NextDouble();
                            Color sand = new Color(0.86f, 0.72f, 0.48f), sand2 = new Color(0.78f, 0.6f, 0.38f), cac = new Color(0.22f, 0.45f, 0.2f), stone = new Color(0.62f, 0.5f, 0.38f);
                            if (kd < 0.22)
                            {   // real palm (Sketchfab, CC-BY)
                                addModel("palmA", p, (float)rng.NextDouble() * 360f, 0.5f + (float)rng.NextDouble() * 0.2f);
                            }
                            else if (kd < 0.42)
                            {   // real cactus (Sketchfab, CC-BY)
                                addModel("cactus1", p, (float)rng.NextDouble() * 360f, 0.55f + (float)rng.NextDouble() * 0.5f);
                            }
                            else if (kd < 0.62)
                            {   // sand dune
                                float ds = 5f + (float)rng.NextDouble() * 9f;
                                { Vector3 dp = p + right * side * ds * 1.3f; bool dok = true; for (int j = 0; j < c.Length; j += 2) { float ddx = c[j].x - dp.x, ddz = c[j].z - dp.z; float lim = ds * 1.25f + hw + 3f; if (ddx * ddx + ddz * ddz < lim * lim) { dok = false; break; } } if (dok && !(data.theme == 7 && side > 0)) add(PrimitiveType.Sphere, dp + Vector3.up * ds * 0.1f, new Vector3(ds * 2.2f, ds * 0.5f, ds * 1.4f), rot, (rng.NextDouble() < 0.5) ? new Color(0.8f, 0.64f, 0.44f) : new Color(0.72f, 0.57f, 0.38f)); }
                            }
                            else if (kd < 0.8)
                            {   // real scanned boulders (Poly Haven CC0)
                                string[] bn = { "namaqualand_boulder_03", "namaqualand_boulder_05", "sand_rocks_small_01" };
                                int bi = rng.Next(0, bn.Length); float bs2 = bi == 0 ? 1.8f + (float)rng.NextDouble() * 1.4f : (bi == 1 ? 2.8f + (float)rng.NextDouble() * 2f : 1.3f);
                                addModel(bn[bi], p + Vector3.up * (bi == 0 ? 0.35f * bs2 : 0.05f), (float)rng.NextDouble() * 360f, bs2);
                            }
                            else if (kd < 0.9)
                            {   // real Egyptian ruins (Sketchfab CC-BY)
                                if (rng.NextDouble() < 0.5) addModel("ruins1", p, (float)rng.NextDouble() * 360f, 0.55f + (float)rng.NextDouble() * 0.25f); else addModel("sand_rocks_small_01", p, (float)rng.NextDouble() * 360f, 1.3f);
                            }
                            else
                            {   // real bedouin tent (Sketchfab CC-BY)
                                if (rng.NextDouble() < 0.45) addModelV("tent1", p, (float)rng.NextDouble() * 360f, new Vector3(0.38f, 0.62f, 0.38f)); else addModel("cactus1", p, (float)rng.NextDouble() * 360f, 0.55f + (float)rng.NextDouble() * 0.5f); // tall enough to read as a canopy tent, not a slab
                            }
                            break;
                        }
                        case 2:
                        {
                            addModel("spruceA", p, (float)rng.NextDouble() * 360f, (4.5f + (float)rng.NextDouble() * 3.5f) * rs);
                            break;
                        }
                        case 3:
                        {
                            double tk = rng.NextDouble();
                            if (tk < 0.4) addModel("birchA", p, (float)rng.NextDouble() * 360f, (0.8f + (float)rng.NextDouble() * 0.6f) * rs);
                            else if (tk < 0.75) addModel("wild_rooibos_bush", p, (float)rng.NextDouble() * 360f, (1.4f + (float)rng.NextDouble() * 0.8f) * rs);
                            else addModel("wild_rooibos_bush", p, (float)rng.NextDouble() * 360f, (1.8f + (float)rng.NextDouble() * 1.0f) * rs);
                            break;
                        }
                        default:
                        {
                            float s2 = (1.5f + (float)rng.NextDouble() * 3.5f) * rs;
                            if (data.theme == 9 && rng.NextDouble() < 0.45) addModel("moon_rock_01", p + Vector3.up * 0.1f, (float)rng.NextDouble() * 360f, s2 * 12f);
                            else { string[] bn2 = { "namaqualand_boulder_03", "namaqualand_boulder_05" }; addModel(bn2[rng.Next(bn2.Length)], p + Vector3.up * 0.1f, (float)rng.NextDouble() * 360f, s2 * 0.5f); }
                            break;
                        }
                    }
                }
                if (false && data.theme == 1 && fa == null)
                {   // ground tone patches: wind-ripple areas and darker hardpan so the sand is not one flat colour
                    for (int q = 0; q < 3; q++)
                    {
                        float sd3 = rng.NextDouble() < 0.5 ? -1f : 1f; float dd3 = hw + 9f + (float)rng.NextDouble() * 38f;
                        Vector3 gp = c[i] + right * sd3 * dd3 + tan * ((float)rng.NextDouble() * 6f - 3f);
                        float gw = 4f + (float)rng.NextDouble() * 8f;
                        double gk = rng.NextDouble(); Color gc = gk < 0.34 ? new Color(1.05f, 0.78f, 0.45f) : gk < 0.67 ? new Color(0.88f, 0.6f, 0.34f) : new Color(0.95f, 0.66f, 0.42f);
                        add(PrimitiveType.Cylinder, gp + Vector3.up * 0.045f, new Vector3(gw * 1.6f, 0.005f, gw), Quaternion.Euler(0, (float)rng.NextDouble() * 180f, 0), gc);
                    }
                }
                if (data.theme == 1 && fa == null)
                {   // near-road clutter: dry shrubs, pebbles, road-edge marker posts
                    for (int q = 0; q < 3; q++)
                    {
                        float sd2 = rng.NextDouble() < 0.5 ? -1f : 1f; float dd = hw + 1.6f + (float)rng.NextDouble() * 6f;
                        Vector3 sp = c[i] + right * sd2 * dd + tan * ((float)rng.NextDouble() * 3f - 1.5f);
                        double kk = rng.NextDouble();
                        if (kk < 0.5) { float sz = 0.5f + (float)rng.NextDouble() * 0.8f; addModel(RockName(rng), sp + Vector3.up * 0.05f, (float)rng.NextDouble() * 360f, sz * 1.0f); }
                        else { float sz = 0.15f + (float)rng.NextDouble() * 0.35f; if (rng.NextDouble() < 0.5) addModel("sand_rocks_small_01", sp, (float)rng.NextDouble() * 360f, sz * 2.2f); else addModel("boulder_01", sp, (float)rng.NextDouble() * 360f, sz * 2.6f); }
                    }
                    {   // real roadside props (Poly Haven CC0 scans)
                        float yawT = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg; float sgn = (i / 2) % 2 == 0 ? 1f : -1f;
                        if (i % 10 == 0) addModel("concrete_road_barrier", c[i] + right * sgn * (hw + 2.4f), yawT + 90f * 0f, 2.2f);
                        if (i % 14 == 4) addModel("old_tyre", c[i] + right * sgn * (hw + 2.0f) + Vector3.up * 0.0f, yawT, 2.2f);
                        if (i % 14 == 6) addModel("old_tyre", c[i] + right * sgn * (hw + 2.0f) + Vector3.up * 0.33f + tan * 0.2f, yawT + 40f, 2.2f);
                        if (i % 18 == 8) addModel("wooden_crate_01", c[i] + right * sgn * (hw + 3.2f), yawT + 20f, 2.4f);
                        if (i % 18 == 12) addModel("barrel_03", c[i] + right * sgn * (hw + 3.0f), yawT, 2.2f);
                        if (i % 22 == 6) addModel("metal_jerrycan", c[i] + right * sgn * (hw + 2.6f), yawT + 70f, 2.4f);
                        if (i % 20 == 10) addModel("quiver_tree_01", c[i] + right * sgn * (hw + 5f + (float)rng.NextDouble() * 6f), (float)rng.NextDouble() * 360f, 2.0f);
                        if (i % 20 == 16) addModel("quiver_tree_02", c[i] + right * sgn * (hw + 6f + (float)rng.NextDouble() * 6f), (float)rng.NextDouble() * 360f, 2.4f);
                        if (i % 24 == 14) addModel("dead_quiver_trunk", c[i] + right * sgn * (hw + 4f), (float)rng.NextDouble() * 360f, 2.0f);
                        if (i % 16 == 2) addModel("wild_rooibos_bush", c[i] + right * sgn * (hw + 2.8f), (float)rng.NextDouble() * 360f, 1.8f);
                        if (i % 40 == 20) addModel("utility_box_01", c[i] + right * sgn * (hw + 3.5f), yawT, 2.0f);
                        if (i % 34 == 22) addModel("well1", c[i] + right * sgn * (hw + 5.0f), yawT + 180f, 0.0035f); // old well (Sketchfab CC-BY)
                        if (i % 16 == 10) addModel("tirestack", c[i] + right * sgn * (hw + 2.4f), yawT + 30f, 1.0f); // stacked tires (Sketchfab CC-BY)
                        if (i % 26 == 18) addModel("barrels2", c[i] + right * sgn * (hw + 4.5f), yawT, 0.14f); // barrel cluster (Sketchfab CC-BY)
                    }
                    if (i % 8 == 0)
                    {
                        Vector3 mp = c[i] + right * (hw + 0.9f);
                        add(PrimitiveType.Cylinder, mp + Vector3.up * 0.5f, new Vector3(0.1f, 0.5f, 0.1f), Quaternion.identity, new Color(0.95f, 0.95f, 0.95f));
                        add(PrimitiveType.Cylinder, mp + Vector3.up * 0.85f, new Vector3(0.11f, 0.12f, 0.11f), Quaternion.identity, new Color(0.9f, 0.15f, 0.1f));
                    }
                }
                if (data.theme == 3 && fa == null)
                {   // countryside farm props: fences, hay bales, mossy logs (Sketchfab CC-BY / Poly Haven CC0)
                    float yawT3 = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg; float sgn3 = (i / 2) % 2 == 0 ? 1f : -1f;
                    if (i % 14 == 4) addModel("fence1", c[i] + right * sgn3 * (hw + 3.5f), yawT3 + 90f, 0.8f);
                    if (i % 20 == 10) addModel("haybale", c[i] + right * sgn3 * (hw + 5f + (float)rng.NextDouble() * 6f), (float)rng.NextDouble() * 360f, 1.2f);
                    if (i % 26 == 16) addModel("mosslog", c[i] + right * sgn3 * (hw + 6f + (float)rng.NextDouble() * 5f), (float)rng.NextDouble() * 360f, 2.0f);
                }
                if (data.theme == 4 && fa == null && i % 18 == 8) addModel("mosslog", c[i] + right * ((i / 2) % 2 == 0 ? 1f : -1f) * (hw + 6f + (float)rng.NextDouble() * 5f), (float)rng.NextDouble() * 360f, 2.2f);
                if ((data.theme == 2 || data.theme == 10) && fa == null)
                {   // snow chapters: real log chalets off the roadside (Sketchfab CC-BY)
                    float yawT4 = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg; float sgn4 = (i / 2) % 2 == 0 ? 1f : -1f;
                    if (i % 60 == 30) addModel("chalet", c[i] + right * sgn4 * (hw + 11f + (float)rng.NextDouble() * 4f), yawT4 + 90f, 1.0f);
                }
                if (data.theme == 6 && fa == null)
                {   // old town: barrel groups and dumped tyres by the walls (cart model pulled: rendered as construction junk)
                    float yawT6 = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg; float sgn6 = (i / 2) % 2 == 0 ? 1f : -1f;
                    if (i % 26 == 12) addModel("barrels2", c[i] + right * sgn6 * (hw + 2.8f), yawT6 + 90f, 0.16f);
                    if (i % 38 == 20) addModel("old_tyre", c[i] - right * sgn6 * (hw + 2.2f), (float)rng.NextDouble() * 360f, 1.2f);
                }
                if (data.theme == 9 && fa == null && i % 14 == 6)
                {   // volcano: glowing lava pools beside the road (self-lit, uneven discs with a hot core)
                    if (lavaMat == null) { lavaMat = new Material(Shader.Find("BlindDriver/FlatLit")); lavaMat.color = new Color(1f, 0.38f, 0.05f); lavaMat.SetFloat("_Emis", 1f); lavaCore = new Material(Shader.Find("BlindDriver/FlatLit")); lavaCore.color = new Color(1f, 0.85f, 0.25f); lavaCore.SetFloat("_Emis", 1f); }
                    float sgL = (i / 28) % 2 == 0 ? 1f : -1f; float lr = 2.2f + (float)rng.NextDouble() * 3.2f;
                    Vector3 lp = c[i] + right * sgL * (hw + 5f + lr + (float)rng.NextDouble() * 8f);
                    var lv = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(lv.GetComponent<Collider>());
                    lv.transform.position = lp + Vector3.up * 0.06f; lv.transform.localScale = new Vector3(lr * 2f, 0.03f, lr * 1.5f);
                    lv.GetComponent<Renderer>().sharedMaterial = lavaMat; lv.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lv.transform.SetParent(parent, true);
                    var lc = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(lc.GetComponent<Collider>());
                    lc.transform.position = lp + Vector3.up * 0.09f; lc.transform.localScale = new Vector3(lr * 1.1f, 0.03f, lr * 0.8f);
                    lc.GetComponent<Renderer>().sharedMaterial = lavaCore; lc.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lc.transform.SetParent(parent, true);
                    if (true)
                    {   // smoke column: stacked translucent soft blobs, widening and drifting with height (static, no particle module)
                        if (smokeMat == null) { smokeMat = new Material(Shader.Find("BlindDriver/FlatLit")); smokeMat.color = new Color(.16f, .14f, .14f, .2f); smokeMat.SetFloat("_ZW", 0f); smokeMat.renderQueue = 3000; }
                        for (int sk = 0; sk < 9; sk++)
                        {
                            var sb = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(sb.GetComponent<Collider>());
                            float hh = 1.2f + sk * 1.7f; float rr = 1.1f + sk * 0.55f + (float)rng.NextDouble() * 0.5f;
                            sb.transform.position = lp + Vector3.up * hh + right * (sk * 0.5f + ((float)rng.NextDouble() - 0.5f) * 1.6f) + tan * (((float)rng.NextDouble() - 0.5f) * 1.6f);
                            sb.transform.localScale = new Vector3(rr * 1.3f, rr * 1.15f, rr * 1.3f);
                            var sr = sb.GetComponent<Renderer>(); sr.sharedMaterial = smokeMat; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; sb.transform.SetParent(parent, true);
                        }
                    }
                }
                if (data.theme == 7 && fa == null)
                {   // sunset coast: beach kit clusters on the sand, fishing boats at the water edge (Sketchfab CC-BY)
                    if (i % 54 == 26) addModel("beachkit", c[i] - right * (hw + 6f + (float)rng.NextDouble() * 4f), (float)rng.NextDouble() * 360f, 0.7f); // sand side (sea is on +right)
                    if (i % 24 == 24 % 24 && i % 4 == 0) addModel("fisherboat", c[i] + right * (hw + 24f + (float)rng.NextDouble() * 8f) + Vector3.up * (-513.8f * 0.02f - 0.15f), (float)rng.NextDouble() * 360f, 0.02f); // at the water line
                }
                if ((data.theme == 8 || data.theme == 11) && fa == null)
                {   // night city + neon end road: glowing neon signs on the facades (Sketchfab CC-BY, emissive)
                    float yawT8 = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg; float sgn8 = (i / 2) % 2 == 0 ? 1f : -1f;
                    if (i % 18 == 8) addModel("neonsign", c[i] + right * sgn8 * (hw + 3.6f) + Vector3.up * 2.4f, yawT8 + (sgn8 > 0 ? -90f : 90f), 0.03f);
                }
                if (data.theme != 1 && fa == null && (th.props == 2 || th.props == 3 || th.props == 4))
                {   // near-road clutter for pine/forest/rock chapters: bushes, rocks, snow mounds
                    for (int q = 0; q < (data.theme == 9 ? 1 : 3); q++)
                    {
                        float sd2 = rng.NextDouble() < 0.5 ? -1f : 1f; float dd = hw + 1.8f + (float)rng.NextDouble() * 9f;
                        Vector3 sp = c[i] + right * sd2 * dd + tan * ((float)rng.NextDouble() * 3f - 1.5f);
                        float sz = 0.5f + (float)rng.NextDouble() * 1.1f; double kk = rng.NextDouble();
                        if (false && th.snow && kk > 0.45f) add(PrimitiveType.Sphere, sp, new Vector3(sz * 2.4f, sz * 0.5f, sz * 2.4f), Quaternion.identity, new Color(0.96f, 0.97f, 1f)); // snow drift mound
                        else addModel(RockName(rng), sp + Vector3.up * (th.snow ? -0.12f : 0.1f), (float)rng.NextDouble() * 360f, sz * 0.8f); // rocks sunk into snow so nothing floats
                    }
                }
                // real street lamps near the road for city-like chapters (Poly Haven CC0)
                if ((th.props == 0 || th.props == 5) && i % 8 == 0)
                {
                    float sgnL = (i / 8) % 2 == 0 ? 1f : -1f;
                    float yawL = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg;
                    addModel("street_lamp_01", c[i] + right * sgnL * (hw + 1.4f), yawL + (sgnL > 0 ? 180f : 0f), 1.6f);
                }
                if (data.theme == 0 && fa == null)
                {   // Cairo streets: stop signs and utility boxes on the corners (Poly Haven CC0)
                    float yawT0 = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg; float sgn0 = (i / 2) % 2 == 0 ? 1f : -1f;
                    if (i % 30 == 14) addModel("stopsign", c[i] + right * sgn0 * (hw + 1.6f), yawT0 + (sgn0 > 0 ? -155f : 155f), 0.011f);
                    if (i % 44 == 26) addModel("utility_box_01", c[i] - right * sgn0 * (hw + 2.6f), yawT0 + 90f, 2.2f);
                }
                if ((th.props == 0 || th.props == 5) && fa == null)
                {   // real roadside barriers and cone clusters (Sketchfab CC-BY)
                    float yawT2 = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg; float sgn2 = (i / 2) % 2 == 0 ? 1f : -1f;
                    if (i % 18 == 6) addModel("roadbarrier", c[i] + right * sgn2 * (hw + 2.6f), yawT2, 0.34f);
                    if (i % 22 == 14) addModel("conebar", c[i] + right * sgn2 * (hw + 2.8f), yawT2 + 15f, 0.55f);
                }
            }
            Mesh pyr = null; int pyrMi = -1;
            if (data.theme == 1)
            {   // distant real pyramids on the horizon (Egypt): smooth 4-sided mesh with sandstone texture
                var pr = new System.Random(77);
                for (int q = 0; q < 5; q++)
                {
                    int ci = Mathf.Clamp((int)((q + 0.5f) / 5f * (c.Length - 2)), 2, c.Length - 2);
                    curChunk = ci / 12; Vector3 tn = TangentAt(ci), rt = new Vector3(tn.z, 0, -tn.x);
                    float sd = (q % 2 == 0 ? 1f : -1f);
                    float bs = 85f + (float)pr.NextDouble() * 45f;
                    Vector3 pp = c[ci] + rt * sd * (bs * 0.75f + 55f + (float)pr.NextDouble() * 30f);
                    for (int tries = 0; tries < 8; tries++)
                    {   // push the pyramid outward until no road point is under its footprint (it was filling the screen at the start)
                        bool clear = true; float lim = bs * 0.8f + 18f;
                        for (int j = 0; j < c.Length; j += 3) { float ddx = c[j].x - pp.x, ddz = c[j].z - pp.z; if (ddx * ddx + ddz * ddz < lim * lim) { clear = false; break; } }
                        if (clear) break;
                        pp += rt * sd * 40f;
                    }
                    if (pyr == null)
                    {
                        pyr = PyramidMesh();
                        var pmat = new Material(Shader.Find("BlindDriver/FlatLit"));
                        pmat.mainTexture = Resources.Load<Texture2D>("Tex/Rock030");
                        pmat.color = new Color(1.5f, 1.28f, 0.95f);
                        mats.Add(pmat); pyrMi = mats.Count - 1;
                    }
                    int kp = pyrMi + curChunk * 1000;
                    if (!lists.ContainsKey(kp)) lists[kp] = new List<CombineInstance>();
                    lists[kp].Add(new CombineInstance { mesh = pyr, transform = Matrix4x4.TRS(pp, Quaternion.Euler(0, 15f + (float)pr.NextDouble() * 30f, 0), new Vector3(bs, bs, bs)) });
                }
            }
            // distant rolling hills so the horizon is not flat
            {
                var hr = new System.Random(data.theme * 313 + 5);
                float hm = (data.theme == 5 || data.theme == 9 || data.theme == 3) ? 2.2f : 1f;
                int placed = 0;
                for (int i = 40; i < c.Length - 1 && placed < 22; i += 5) // start at 40: no rock hill beside the start line (was filling the screen at the intro)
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
                    // real rock hill: a boulder model stretched into a hill silhouette, sunk into the ground so it never floats
                    string hnm = hr.NextDouble() < 0.7 ? "namaqualand_boulder_03" : "namaqualand_boulder_05";
                    addModelV(hnm, hp + Vector3.down * (hh * 0.3f), (float)hr.NextDouble() * 360f, new Vector3(rad * 2f / 2.6f, hh * 1.35f / 1.45f, rad * 1.7f / 2.6f));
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

        void AddLaneObstacles()
        {
            if (alts.Count == 0 || data.forkBuilt) return;
            data.forkBuilt = true;
            var ol = new List<Vector2>(data.obstacles); var tl = new List<int>(data.otype != null ? data.otype : new int[data.obstacles.Length]);
            int[][] laneTypes = { new[] { Props.Cone, Props.Tires, Props.Hay, Props.Cone }, new[] { Props.Rock, Props.Block, Props.Crate, Props.Rock } };
            for (int q = 0; q < alts.Count; q++)
            {
                float s0 = cum[alts[q].i0], s1 = cum[alts[q].i0 + alts[q].p.Length - 1];
                for (int lane = 0; lane <= 1; lane++)
                    for (int j = 0; j < 5; j++)
                    {
                        float u = 0.2f + 0.6f * (j + (lane == 0 ? 0.25f : 0.75f)) / 5f;
                        Vector3 tn; Vector3 p0 = AtStationL(Mathf.Lerp(s0, s1, u), lane == 0 ? 0 : q + 1, out tn);
                        Vector3 rt = new Vector3(tn.z, 0, -tn.x);
                        Vector3 pp = p0 + rt * ((j % 2 == 0 ? -1f : 1f) * data.width * 0.18f);
                        ol.Add(new Vector2(pp.x, pp.z)); tl.Add(laneTypes[lane][j % laneTypes[lane].Length]);
                    }
            }
            data.obstacles = ol.ToArray(); data.otype = tl.ToArray();
        }

        void BuildAltRoads(Transform parent, Material roadMat, float hw)
        {
            var shader = Shader.Find("BlindDriver/FlatLit");
            foreach (var a in alts)
            {
                int n = a.p.Length;
                var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
                var lv = new List<Vector3>(); var lt = new List<int>();
                for (int i = 0; i < n; i++)
                {
                    Vector3 tan = (a.p[Mathf.Min(n - 1, i + 1)] - a.p[Mathf.Max(0, i - 1)]).normalized; Vector3 right = new Vector3(tan.z, 0, -tan.x);
                    v.Add(a.p[i] - right * hw + Vector3.up * 0.02f); v.Add(a.p[i] + right * hw + Vector3.up * 0.02f);
                    uv.Add(new Vector2(0, cum[a.i0 + i] / 5f)); uv.Add(new Vector2(1, cum[a.i0 + i] / 5f));
                    if (i > 0) { int k = i * 2; t.Add(k - 2); t.Add(k); t.Add(k - 1); t.Add(k - 1); t.Add(k); t.Add(k + 1); }
                    foreach (float off in new[] { -hw + 0.25f, hw - 0.25f })
                    {
                        int k2 = lv.Count;
                        lv.Add(a.p[i] + right * (off - 0.07f) + Vector3.up * 0.045f); lv.Add(a.p[i] + right * (off + 0.07f) + Vector3.up * 0.045f);
                        if (i > 0) { lt.Add(k2 - 4); lt.Add(k2 - 2); lt.Add(k2 - 3); lt.Add(k2 - 3); lt.Add(k2 - 2); lt.Add(k2 - 1); }
                        if (i == 0) { }
                    }
                }
                // the edge-line indices above interleave left/right; rebuild cleanly per side instead
                lv.Clear(); lt.Clear();
                foreach (float off in new[] { -hw + 0.25f, hw - 0.25f })
                {
                    int b0 = lv.Count;
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 tan = (a.p[Mathf.Min(n - 1, i + 1)] - a.p[Mathf.Max(0, i - 1)]).normalized; Vector3 right = new Vector3(tan.z, 0, -tan.x);
                        lv.Add(a.p[i] + right * (off - 0.07f) + Vector3.up * 0.045f); lv.Add(a.p[i] + right * (off + 0.07f) + Vector3.up * 0.045f);
                        if (i > 0) { int k = b0 + i * 2; lt.Add(k - 2); lt.Add(k); lt.Add(k - 1); lt.Add(k - 1); lt.Add(k); lt.Add(k + 1); }
                    }
                }
                var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.SetUVs(0, uv); m.RecalculateNormals();
                var go = new GameObject("AltRoad"); go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = roadMat; go.transform.SetParent(parent, false);
                var m2 = new Mesh(); m2.SetVertices(lv); m2.SetTriangles(lt, 0); m2.RecalculateNormals();
                var go2 = new GameObject("AltLines"); go2.AddComponent<MeshFilter>().sharedMesh = m2;
                var lm = new Material(shader); lm.color = new Color(0.95f, 0.95f, 0.9f); go2.AddComponent<MeshRenderer>().sharedMaterial = lm; go2.transform.SetParent(parent, false);
            }
        }

        // two big arrow signs at the start of each fork: blue = left route, orange = right route
        void BuildForkSigns(Transform parent)
        {
            var shader = Shader.Find("BlindDriver/FlatLit");
            for (int q = 0; q < alts.Count; q++)
            {
                int i = Mathf.Max(2, alts[q].i0 - 5);
                Vector3 tan = TangentAt(i); Vector3 right = new Vector3(tan.z, 0, -tan.x);
                Vector3 mid = c[i];
                float hw = data.width * 0.5f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 pp = mid + right * side * (hw + 2.2f);
                    Color col = side < 0 ? new Color(0.15f, 0.45f, 0.95f) : new Color(1f, 0.55f, 0.1f);
                    var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(pole.GetComponent<Collider>());
                    pole.transform.position = pp + Vector3.up * 2f; pole.transform.localScale = new Vector3(0.25f, 2f, 0.25f);
                    var pm = new Material(shader); pm.color = new Color(0.8f, 0.8f, 0.84f); pole.GetComponent<Renderer>().sharedMaterial = pm; pole.transform.SetParent(parent, true);
                    var panel = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(panel.GetComponent<Collider>());
                    panel.transform.position = pp + Vector3.up * 4.6f; panel.transform.rotation = Quaternion.LookRotation(tan); panel.transform.localScale = new Vector3(3.6f, 2.4f, 0.2f);
                    var cm = new Material(shader); cm.color = col; panel.GetComponent<Renderer>().sharedMaterial = cm; panel.transform.SetParent(parent, true);
                    // arrow head: a big white triangle-ish wedge made of two rotated bars
                    for (int w = -1; w <= 1; w += 2)
                    {
                        var bar = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(bar.GetComponent<Collider>());
                        bar.transform.position = pp + Vector3.up * 4.6f + right * (side * 0.35f) - tan * 0.16f;
                        bar.transform.rotation = Quaternion.LookRotation(tan) * Quaternion.Euler(0, 0, w * 35f * side);
                        bar.transform.localScale = new Vector3(1.6f, 0.3f, 0.12f);
                        var bm = new Material(shader); bm.color = Color.white; bar.GetComponent<Renderer>().sharedMaterial = bm; bar.transform.SetParent(parent, true);
                    }
                    var shaft = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(shaft.GetComponent<Collider>());
                    shaft.transform.position = pp + Vector3.up * 4.6f - tan * 0.16f; shaft.transform.rotation = Quaternion.LookRotation(tan); shaft.transform.localScale = new Vector3(2.4f, 0.32f, 0.12f);
                    var sm = new Material(shader); sm.color = Color.white; shaft.GetComponent<Renderer>().sharedMaterial = sm; shaft.transform.SetParent(parent, true);
                }
            }
        }

        // ---------- visuals ----------
        public GameObject BuildVisual(Material roadMat, Material groundMat, Material obMat, Material cpMat)
        {
            var root = new GameObject("Track");
            AddLaneObstacles();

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
            { float gt = (data.theme == 7 || data.theme == 1) ? 4f : 8f; groundMat.mainTextureScale = new Vector2(gsize / gt, gsize / gt); }
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;
            ground.transform.SetParent(root.transform, true);
            if (data.theme == 7)
            {   // sunset coast: a real sea band following the road on the right side
                var wverts = new System.Collections.Generic.List<Vector3>(); var wtris = new System.Collections.Generic.List<int>(); var wuv = new System.Collections.Generic.List<Vector2>();
                for (float a = 0; a < Length - 0.01f; a += 4f)
                {
                    float b = Mathf.Min(a + 4f, Length);
                    Vector3 ta, tb; Vector3 pa = AtStation(a, out ta); Vector3 pb = AtStation(b, out tb);
                    Vector3 ra = new Vector3(ta.z, 0, -ta.x), rb = new Vector3(tb.z, 0, -tb.x);
                    float w0 = data.width * 0.5f + 13f, w1 = data.width * 0.5f + 75f;
                    int v0 = wverts.Count;
                    wverts.Add(pa + ra * w0 + Vector3.down * 0.03f); wverts.Add(pa + ra * w1 + Vector3.down * 0.03f); wverts.Add(pb + rb * w1 + Vector3.down * 0.03f); wverts.Add(pb + rb * w0 + Vector3.down * 0.03f);
                    wuv.Add(new Vector2(0, a * 0.05f)); wuv.Add(new Vector2(6, a * 0.05f)); wuv.Add(new Vector2(6, b * 0.05f)); wuv.Add(new Vector2(0, b * 0.05f));
                    wtris.AddRange(new[] { v0, v0 + 1, v0 + 2, v0, v0 + 2, v0 + 3, v0, v0 + 2, v0 + 1, v0, v0 + 3, v0 + 2 });
                }
                var wm = new Mesh(); wm.SetVertices(wverts); wm.SetTriangles(wtris, 0); wm.SetUVs(0, wuv); { var wn = new System.Collections.Generic.List<Vector3>(); for (int q = 0; q < wverts.Count; q++) wn.Add(Vector3.up); wm.SetNormals(wn); } // explicit up normals (recalculated ones cancelled out on the double-sided quads -> black)
                var wgo = new GameObject("Sea", typeof(MeshFilter), typeof(MeshRenderer));
                wgo.GetComponent<MeshFilter>().sharedMesh = wm;
                var wmat = new Material(Shader.Find("BlindDriver/FlatLit")); wmat.mainTexture = Resources.Load<Texture2D>("Tex/water"); wmat.color = new Color(1.25f, 1.05f, 0.85f); wmat.SetFloat("_Emis", 0.85f); wmat.SetFloat("_TexEm", 1f); // sunset-lit sea: emissive so it never reads as a black pit
                wgo.GetComponent<MeshRenderer>().sharedMaterial = wmat;
                wgo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                wgo.transform.SetParent(root.transform, false);
            }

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
            BuildAltRoads(root.transform, roadMat, hw);
            BuildForkSigns(root.transform);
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
                var gps = Shader.Find("BlindDriver/FlatLit");
                var postMat2 = new Material(gps); postMat2.color = new Color(0.05f, 0.055f, 0.07f);
                var banMat = new Material(gps); banMat.mainTexture = Resources.Load<Texture2D>("Tex/checker"); banMat.color = Color.white;
                foreach (int side in new[]{ -1, 1 })
                {
                    var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(post.GetComponent<Collider>());
                    post.transform.position = c[si] + right * side * (hw + 0.4f) + Vector3.up * 1.9f;
                    post.transform.localScale = new Vector3(0.4f, 3.8f, 0.4f);
                    post.GetComponent<Renderer>().sharedMaterial = postMat2;
                    post.transform.SetParent(gate.transform, true);
                }
                var arch = Props.MakeModelFolder("Props/", "racearch"); // inflatable race arch (Sketchfab CC-BY: OneUpGameAssets)
                if (arch != null)
                {
                    float span = (hw + 0.9f) * 2f;
                    float asz = span / 0.2264f; // model z-span is 0.2264, base sits at y=0
                    arch.transform.position = c[si];
                    arch.transform.rotation = Quaternion.Euler(0, Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg + 90f, 0);
                    arch.transform.localScale = new Vector3(asz * 0.35f, asz, asz);
                    arch.transform.SetParent(gate.transform, true);
                    foreach (var ar in arch.GetComponentsInChildren<Renderer>()) { var am = ar.material; am.color = new Color(0.62f, 0.55f, 0.52f); } // mute the loud red
                }
                else
                {   // fallback: flat banner
                    var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(bar.GetComponent<Collider>());
                    bar.transform.position = c[si] + Vector3.up * 3.9f;
                    bar.transform.localScale = new Vector3(0.28f, 0.9f, (hw + 0.6f) * 2f);
                    bar.transform.rotation = Quaternion.LookRotation(tan);
                    bar.GetComponent<Renderer>().sharedMaterial = banMat;
                    bar.transform.SetParent(gate.transform, true);
                    var trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(trim.GetComponent<Collider>());
                    trim.transform.position = c[si] + Vector3.up * 4.42f;
                    trim.transform.localScale = new Vector3(0.3f, 0.16f, (hw + 0.6f) * 2f);
                    trim.transform.rotation = Quaternion.LookRotation(tan);
                    trim.GetComponent<Renderer>().sharedMaterial = cpMat;
                    trim.transform.SetParent(gate.transform, true);
                }
                gate.transform.SetParent(root.transform, true);
            }
            BuildZones(root.transform);
            return root;
        }
    }
}
