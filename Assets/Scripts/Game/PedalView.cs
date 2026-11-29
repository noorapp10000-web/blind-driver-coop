using UnityEngine;

namespace BlindDriver.Game
{
    // The pedal player's whole world: a closed footwell built far above the road.
    // It contains only a floor, walls, the gas and brake pedals and a foot, so the road can never be seen.
    public class PedalView
    {
        public readonly GameObject root;
        public readonly Vector3 camPos, camLook;
        readonly Transform brake, gas, foot, shin;
        float footX, footY, footZ;

        static Material Mat(Color c) { var m = new Material(Shader.Find("BlindDriver/FlatLit")); m.color = c; return m; }
        static Transform Prim(PrimitiveType t, Transform p, Vector3 pos, Vector3 sc, Material m)
        {
            var g = GameObject.CreatePrimitive(t);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(p, false); g.transform.localPosition = pos; g.transform.localScale = sc;
            g.GetComponent<Renderer>().sharedMaterial = m; return g.transform;
        }

        public PedalView()
        {
            root = new GameObject("PedalView");
            root.transform.position = new Vector3(0, 600, 0);
            var r = root.transform;
            var wall = Mat(new Color(0.3f, 0.3f, 0.38f));
            var carpet = Mat(new Color(0.4f, 0.37f, 0.42f));
            Prim(PrimitiveType.Cube, r, new Vector3(0, 2.5f, 0), new Vector3(12, 6, 12), wall);          // room (Cull Off shader, seen from inside)
            Prim(PrimitiveType.Cube, r, new Vector3(0, -0.05f, 0.8f), new Vector3(5, 0.1f, 4), carpet);  // floor
            Prim(PrimitiveType.Cube, r, new Vector3(0, 0.9f, 2.7f), new Vector3(5, 2.2f, 0.2f), Mat(new Color(0.1f, 0.1f, 0.12f)));
            Prim(PrimitiveType.Cube, r, new Vector3(-1.6f, 0.6f, 1.1f), new Vector3(0.2f, 1.2f, 3f), Mat(new Color(0.3f, 0.3f, 0.34f)));
            Prim(PrimitiveType.Cube, r, new Vector3(1.6f, 0.6f, 1.1f), new Vector3(0.2f, 1.2f, 3f), Mat(new Color(0.3f, 0.3f, 0.34f)));
            var lg = new GameObject("PedalLight"); lg.transform.SetParent(r, false); lg.transform.localPosition = new Vector3(0, 2.8f, 0.2f);
            var li = lg.AddComponent<Light>(); li.type = LightType.Point; li.range = 14; li.intensity = 1.6f;
            var metal = Mat(new Color(0.65f, 0.67f, 0.7f));
            var red = Mat(new Color(0.85f, 0.12f, 0.12f));
            var dark = Mat(new Color(0.12f, 0.12f, 0.14f));
            // pedals: arms + pads
            Prim(PrimitiveType.Cube, r, new Vector3(-0.7f, 0.6f, 1.9f), new Vector3(0.1f, 0.1f, 1.8f), metal).localRotation = Quaternion.Euler(-20, 0, 0);
            Prim(PrimitiveType.Cube, r, new Vector3(0.7f, 0.6f, 1.9f), new Vector3(0.1f, 0.1f, 1.8f), metal).localRotation = Quaternion.Euler(-20, 0, 0);
            var bp = new GameObject("BrakePivot").transform; bp.SetParent(r, false); bp.localPosition = new Vector3(-0.7f, 0.15f, 1.1f);
            brake = bp;
            Prim(PrimitiveType.Cube, bp, new Vector3(0, 0.12f, 0), new Vector3(0.62f, 0.1f, 0.42f), red);
            Prim(PrimitiveType.Cube, bp, new Vector3(0, 0.18f, 0), new Vector3(0.5f, 0.03f, 0.3f), Mat(new Color(1f, 0.4f, 0.4f)));
            var gp = new GameObject("GasPivot").transform; gp.SetParent(r, false); gp.localPosition = new Vector3(0.7f, 0.15f, 1.15f);
            gas = gp;
            Prim(PrimitiveType.Cube, gp, new Vector3(0, 0.12f, 0), new Vector3(0.36f, 0.1f, 0.7f), dark);
            Prim(PrimitiveType.Cube, gp, new Vector3(0, 0.18f, 0), new Vector3(0.28f, 0.03f, 0.6f), Mat(new Color(0.2f, 0.85f, 0.3f)));
            // foot + shin
            var shoeMat = Mat(new Color(0.95f, 0.95f, 0.95f));
            var sole = Mat(new Color(0.1f, 0.1f, 0.12f));
            var jeans = Mat(new Color(0.2f, 0.3f, 0.7f));
            var f = new GameObject("Foot").transform; f.SetParent(r, false); foot = f;
            Prim(PrimitiveType.Cube, f, new Vector3(0, 0, 0.25f), new Vector3(0.42f, 0.2f, 0.7f), shoeMat);
            Prim(PrimitiveType.Sphere, f, new Vector3(0, 0.02f, 0.62f), new Vector3(0.42f, 0.26f, 0.3f), shoeMat);
            Prim(PrimitiveType.Cube, f, new Vector3(0, -0.12f, 0.25f), new Vector3(0.44f, 0.05f, 0.72f), sole);
            var sh = Prim(PrimitiveType.Capsule, f, new Vector3(0, 0.55f, -0.15f), new Vector3(0.34f, 0.7f, 0.34f), jeans);
            sh.localRotation = Quaternion.Euler(-25, 0, 0);
            shin = sh;
            footX = 0; footY = 0.7f; footZ = 0.9f;
            camPos = r.position + new Vector3(0, 2.1f, -1.6f);
            camLook = r.position + new Vector3(0, 0.1f, 1.3f);
        }

        public void Apply(float gasIn, float brakeIn, float dt)
        {
            float tx = brakeIn > 0.1f ? -0.7f : (gasIn > 0.1f ? 0.7f : footX * 0.9f);
            float ty = (brakeIn > 0.1f || gasIn > 0.1f) ? 0.38f : 0.7f;
            float tz = brakeIn > 0.1f ? 0.95f : (gasIn > 0.1f ? 0.85f : 0.9f);
            footX = Mathf.Lerp(footX, tx, 1f - Mathf.Exp(-14f * dt));
            footY = Mathf.Lerp(footY, ty, 1f - Mathf.Exp(-14f * dt));
            footZ = Mathf.Lerp(footZ, tz, 1f - Mathf.Exp(-14f * dt));
            foot.localPosition = new Vector3(footX, footY, footZ);
            foot.localRotation = Quaternion.Euler(((brakeIn > 0.1f || gasIn > 0.1f) ? 10f : -12f), 0, 0);
            brake.localRotation = Quaternion.Euler(brakeIn * 16f, 0, 0);
            gas.localRotation = Quaternion.Euler(gasIn * 16f, 0, 0);
        }
    }
}
