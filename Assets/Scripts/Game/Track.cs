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

        // ---------- visuals ----------
        public GameObject BuildVisual(Material roadMat, Material groundMat, Material obMat, Material cpMat)
        {
            var root = new GameObject("Track");

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Object.Destroy(ground.GetComponent<Collider>());
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(40, 1, 40);
            ground.transform.position = new Vector3(20, -0.05f, 100);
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
                uvs.Add(new Vector2(0, cum[i] / 8f)); uvs.Add(new Vector2(1, cum[i] / 8f));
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
