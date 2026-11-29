using UnityEngine;

namespace BlindDriver.Game
{
    // A level: centerline waypoints (XZ), road width, obstacles, checkpoints.
    public class TrackData
    {
        public string name;
        public Vector2[] pts;        // centerline
        public float width;          // road width (m)
        public Vector2[] obstacles;  // obstacle centers (XZ), radius 0.8m
        public int theme;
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
            for (int i = 0; i < 3; i++) all[i] = hand[i];
            for (int i = 3; i < 12; i++) all[i] = Gen(i);
            return all;
        }

        // deterministic generator (same on both phones): seeded LCG, no UnityEngine.Random
        static TrackData Gen(int ch)
        {
            uint seed = (uint)(1234567 + ch * 7919);
            System.Func<float> rnd = () => { seed = seed * 1664525u + 1013904223u; return ((seed >> 8) & 0xFFFF) / 65535f; };
            float k = (ch - 3) / 8f;                 // 0..1 difficulty
            int n = 16 + ch * 2;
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
            int cpEvery = Mathf.Max(3, 5 - ch / 5);
            var cps = new System.Collections.Generic.List<int>();
            for (int i = cpEvery; i < n - 1; i += cpEvery) cps.Add(i);
            cps.Add(n - 1);
            var obs = new System.Collections.Generic.List<Vector2>();
            float dens = 0.30f + 0.40f * k;
            for (int i = 3; i < n - 1; i++)
            {
                if (cps.Contains(i) || cps.Contains(i + 1) || cps.Contains(i - 1)) continue;
                if (rnd() > dens) continue;
                Vector2 a = pts[i - 1], b = pts[i + 1];
                Vector2 t = (b - a).normalized;
                Vector2 right = new Vector2(t.y, -t.x);
                float side = rnd() < 0.5f ? -1f : 1f;
                obs.Add(pts[i] + right * side * width * (0.16f + 0.1f * rnd()));
            }
            return new TrackData { name = (ch + 1).ToString(), theme = ch, width = width, pts = pts, obstacles = obs.ToArray(), checkpointIdx = cps.ToArray() };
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
