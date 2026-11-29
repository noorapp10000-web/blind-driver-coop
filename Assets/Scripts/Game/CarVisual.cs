using UnityEngine;

namespace BlindDriver.Game
{
    // Box car built from primitives: body, cabin, 4 wheels. Steer/spin visuals.
    public class CarVisual
    {
        public readonly GameObject root;
        readonly Transform[] wheels = new Transform[4];
        readonly Transform wheelFL, wheelFR;
        readonly Transform wheelFigure, pedalsFigure;   // doughy characters, left = wheel, right = pedals
        readonly Transform steeringWheel;
        float spin;
        float wobble;
        readonly Material skinMat;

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

            skinMat = Mat(new Color(0.98f, 0.96f, 0.92f));

            // steering wheel in the cabin (left side)
            var sw = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(sw.GetComponent<Collider>());
            sw.transform.localScale = new Vector3(0.42f, 0.03f, 0.42f);
            sw.transform.SetParent(root.transform, false);
            sw.transform.localPosition = new Vector3(-0.45f, 1.05f, 0.35f);
            sw.transform.localRotation = Quaternion.Euler(70, 0, 0);
            sw.GetComponent<Renderer>().sharedMaterial = dark;
            var spoke = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(spoke.GetComponent<Collider>());
            spoke.transform.localScale = new Vector3(0.85f, 1.2f, 0.12f);
            spoke.transform.SetParent(sw.transform, false);
            spoke.transform.localPosition = Vector3.zero;
            spoke.GetComponent<Renderer>().sharedMaterial = dark;
            steeringWheel = sw.transform;

            wheelFigure = Figure(new Vector3(-0.45f, 0.95f, -0.35f));
            pedalsFigure = Figure(new Vector3(0.45f, 0.95f, -0.35f));
        }

        static Material Mat(Color c)
        {
            var m = new Material(Shader.Find("BlindDriver/FlatLit"));
            m.color = c;
            return m;
        }

        // doughy Human-Fall-Flat-ish figure: capsule body + sphere head + stub arms
        Transform Figure(Vector3 localPos)
        {
            var g = new GameObject("Figure");
            g.transform.SetParent(root.transform, false);
            g.transform.localPosition = localPos;

            var bodyT = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.Destroy(bodyT.GetComponent<Collider>());
            bodyT.transform.localScale = new Vector3(0.55f, 0.42f, 0.5f);
            bodyT.transform.SetParent(g.transform, false);
            bodyT.transform.localPosition = new Vector3(0, 0.1f, 0);
            bodyT.GetComponent<Renderer>().sharedMaterial = skinMat;

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(head.GetComponent<Collider>());
            head.transform.localScale = Vector3.one * 0.34f;
            head.transform.SetParent(g.transform, false);
            head.transform.localPosition = new Vector3(0, 0.62f, 0.05f);
            head.GetComponent<Renderer>().sharedMaterial = skinMat;

            foreach (int side in new[]{ -1, 1 })
            {
                var arm = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Object.Destroy(arm.GetComponent<Collider>());
                arm.transform.localScale = new Vector3(0.14f, 0.22f, 0.14f);
                arm.transform.SetParent(g.transform, false);
                arm.transform.localPosition = new Vector3(side * 0.33f, 0.15f, 0.25f);
                arm.transform.localRotation = Quaternion.Euler(70, 0, side * 15);
                arm.GetComponent<Renderer>().sharedMaterial = skinMat;
            }
            return g.transform;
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
            steeringWheel.localRotation = Quaternion.Euler(70, 0, 0) * Quaternion.AngleAxis(-steer * 120f, Vector3.up);

            // figures wobble with speed and steering for comedy
            wobble += dt * (3f + Mathf.Abs(speed) * 0.35f);
            float lean = steer * Mathf.Clamp01(Mathf.Abs(speed) / 10f) * 0.35f;
            float bob = Mathf.Sin(wobble) * 0.03f * Mathf.Clamp01(Mathf.Abs(speed) / 8f);
            wheelFigure.localRotation = Quaternion.Euler(0, 0, -lean * 40f);
            pedalsFigure.localRotation = Quaternion.Euler(bob * 90f, 0, -lean * 30f);
            wheelFigure.localPosition = new Vector3(-0.45f, 0.95f + bob, -0.35f);
            pedalsFigure.localPosition = new Vector3(0.45f, 0.95f + bob, -0.35f);
        }
    }
}
