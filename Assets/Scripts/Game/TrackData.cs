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
        public int[] checkpointIdx;  // waypoint indices that are checkpoints (last = finish)

        public static TrackData[] Levels()
        {
            return new[]
            {
                // Level 1: gentle S-curve, wide road, few obstacles
                new TrackData{
                    name = "1", width = 7f,
                    pts = Wp((0,0),(0,30),(6,55),(18,75),(18,100),(8,125),(-8,145),(-14,170),(-8,195),(6,215),(18,235),(22,260)),
                    obstacles = Ob((10,88),(-6,158),(2,205)),
                    checkpointIdx = new[]{ 3, 6, 11 } },
                // Level 2: hairpins, narrower, more obstacles
                new TrackData{
                    name = "2", width = 5.5f,
                    pts = Wp((0,0),(0,25),(10,45),(24,55),(34,45),(38,28),(32,12),(40,-6),(56,-12),(72,-4),(80,12),(76,30),(62,40),(50,52),(52,72),(66,86),(84,92)),
                    obstacles = Ob((28,50),(36,20),(50,-9),(76,22),(54,64),(70,89)),
                    checkpointIdx = new[]{ 4, 8, 12, 16 } },
                // Level 3: tight slalom
                new TrackData{
                    name = "3", width = 4.5f,
                    pts = Wp((0,0),(0,20),(-10,34),(8,48),(-10,62),(8,76),(-10,90),(8,104),(-8,118),(0,132),(0,150),(14,164),(26,178),(24,196),(10,206),(0,220)),
                    obstacles = Ob((0,27),(-4,41),(4,55),(-4,69),(4,83),(-4,97),(2,111),(4,141),(19,171),(20,190),(6,213)),
                    checkpointIdx = new[]{ 4, 8, 12, 15 } },
            };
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
