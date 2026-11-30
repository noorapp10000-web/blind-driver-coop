using UnityEngine;

namespace BlindDriver.Game
{
    // A level: centerline waypoints (XZ), road width, obstacles, checkpoints.
    [System.Serializable]
    public class Mover { public int kind; public int sub; public float s; public float amp; public float speed; public float phase; public int lane; }

    [System.Serializable]
    public class Zone { public int kind; public float f; public float len; }   // kind 0 sand, 1 ice, 2 boost, 3 stop line; f = fraction of track length

    [System.Serializable]
    public class Fork { public int a, b; public float shift; }

    public class TrackData
    {
        public Fork[] forks;
        public bool forkBuilt;
        public Zone[] zones;
        public string name;
        public Vector2[] pts;        // centerline
        public float width;          // road width (m)
        public Vector2[] obstacles;  // obstacle centers (XZ), radius 0.8m
        public int theme;
        public int[] otype;          // per obstacle: Props.Drum.. (null = all drums)
        public Mover[] movers;       // moving hazards (cars, animals, pedestrians, gates)
        public int[] checkpointIdx;  // waypoint indices that are checkpoints (last = finish)

        public static TrackData[] Levels()
        {
            var hand = new[]
            {
                // Level 1: gentle S-curve, wide road, few obstacles
                new TrackData{
                    name = "1", width = 7f,
                    pts = Wp((0,0),(0,30),(6,55),(18,75),(18,100),(8,125),(-8,145),(-14,170),(-8,195),(6,215),(18,235),(22,260)),
                    obstacles = Ob((10,88),(-6,158),(2,205)),
                    checkpointIdx = new[]{ 3, 6, 11 } },
                // Level 2: hairpins, narrower, more obstacles
                new TrackData{
                    name = "2", theme = 1, width = 5.5f,
                    pts = Wp((0,0),(0,25),(10,45),(24,55),(34,45),(38,28),(32,12),(40,-6),(56,-12),(72,-4),(80,12),(76,30),(62,40),(50,52),(52,72),(66,86),(84,92)),
                    obstacles = Ob((28,50),(36,20),(50,-9),(76,22),(54,64),(70,89)),
                    checkpointIdx = new[]{ 4, 8, 12, 16 } },
                // Level 3: tight slalom
                new TrackData{
                    name = "3", theme = 2, width = 4.5f,
                    pts = Wp((0,0),(0,20),(-10,34),(8,48),(-10,62),(8,76),(-10,90),(8,104),(-8,118),(0,132),(0,150),(14,164),(26,178),(24,196),(10,206),(0,220)),
                    obstacles = Ob((0,27),(-4,41),(4,55),(-4,69),(4,83),(-4,97),(2,111),(4,141),(19,171),(20,190),(6,213)),
                    checkpointIdx = new[]{ 4, 8, 12, 15 } },
            };
            var all = new TrackData[12];
            for (int i = 0; i < 3; i++)
            {
                all[i] = hand[i];
                {
                    var hp = hand[i].pts; float sc = 1.7f;
                    for (int q = 0; q < hp.Length; q++) hp[q] *= sc;
                    var ol = new System.Collections.Generic.List<Vector2>();
                    foreach (var o0 in hand[i].obstacles) ol.Add(o0 * sc);
                    for (int q = 2; q < hp.Length - 1; q++)
                    {
                        bool nearCp = false;
                        foreach (int ci in hand[i].checkpointIdx) if (Mathf.Abs(ci - q) <= 1) nearCp = true;
                        if (nearCp || (q % 2) == 0) continue;
                        Vector2 tt0 = (hp[q + 1] - hp[q - 1]).normalized; Vector2 rr0 = new Vector2(tt0.y, -tt0.x);
                        ol.Add(hp[q] + rr0 * ((q % 4 == 1) ? -1f : 1f) * hand[i].width * 0.2f);
                    }
                    hand[i].obstacles = ol.ToArray();
                }
                all[i].movers = Gen(i).movers;
                all[i].zones = Gen(i).zones;
                foreach (var mm in all[i].movers) if (mm.kind != 1 && mm.kind < 5) mm.amp = hand[i].width * 0.46f;
                all[i].otype = new int[hand[i].obstacles.Length];
                for (int j = 0; j < all[i].otype.Length; j++) all[i].otype[j] = POOL[i][j % POOL[i].Length];
            }
            for (int i = 3; i < 12; i++) all[i] = Gen(i);
            return all;
        }

        static readonly int[][] POOL = {
                new[]{0,1,2,5},        // 1 Cairo
                new[]{5,4,6,9,3},      // 2 desert
                new[]{1,2,3,6,7},      // 3 snow (hand-made)
                new[]{8,4,1,5,6},      // 4 countryside
                new[]{3,5,6,9,4},      // 5 forest
                new[]{9,2,7,1,3},      // 6 mountain
                new[]{5,0,7,4,1},      // 7 old town
                new[]{1,4,2,6,0},      // 8 coast
                new[]{7,1,2,0,3},      // 9 night city
                new[]{9,6,3,9,4},      // 10 volcano
                new[]{3,4,1,6,2},      // 11 frozen
                new[]{0,1,2,3,4,5,6,7,8,9} // 12 final
            };

        // deterministic generator (same on both phones): seeded LCG, no UnityEngine.Random
        static TrackData Gen(int ch)
        {
            uint seed = (uint)(1234567 + ch * 7919);
            System.Func<float> rnd = () => { seed = seed * 1664525u + 1013904223u; return ((seed >> 8) & 0xFFFF) / 65535f; };
            float k = Mathf.Clamp01(ch / 11f);                       // 0..1 difficulty
            int n = 34 + ch * 4;
            float step = 17f - 3f * k;
            float amp = 22f + 26f * k;               // degrees per step
            float width = 6.4f - 2.0f * k;
            var pts = new Vector2[n];
            float x = 0, z = 0, h = 0, dh = 0;
            pts[0] = new Vector2(0, 0);
            pts[1] = new Vector2(0, 22);
            x = 0; z = 22;
            for (int i = 2; i < n; i++)
            {
                dh = dh * 0.55f + (rnd() - 0.5f) * 2f * amp * 0.9f;
                h += dh - h * 0.22f;
                h = Mathf.Clamp(h, -78f, 78f);
                float r = h * Mathf.Deg2Rad;
                x += Mathf.Sin(r) * step; z += Mathf.Cos(r) * step;
                pts[i] = new Vector2(x, z);
            }
            int cpEvery = Mathf.Max(7, 10 - ch / 3);
            var cps = new System.Collections.Generic.List<int>();
            for (int i = cpEvery; i < n - 1; i += cpEvery) cps.Add(i);
            cps.Add(n - 1);
            var forkL = new System.Collections.Generic.List<Fork>();
            if (ch >= 3 && cps.Count >= 4)
            {
                int nf = ch >= 7 ? 2 : 1;
                for (int q = 0; q < nf; q++)
                {
                    int j = q == 0 ? (cps.Count - 1) / 3 : (2 * (cps.Count - 1)) / 3;
                    if (j + 1 >= cps.Count) continue;
                    int fa0 = cps[j] + 1, fb0 = cps[j + 1] - 1;
                    if (fb0 - fa0 >= 5) forkL.Add(new Fork { a = fa0, b = fb0, shift = 7.5f });
                }
            }
            System.Func<int, bool> inFork = wi => { foreach (var fk in forkL) if (wi >= fk.a - 1 && wi <= fk.b + 1) return true; return false; };
            var obs = new System.Collections.Generic.List<Vector2>();
            float dens = 0.30f + 0.40f * k;
            for (int i = 3; i < n - 1; i++)
            {
                if (cps.Contains(i) || cps.Contains(i + 1) || cps.Contains(i - 1) || inFork(i)) continue;
                if (rnd() > dens) continue;
                Vector2 a = pts[i - 1], b = pts[i + 1];
                Vector2 t = (b - a).normalized;
                Vector2 right = new Vector2(t.y, -t.x);
                float side = rnd() < 0.5f ? -1f : 1f;
                obs.Add(pts[i] + right * side * width * (0.16f + 0.1f * rnd()));
            }
            // obstacle kinds per chapter, then moving hazards
            var types = new int[obs.Count];
            for (int i = 0; i < types.Length; i++) types[i] = POOL[ch][(int)(rnd() * POOL[ch].Length) % POOL[ch].Length];
            var mv = new System.Collections.Generic.List<Mover>();
            int[][] mpool = {
                new[]{0}, new[]{2}, new[]{1}, new[]{2,0}, new[]{2}, new[]{1}, new[]{3,0,2}, new[]{0,1}, new[]{1,0,3}, new[]{0}, new[]{1}, new[]{0,1,2,3,4}
            };
            int cnt = Mathf.RoundToInt(2 + 5 * k);
            for (int j = 0; j < cnt; j++)
            {
                float fs = (j + 0.5f + (rnd() - 0.5f) * 0.4f) / cnt;
                fs = 0.1f + fs * 0.8f;
                int kind = mpool[ch][(int)(rnd() * mpool[ch].Length) % mpool[ch].Length];
                mv.Add(new Mover { kind = kind, sub = (int)(rnd() * 3f), s = fs, amp = kind == 1 ? 90f : width * 0.46f, speed = kind == 1 ? 11f + 6f * k : (kind == 3 ? 1.1f : 0.8f + rnd() * 0.5f), phase = rnd() * 6.28f });
            }
            // timed set pieces: hammer, fan, crusher, spinning bar (pair must wait for the right moment)
            {
                int[][] hpool = { new[]{7}, new[]{5,7}, new[]{8}, new[]{5,6}, new[]{8,7}, new[]{6,5}, new[]{7,8,5}, new[]{6,8}, new[]{5,7,6}, new[]{8,5,6}, new[]{5,6,7,8}, new[]{5,6,7,8} };
                int hc = 2 + Mathf.RoundToInt(4f * k);
                for (int j = 0; j < hc; j++)
                {
                    float fs = 0.1f + (j + 0.5f) / hc * 0.8f + 0.5f / hc * 0.3f;
                    int hk = hpool[ch][(int)(rnd() * hpool[ch].Length) % hpool[ch].Length];
                    var hm = new Mover { kind = hk, sub = (int)(rnd() * 4f), s = Mathf.Min(0.95f, fs), phase = rnd() };
                    if (hk == 5) { hm.amp = Mathf.Min(3.8f, width * 0.55f); hm.speed = 1.0f + 0.5f * rnd() + 0.4f * k; }
                    else if (hk == 6) { hm.speed = (rnd() < 0.5f ? -1f : 1f) * (1.6f + 0.8f * k); }
                    else if (hk == 8) { hm.speed = (rnd() < 0.5f ? -1f : 1f) * (1.1f + 0.7f * k); }
                    mv.Add(hm);
                }
            }
            // road hazards: sand, ice, boost pads, stop lines
            int[][] zpool = { new[]{2,3}, new[]{0,2}, new[]{1,3}, new[]{0,3}, new[]{3,2}, new[]{1,3}, new[]{3,0}, new[]{0,2}, new[]{3,2}, new[]{0,3}, new[]{1,1,3}, new[]{0,1,2,3} };
            var zl = new System.Collections.Generic.List<Zone>();
            int zc = 2 + Mathf.RoundToInt(3f * k);
            for (int j = 0; j < zc; j++)
            {
                float f = 0.1f + (j + 0.5f) / zc * 0.8f + (rnd() - 0.5f) * 0.05f;
                int zk = zpool[ch][(int)(rnd() * zpool[ch].Length) % zpool[ch].Length];
                zl.Add(new Zone { kind = zk, f = f, len = zk == 0 ? 24f : zk == 1 ? 28f : zk == 2 ? 9f : 1.6f });
            }
            // keep the fork regions clear of normal movers and zones, then add lane-specific hazards
            if (forkL.Count > 0)
            {
                System.Func<float, bool> fracIn = fr => { foreach (var fk in forkL) if (fr >= (fk.a - 1f) / (n - 1) && fr <= (fk.b + 1f) / (n - 1)) return true; return false; };
                mv.RemoveAll(m0 => fracIn(m0.s));
                zl.RemoveAll(z0 => fracIn(z0.f) || fracIn(z0.f + z0.len / 300f));
                for (int q = 0; q < forkL.Count; q++)
                {
                    float fa = (forkL[q].a + 0.5f) / (n - 1), fb = (forkL[q].b - 0.5f) / (n - 1);
                    // main (left) route: hammer then crusher. alt (right) route: spinning bar then fan.
                    mv.Add(new Mover { kind = 5, s = fa + (fb - fa) * 0.32f, lane = 0, amp = Mathf.Min(3.8f, width * 0.55f), speed = 1.2f + 0.4f * k, phase = rnd() });
                    mv.Add(new Mover { kind = 7, s = fa + (fb - fa) * 0.68f, lane = 0, phase = rnd() });
                    mv.Add(new Mover { kind = 8, s = fa + (fb - fa) * 0.32f, lane = q + 1, speed = (rnd() < 0.5f ? -1f : 1f) * (1.2f + 0.6f * k), phase = rnd() });
                    mv.Add(new Mover { kind = 6, s = fa + (fb - fa) * 0.68f, lane = q + 1, sub = (int)(rnd() * 4f), speed = (rnd() < 0.5f ? -1f : 1f) * (1.8f + 0.8f * k), phase = rnd() });
                }
            }
            return new TrackData { forks = forkL.ToArray(), name = (ch + 1).ToString(), theme = ch, width = width, pts = pts, obstacles = obs.ToArray(), otype = types, movers = mv.ToArray(), zones = zl.ToArray(), checkpointIdx = cps.ToArray() };
        }

        static Vector2[] Wp(params (float x, float z)[] a)
        {
            var r = new Vector2[a.Length];
            for (int i = 0; i < a.Length; i++) r[i] = new Vector2(a[i].x, a[i].z);
            return r;
        }
        static Vector2[] Ob(params (float x, float z)[] a) => Wp(a);
    }
}
