using UnityEngine;

namespace BlindDriver.Game
{
    // Open-top cartoon car built from primitives, with two floppy passengers:
    // left seat = steers (hands on the wheel), right seat = pedals (feet on gas/brake).
    public class CarVisual
    {
        public readonly GameObject root;
        // set by the game each frame (0..1) so the pedals and feet animate
        public float gasInput, brakeInput;

        readonly Transform[] wheels = new Transform[4];
        readonly Transform wheelFL, wheelFR;
        readonly Transform wheelFigure, pedalsFigure;
        readonly Transform steeringPivot;
        readonly Transform gasPedal, brakePedal;
        readonly Material skinMat, shirtBlue, shirtOrange, darkMat, whiteMat, blackMat;
        float spin, wobble;

        // Kenney Car Kit (CC0) models. name, length, clipHeight (above ground, cuts roof off), cabinZ shift
        public struct VehicleDef { public string name, label; public float length, clip, cabinZ; public VehicleDef(string n, string l, float len, float clip, float cz) { name = n; label = l; length = len; this.clip = clip; cabinZ = cz; } }
        public static readonly VehicleDef[] Vehicles = {
            new VehicleDef("sedan", "Sedan", 4.3f, 0.95f, 0f),
            new VehicleDef("taxi", "Taxi", 4.3f, 0.95f, 0f),
            new VehicleDef("suv", "SUV", 4.5f, 1.05f, 0f),
            new VehicleDef("truck-flat", "Pickup", 4.8f, 1.0f, 0f),
            new VehicleDef("race", "Race", 4.2f, 1.2f, 0f),
            new VehicleDef("tractor", "Tractor", 4.4f, 1.6f, 0f),
            new VehicleDef("police", "Police", 4.4f, 0.95f, 0f),
            new VehicleDef("van", "Van", 4.6f, 1.05f, 0f),
            new VehicleDef("firetruck", "Fire truck", 5.8f, 1.3f, 0f),
            new VehicleDef("ambulance", "Ambulance", 5.2f, 1.2f, 0f),
        };
        Material kenneyMat;
        float clipH = 10000f;
        Transform[] kWheels = new Transform[4];
        Quaternion[] kWheelBase = new Quaternion[4];
        bool kenney;

        // limbs: capsule transforms updated every frame
        Transform wThighL, wShinL, wThighR, wShinR, wUpL, wForeL, wUpR, wForeR;
        Transform pThighL, pShinL, pThighR, pShinR, pUpL, pForeL, pUpR, pForeR;

        static Material Mat(Color c)
        {
            var m = new Material(Shader.Find("BlindDriver/FlatLit"));
            m.color = c;
            return m;
        }

        static Transform Prim(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(t);
            var col = g.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g.transform;
        }

        static Transform Limb(Transform parent, Material m)
        {
            return Prim(PrimitiveType.Capsule, parent, Vector3.zero, Vector3.one * 0.1f, m);
        }

        // stretch a capsule between two points in the parent's local space
        static void Place(Transform t, Vector3 a, Vector3 b, float radius)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.001f) return;
            t.localPosition = (a + b) * 0.5f;
            t.localRotation = Quaternion.FromToRotation(Vector3.up, d);
            t.localScale = new Vector3(radius * 2f, len * 0.5f, radius * 2f);
        }

        public CarVisual(Material body, Material dark, int vehicle = -1)
        {
            darkMat = dark;
            skinMat = Mat(new Color(0.98f, 0.84f, 0.72f));
            shirtBlue = Mat(new Color(0.2f, 0.45f, 0.95f));
            shirtOrange = Mat(new Color(1f, 0.55f, 0.1f));
            whiteMat = Mat(Color.white);
            blackMat = Mat(new Color(0.05f, 0.05f, 0.05f));
            var seatMat = Mat(new Color(0.22f, 0.2f, 0.24f));
            var chrome = Mat(new Color(0.8f, 0.82f, 0.85f));
            var lampY = Mat(new Color(1f, 0.95f, 0.5f));
            var lampR = Mat(new Color(0.9f, 0.1f, 0.1f));
            var glass = Mat(new Color(0.6f, 0.8f, 0.95f));
            var trim = Mat(new Color(0.95f, 0.95f, 0.95f));

            root = new GameObject("Car");
            var r = root.transform;

            if (vehicle >= 0) TryLoadKenney(r, Vehicles[vehicle % Vehicles.Length]);
            if (!kenney) {
            // chassis, hood, trunk, door panels, bumpers
            Prim(PrimitiveType.Cube, r, new Vector3(0, 0.5f, 0), new Vector3(1.9f, 0.35f, 4.1f), body);
            Prim(PrimitiveType.Cube, r, new Vector3(0, 0.78f, 1.45f), new Vector3(1.8f, 0.3f, 1.25f), body);
            Prim(PrimitiveType.Cube, r, new Vector3(0, 0.78f, -1.55f), new Vector3(1.8f, 0.3f, 0.95f), body);
            Prim(PrimitiveType.Cube, r, new Vector3(-0.93f, 0.85f, -0.1f), new Vector3(0.14f, 0.5f, 1.9f), body);
            Prim(PrimitiveType.Cube, r, new Vector3(0.93f, 0.85f, -0.1f), new Vector3(0.14f, 0.5f, 1.9f), body);
            Prim(PrimitiveType.Cube, r, new Vector3(0, 0.38f, 2.12f), new Vector3(1.95f, 0.22f, 0.18f), dark);
            Prim(PrimitiveType.Cube, r, new Vector3(0, 0.38f, -2.12f), new Vector3(1.95f, 0.22f, 0.18f), dark);
            // racing stripe
            Prim(PrimitiveType.Cube, r, new Vector3(0, 0.95f, 1.45f), new Vector3(0.35f, 0.02f, 1.2f), trim);
            // floor inside
            Prim(PrimitiveType.Cube, r, new Vector3(0, 0.62f, -0.1f), new Vector3(1.6f, 0.05f, 1.9f), dark);
            // headlights, tail lights, grille
            Prim(PrimitiveType.Sphere, r, new Vector3(-0.6f, 0.82f, 2.04f), new Vector3(0.3f, 0.3f, 0.2f), lampY);
            Prim(PrimitiveType.Sphere, r, new Vector3(0.6f, 0.82f, 2.04f), new Vector3(0.3f, 0.3f, 0.2f), lampY);
            Prim(PrimitiveType.Cube, r, new Vector3(0, 0.72f, 2.08f), new Vector3(0.7f, 0.2f, 0.06f), chrome);
            Prim(PrimitiveType.Cube, r, new Vector3(-0.6f, 0.85f, -2.06f), new Vector3(0.3f, 0.14f, 0.06f), lampR);
            Prim(PrimitiveType.Cube, r, new Vector3(0.6f, 0.85f, -2.06f), new Vector3(0.3f, 0.14f, 0.06f), lampR);
            // windshield frame + glass
            Prim(PrimitiveType.Cube, r, new Vector3(-0.88f, 1.2f, 0.85f), new Vector3(0.08f, 0.7f, 0.08f), chrome).localRotation = Quaternion.Euler(-25, 0, 0);
            Prim(PrimitiveType.Cube, r, new Vector3(0.88f, 1.2f, 0.85f), new Vector3(0.08f, 0.7f, 0.08f), chrome).localRotation = Quaternion.Euler(-25, 0, 0);
            Prim(PrimitiveType.Cube, r, new Vector3(0, 1.52f, 0.72f), new Vector3(1.84f, 0.07f, 0.07f), chrome);
            Prim(PrimitiveType.Cube, r, new Vector3(0, 1.2f, 0.85f), new Vector3(1.7f, 0.62f, 0.02f), glass).localRotation = Quaternion.Euler(-25, 0, 0);
            // roll bar behind seats
            Prim(PrimitiveType.Cube, r, new Vector3(0, 1.28f, -0.78f), new Vector3(1.75f, 0.07f, 0.07f), chrome);
            Prim(PrimitiveType.Cube, r, new Vector3(-0.8f, 1.05f, -0.78f), new Vector3(0.07f, 0.5f, 0.07f), chrome);
            Prim(PrimitiveType.Cube, r, new Vector3(0.8f, 1.05f, -0.78f), new Vector3(0.07f, 0.5f, 0.07f), chrome);
            } // end primitive body
            // dashboard
            Prim(PrimitiveType.Cube, r, new Vector3(0, 0.98f, 0.8f), new Vector3(1.7f, 0.28f, 0.3f), dark);
            Prim(PrimitiveType.Cube, r, new Vector3(-0.45f, 1.16f, 0.82f), new Vector3(0.45f, 0.14f, 0.06f), glass);
            // seats
            foreach (int s in new[] { -1, 1 })
            {
                Prim(PrimitiveType.Cube, r, new Vector3(s * 0.45f, 0.72f, -0.25f), new Vector3(0.62f, 0.14f, 0.62f), seatMat);
                Prim(PrimitiveType.Cube, r, new Vector3(s * 0.45f, 1.0f, -0.58f), new Vector3(0.62f, 0.55f, 0.12f), seatMat);
            }

            if (!kenney) {
            wheels[0] = Wheel(dark, chrome, -0.98f, 1.3f); wheels[1] = Wheel(dark, chrome, 0.98f, 1.3f);
            wheels[2] = Wheel(dark, chrome, -0.98f, -1.3f); wheels[3] = Wheel(dark, chrome, 0.98f, -1.3f);
            wheelFL = wheels[0]; wheelFR = wheels[1];
            }

            // steering wheel: ring of cubes + spokes, in a tilted pivot
            var sp = new GameObject("SteeringPivot");
            sp.transform.SetParent(r, false);
            sp.transform.localPosition = new Vector3(-0.45f, 1.18f, 0.5f);
            steeringPivot = sp.transform;
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f;
                var seg = Prim(PrimitiveType.Cube, steeringPivot, new Vector3(Mathf.Cos(a) * 0.24f, Mathf.Sin(a) * 0.24f, 0), new Vector3(0.12f, 0.07f, 0.07f), dark);
                seg.localRotation = Quaternion.Euler(0, 0, a * Mathf.Rad2Deg + 90f);
            }
            Prim(PrimitiveType.Cube, steeringPivot, Vector3.zero, new Vector3(0.48f, 0.05f, 0.05f), dark);
            Prim(PrimitiveType.Cube, steeringPivot, new Vector3(0, -0.12f, 0), new Vector3(0.05f, 0.24f, 0.05f), dark);
            Prim(PrimitiveType.Sphere, steeringPivot, Vector3.zero, new Vector3(0.14f, 0.14f, 0.1f), Mat(new Color(0.9f, 0.7f, 0.1f)));
            steeringPivot.localRotation = Quaternion.Euler(-20, 0, 0);

            // pedals on the floor under the right seat
            brakePedal = Prim(PrimitiveType.Cube, r, new Vector3(0.28f, 0.7f, 0.58f), new Vector3(0.2f, 0.04f, 0.2f), Mat(new Color(0.85f, 0.1f, 0.1f)));
            gasPedal = Prim(PrimitiveType.Cube, r, new Vector3(0.62f, 0.7f, 0.58f), new Vector3(0.13f, 0.04f, 0.28f), Mat(new Color(0.2f, 0.2f, 0.22f)));
            brakePedal.localRotation = Quaternion.Euler(-35, 0, 0);
            gasPedal.localRotation = Quaternion.Euler(-35, 0, 0);

            wheelFigure = Figure(new Vector3(-0.45f, 0.82f, -0.28f), shirtBlue, new Color(0.35f, 0.2f, 0.1f),
                out wUpL, out wForeL, out wUpR, out wForeR, out wThighL, out wShinL, out wThighR, out wShinR);
            pedalsFigure = Figure(new Vector3(0.45f, 0.82f, -0.28f), shirtOrange, new Color(1f, 0.35f, 0.1f),
                out pUpL, out pForeL, out pUpR, out pForeR, out pThighL, out pShinL, out pThighR, out pShinR);
        }

        void TryLoadKenney(Transform r, VehicleDef def)
        {
            var prefab = Resources.Load<GameObject>("Cars/" + def.name);
            if (prefab == null) { Debug.Log("BD-DEMO model missing " + def.name); return; }
            var tex = Resources.Load<Texture2D>("Cars/Textures/colormap");
            if (tex != null) tex.filterMode = FilterMode.Point;
            kenneyMat = new Material(Shader.Find("BlindDriver/FlatLit"));
            if (tex != null) kenneyMat.SetTexture("_MainTex", tex);
            var holder = new GameObject("Body").transform;
            holder.SetParent(r, false);
            var inst = Object.Instantiate(prefab, holder);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            foreach (var rd in inst.GetComponentsInChildren<Renderer>())
            {
                var mats = new Material[rd.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = kenneyMat;
                rd.sharedMaterials = mats;
            }
            // fit: length along z
            var b = new Bounds(inst.transform.position, Vector3.zero);
            foreach (var rd in inst.GetComponentsInChildren<Renderer>()) b.Encapsulate(rd.bounds);
            float sc = def.length / Mathf.Max(b.size.z, 0.01f);
            Debug.Log("BD-DEMO model " + def.name + " size " + b.size + " scale " + sc);
            holder.localScale = Vector3.one * sc;
            holder.localPosition = new Vector3(0, -b.min.y * sc + 0.0f, 0);
            string[] wn = { "wheel-front-left", "wheel-front-right", "wheel-back-left", "wheel-back-right" };
            foreach (var t in inst.GetComponentsInChildren<Transform>())
                for (int i = 0; i < 4; i++)
                    if (t.name == wn[i]) { kWheels[i] = t; kWheelBase[i] = t.localRotation; }
            clipH = def.clip;
            kenney = true;
        }

        Transform Wheel(Material tyre, Material rim, float x, float z)
        {
            var hub = new GameObject("Wheel").transform;
            hub.SetParent(root.transform, false);
            hub.localPosition = new Vector3(x, 0.4f, z);
            var w = Prim(PrimitiveType.Cylinder, hub, Vector3.zero, new Vector3(0.8f, 0.2f, 0.8f), tyre);
            w.localRotation = Quaternion.Euler(0, 0, 90);
            var cap = Prim(PrimitiveType.Cylinder, hub, new Vector3(Mathf.Sign(x) * 0.1f, 0, 0), new Vector3(0.42f, 0.22f, 0.42f), rim);
            cap.localRotation = Quaternion.Euler(0, 0, 90);
            // a bar on the rim so the wheel visibly spins
            Prim(PrimitiveType.Cube, hub, new Vector3(Mathf.Sign(x) * 0.2f, 0, 0), new Vector3(0.04f, 0.5f, 0.1f), tyre);
            return hub;
        }

        // Human-Fall-Flat-ish: big round head with face, soft torso, floppy limbs
        Transform Figure(Vector3 pos, Material shirt, Color hairColor,
            out Transform upL, out Transform foreL, out Transform upR, out Transform foreR,
            out Transform thighL, out Transform shinL, out Transform thighR, out Transform shinR)
        {
            var g = new GameObject("Figure").transform;
            g.SetParent(root.transform, false);
            g.localPosition = pos;

            Prim(PrimitiveType.Capsule, g, new Vector3(0, 0.34f, 0), new Vector3(0.5f, 0.32f, 0.36f), shirt);
            Prim(PrimitiveType.Sphere, g, new Vector3(0, 0.02f, 0), new Vector3(0.46f, 0.26f, 0.34f), Mat(new Color(0.25f, 0.28f, 0.45f)));
            Prim(PrimitiveType.Sphere, g, new Vector3(0, 0.88f, 0.02f), Vector3.one * 0.46f, skinMat);
            // hair/cap
            Prim(PrimitiveType.Sphere, g, new Vector3(0, 1.02f, -0.02f), new Vector3(0.47f, 0.2f, 0.47f), Mat(hairColor));
            // face
            foreach (int s in new[] { -1, 1 })
            {
                Prim(PrimitiveType.Sphere, g, new Vector3(s * 0.095f, 0.92f, 0.185f), Vector3.one * 0.115f, whiteMat);
                Prim(PrimitiveType.Sphere, g, new Vector3(s * 0.095f, 0.92f, 0.235f), Vector3.one * 0.055f, blackMat);
            }
            Prim(PrimitiveType.Sphere, g, new Vector3(0, 0.8f, 0.205f), new Vector3(0.14f, 0.05f, 0.05f), Mat(new Color(0.55f, 0.15f, 0.15f)));

            upL = Limb(g, shirt); foreL = Limb(g, skinMat);
            upR = Limb(g, shirt); foreR = Limb(g, skinMat);
            thighL = Limb(g, Mat(new Color(0.25f, 0.28f, 0.45f))); shinL = Limb(g, Mat(new Color(0.25f, 0.28f, 0.45f)));
            thighR = Limb(g, Mat(new Color(0.25f, 0.28f, 0.45f))); shinR = Limb(g, Mat(new Color(0.25f, 0.28f, 0.45f)));
            return g;
        }

        static void Arm(Transform fig, Transform up, Transform fore, float side, Vector3 hand, float sag)
        {
            Vector3 shoulder = new Vector3(side * 0.28f, 0.5f, 0.02f);
            Vector3 elbow = (shoulder + hand) * 0.5f + new Vector3(side * 0.1f, -0.1f - sag, -0.02f);
            Place(up, shoulder, elbow, 0.07f);
            Place(fore, elbow, hand, 0.06f);
        }

        static void Leg(Transform thigh, Transform shin, float side, Vector3 foot)
        {
            Vector3 hip = new Vector3(side * 0.13f, 0.02f, 0.05f);
            Vector3 knee = new Vector3(side * 0.13f, 0.2f, 0.5f);
            // pull knee toward the foot when it is far away
            Vector3 mid = (hip + foot) * 0.5f;
            knee = new Vector3(side * 0.13f, Mathf.Max(mid.y + 0.22f, 0.12f), mid.z);
            Place(thigh, hip, knee, 0.085f);
            Place(shin, knee, foot, 0.075f);
        }

        public void Apply(Vector3 pos, float heading, float steer, float speed, float dt)
        {
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0, heading, 0);
            spin += speed / 0.4f * Mathf.Rad2Deg * dt;
            float sy = steer * 28f;
            if (!kenney)
            for (int i = 0; i < 4; i++)
            {
                float yaw = i < 2 ? sy : 0f;
                wheels[i].localRotation = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(spin, 0, 0);
            }
            else
            {
                for (int i = 0; i < 4; i++)
                    if (kWheels[i] != null)
                        kWheels[i].localRotation = Quaternion.Euler(0, i < 2 ? sy : 0f, 0) * Quaternion.Euler(spin, 0, 0) * kWheelBase[i];
                kenneyMat.SetFloat("_ClipY", pos.y + clipH);
            }
            steeringPivot.localRotation = Quaternion.Euler(-20, 0, 0) * Quaternion.AngleAxis(-steer * 140f, Vector3.forward);

            // pedals depress
            gasPedal.localRotation = Quaternion.Euler(-35 + gasInput * 14f, 0, 0);
            brakePedal.localRotation = Quaternion.Euler(-35 + brakeInput * 14f, 0, 0);

            // figures wobble with speed and steering for comedy
            wobble += dt * (3f + Mathf.Abs(speed) * 0.35f);
            float lean = steer * Mathf.Clamp01(Mathf.Abs(speed) / 10f);
            float bob = Mathf.Sin(wobble) * 0.03f * Mathf.Clamp01(Mathf.Abs(speed) / 8f);
            float sway = Mathf.Sin(wobble * 0.7f) * 4f * Mathf.Clamp01(Mathf.Abs(speed) / 12f);
            wheelFigure.localRotation = Quaternion.Euler(sway * 0.5f, 0, -lean * 14f + sway);
            pedalsFigure.localRotation = Quaternion.Euler(-gasInput * 6f + brakeInput * 12f, 0, -lean * 10f - sway);
            wheelFigure.localPosition = new Vector3(-0.45f, 0.82f + bob, -0.28f);
            pedalsFigure.localPosition = new Vector3(0.45f, 0.82f + bob, -0.28f);

            // wheel figure: hands follow the rim
            Vector3 hl = wheelFigure.InverseTransformPoint(steeringPivot.TransformPoint(new Vector3(-0.22f, 0.04f, 0)));
            Vector3 hr = wheelFigure.InverseTransformPoint(steeringPivot.TransformPoint(new Vector3(0.22f, 0.04f, 0)));
            Arm(wheelFigure, wUpL, wForeL, -1, hl, 0.02f);
            Arm(wheelFigure, wUpR, wForeR, 1, hr, 0.02f);
            Vector3 fl = new Vector3(-0.1f, -0.34f, 0.72f), fr = new Vector3(0.1f, -0.34f, 0.72f);
            Leg(wThighL, wShinL, -1, fl); Leg(wThighR, wShinR, 1, fr);

            // pedals figure: arms flail a little, feet press pedals
            float fa = Mathf.Sin(wobble * 1.3f) * 0.05f;
            Arm(pedalsFigure, pUpL, pForeL, -1, new Vector3(-0.3f, 0.7f + fa, 0.4f), 0.0f);
            Arm(pedalsFigure, pUpR, pForeR, 1, new Vector3(0.3f, 0.78f - fa, 0.42f), 0.0f);
            Vector3 brakeFoot = pedalsFigure.InverseTransformPoint(root.transform.TransformPoint(brakePedal.localPosition + new Vector3(0, 0.08f - brakeInput * 0.04f, 0.03f + brakeInput * 0.0f)));
            Vector3 gasFoot = pedalsFigure.InverseTransformPoint(root.transform.TransformPoint(gasPedal.localPosition + new Vector3(0, 0.08f - gasInput * 0.05f, 0.03f)));
            Leg(pThighL, pShinL, -1, brakeFoot);
            Leg(pThighR, pShinR, 1, gasFoot);
        }
    }
}
