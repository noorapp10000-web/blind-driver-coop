using UnityEngine;

namespace BlindDriver.Game
{
    // Box car built from primitives: body, cabin, 4 wheels. Steer/spin visuals.
    public class CarVisual
    {
        public readonly GameObject root;
        readonly Transform[] wheels = new Transform[4];
        readonly Transform wheelFL, wheelFR;
        float spin;

        public CarVisual(Material body, Material dark)
        {
            root = new GameObject("Car");
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(b.GetComponent<Collider>());
            b.transform.localScale = new Vector3(1.8f, 0.55f, 3.6f);
            b.transform.position = new Vector3(0, 0.62f, 0);
            b.GetComponent<Renderer>().sharedMaterial = body;
            b.transform.SetParent(root.transform, false);

            var cab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(cab.GetComponent<Collider>());
            cab.transform.localScale = new Vector3(1.5f, 0.5f, 1.7f);
            cab.transform.position = new Vector3(0, 1.12f, -0.25f);
            cab.GetComponent<Renderer>().sharedMaterial = dark;
            cab.transform.SetParent(root.transform, false);

            wheels[0] = Wheel(dark, -0.85f, 1.15f); wheels[1] = Wheel(dark, 0.85f, 1.15f);
            wheels[2] = Wheel(dark, -0.85f, -1.15f); wheels[3] = Wheel(dark, 0.85f, -1.15f);
            wheelFL = wheels[0]; wheelFR = wheels[1];
        }

        Transform Wheel(Material m, float x, float z)
        {
            var w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(w.GetComponent<Collider>());
            w.transform.localScale = new Vector3(0.62f, 0.16f, 0.62f);
            w.transform.SetParent(root.transform, false);
            w.transform.localPosition = new Vector3(x, 0.31f, z);
            w.transform.localRotation = Quaternion.Euler(0, 0, 90);
            w.GetComponent<Renderer>().sharedMaterial = m;
            return w.transform;
        }

        public void Apply(Vector3 pos, float heading, float steer, float speed, float dt)
        {
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0, heading, 0);
            spin += speed / 0.31f * Mathf.Rad2Deg * dt;
            foreach (var w in wheels) w.localRotation = Quaternion.Euler(spin, 0, 90);
            float sy = steer * 28f;
            wheelFL.localRotation = Quaternion.Euler(spin, sy, 90);
            wheelFR.localRotation = Quaternion.Euler(spin, sy, 90);
        }
    }
}
