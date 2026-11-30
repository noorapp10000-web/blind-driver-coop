using UnityEngine;

namespace BlindDriver.Game
{
    // Every vehicle is built from primitives in code: closed cabin with see-through glass, body panels,
    // wheel flares, rims, lights, a real interior (seats, dashboard, steering wheel, pedals)
    // and two cartoon passengers: left seat steers, right seat works the pedals.
    public class CarVisual
    {
        public enum Kind { Sedan, Taxi, SUV, Pickup, Sports, Police, Van, Fire, Tractor, Model }

        public struct VehicleDef
        {
            public string name, label; public Kind kind; public Color color;
            public VehicleDef(string n, string l, Kind k, Color c) { name = n; label = l; kind = k; color = c; }
        }

        public static readonly VehicleDef[] Vehicles = {
            new VehicleDef("m_taxi", "Taxi", Kind.Model, new Color(1f, 0.78f, 0.08f)),
            new VehicleDef("m_pickup2", "Lifted pickup", Kind.Model, new Color(0.6f, 0.6f, 0.6f)),
            new VehicleDef("m_cop", "Police", Kind.Model, new Color(0.1f, 0.1f, 0.3f)),
            new VehicleDef("m_van", "Truck", Kind.Model, new Color(0.9f, 0.9f, 0.9f)),
            new VehicleDef("m_miata", "Roadster", Kind.Model, new Color(0.8f, 0.1f, 0.1f)),
            new VehicleDef("m_fire", "Fire truck", Kind.Model, new Color(0.85f, 0.08f, 0.08f)),
            new VehicleDef("m_pickup", "Classic pickup", Kind.Model, new Color(0.14f, 0.35f, 0.78f)),
            new VehicleDef("sedan", "Sedan", Kind.Sedan, new Color(0.82f, 0.12f, 0.14f)),
            new VehicleDef("taxi", "Taxi", Kind.Taxi, new Color(1f, 0.78f, 0.08f)),
            new VehicleDef("suv", "SUV", Kind.SUV, new Color(0.12f, 0.45f, 0.28f)),
            new VehicleDef("pickup", "Pickup", Kind.Pickup, new Color(0.14f, 0.35f, 0.78f)),
            new VehicleDef("sports", "Sports", Kind.Sports, new Color(1f, 0.45f, 0.08f)),
            new VehicleDef("police", "Police", Kind.Police, new Color(0.10f, 0.12f, 0.25f)),
            new VehicleDef("van", "Van", Kind.Van, new Color(0.92f, 0.92f, 0.95f)),
            new VehicleDef("fire", "Fire truck", Kind.Fire, new Color(0.85f, 0.08f, 0.08f)),
            new VehicleDef("tractor", "Tractor", Kind.Tractor, new Color(0.2f, 0.62f, 0.2f)),
        };

        public readonly GameObject root;
        public float gasInput, brakeInput;

        // wheels: hub (steer) + spin child
        readonly Transform[] hub = new Transform[4];
        readonly Transform[] spinT = new Transform[4];
        int wheelCount;
        Transform cockpit, steeringPivot, gasPedal, brakePedal;
        bool modelCar; Vector3 modelWheelPos, modelWheelN; float modelWheelR = 0.19f, modelCs = 0.62f; Quaternion steerTilt = Quaternion.Euler(-20, 0, 0); float handRad = 0.22f; Transform modelSteer;
        Fig wheelFig, pedalsFig;
        Material tailMat, beamMat, glowMat;
        Transform beamL, beamR, groundGlow;
        float spin, wobble, blinkT = 2f;
        float tailBase = 0.55f;

        const float SX = 0.62f;

        // ---------- materials / primitives ----------
        static Material Mat(Color c, float emis = 0f)
        {
            var m = new Material(Shader.Find("BlindDriver/FlatLit"));
            m.color = c;
            if (emis > 0f) m.SetFloat("_Emis", emis);
            return m;
        }

        static Color Shade(Color c, float k) { return new Color(c.r * k, c.g * k, c.b * k, 1f); }

        static Material Glassy(Color c)
        {
            var m = new Material(Shader.Find("BlindDriver/FlatLit"));
            m.color = c;
            m.SetFloat("_ZW", 0f);
            m.renderQueue = 3000;
            return m;
        }

        static Transform P(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Material m, Vector3 euler = default(Vector3), bool cast = true)
        {
            var g = GameObject.CreatePrimitive(t);
            var col = g.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(euler);
            g.transform.localScale = scale;
            var rd = g.GetComponent<Renderer>();
            rd.sharedMaterial = m;
            if (!cast) rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }
        static Transform Cube(Transform p, Vector3 pos, Vector3 s, Material m, Vector3 e = default(Vector3)) { return P(PrimitiveType.Cube, p, pos, s, m, e); }
        static Transform Sph(Transform p, Vector3 pos, Vector3 s, Material m, Vector3 e = default(Vector3)) { return P(PrimitiveType.Sphere, p, pos, s, m, e); }
        static Transform Cap(Transform p, Vector3 pos, Vector3 s, Material m, Vector3 e = default(Vector3)) { return P(PrimitiveType.Capsule, p, pos, s, m, e); }
        static Transform Pane(Transform p, Vector3 pos, Vector3 s, Material m, Vector3 e = default(Vector3)) { return P(PrimitiveType.Cube, p, pos, s, m, e, false); }

        static void Place(Transform t, Vector3 a, Vector3 b, float radius)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.001f) return;
            t.localPosition = (a + b) * 0.5f;
            t.localRotation = Quaternion.FromToRotation(Vector3.up, d);
            t.localScale = new Vector3(radius * 2f, len * 0.5f, radius * 2f);
        }

        // ---------- characters ----------
        class Fig
        {
            public Transform g, upL, foreL, upR, foreR, thighL, shinL, thighR, shinR, handL, handR, shoeL, shoeR;
            public Transform eyeL, eyeR, mouth, head, elbL, elbR, kneeL, kneeR;
            public bool mesh, mod;
        }

        // Human-Fall-Flat style mannequin: one smooth tinted material, rounded blobby parts, simple face, solid connected body
        public static int FigStyle = 3; // 0 = detailed clothes, 1 = plain mannequin


        // ---- Human Fall Flat Player 1 model (Sketchfab, CC-BY, YourBoy), split into parts ----
        static System.Collections.Generic.Dictionary<string, Mesh> hffMeshes;
        static System.Collections.Generic.Dictionary<string, Mesh> HffMeshes()
        {
            if (hffMeshes != null) return hffMeshes;
            hffMeshes = new System.Collections.Generic.Dictionary<string, Mesh>();
            var ta = Resources.Load<TextAsset>("Fig/hff");
            using (var br = new System.IO.BinaryReader(new System.IO.MemoryStream(ta.bytes)))
            {
                int n = br.ReadInt32();
                for (int i = 0; i < n; i++)
                {
                    int nl = br.ReadInt32();
                    string name = System.Text.Encoding.UTF8.GetString(br.ReadBytes(nl));
                    int vc = br.ReadInt32(); int ic = br.ReadInt32();
                    var v = new Vector3[vc]; var nr = new Vector3[vc]; var tr = new int[ic];
                    for (int k = 0; k < vc; k++) v[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    for (int k = 0; k < vc; k++) nr[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    for (int k = 0; k < ic; k++) tr[k] = (int)br.ReadUInt32();
                    var m = new Mesh(); m.name = name; m.vertices = v; m.normals = nr; m.triangles = tr; m.RecalculateBounds();
                    hffMeshes[name] = m;
                }
            }
            return hffMeshes;
        }

        Fig MakeFigModel(Transform parent, Vector3 pos, Color body, Color capC)
        {
            var f = new Fig(); f.mesh = true;
            var g = new GameObject("Figure").transform;
            g.SetParent(parent, false); g.localPosition = pos; f.g = g;
            var mB = Mat(body); var mC = Mat(capC); var mD = Mat(Shade(body, 0.8f));
            var ms = HffMeshes();
            System.Func<string, Transform, Vector3, Material, Transform> MO = (nm, par, lp, mt) =>
            {
                var o = new GameObject(nm);
                o.transform.SetParent(par, false); o.transform.localPosition = lp;
                o.AddComponent<MeshFilter>().sharedMesh = ms[nm];
                o.AddComponent<MeshRenderer>().sharedMaterial = mt;
                return o.transform;
            };
            MO("torso", g, Vector3.zero, mB);
            Sph(g, new Vector3(0, 0.0f, 0.01f), new Vector3(0.46f, 0.26f, 0.3f), mB);   // hips
            var head = new GameObject("Head").transform;
            head.SetParent(g, false); head.localPosition = new Vector3(0, 0.63f, 0.05f); f.head = head;
            MO("head", head, Vector3.zero, mB); MO("cap", head, Vector3.zero, mC);
            f.eyeL = new GameObject("EyeL").transform; f.eyeR = new GameObject("EyeR").transform; f.mouth = new GameObject("Mouth").transform;
            f.eyeL.SetParent(head, false); f.eyeR.SetParent(head, false); f.mouth.SetParent(head, false);
            f.upL = MO("upL", g, Vector3.zero, mB); f.foreL = MO("foreL", g, Vector3.zero, mB);
            f.upR = MO("upR", g, Vector3.zero, mB); f.foreR = MO("foreR", g, Vector3.zero, mB);
            f.thighL = MO("thighL", g, Vector3.zero, mB); f.shinL = MO("shinL", g, Vector3.zero, mB);
            f.thighR = MO("thighR", g, Vector3.zero, mB); f.shinR = MO("shinR", g, Vector3.zero, mB);
            f.elbL = Sph(g, Vector3.zero, Vector3.one * 0.15f, mB); f.elbR = Sph(g, Vector3.zero, Vector3.one * 0.15f, mB);
            f.kneeL = Sph(g, Vector3.zero, Vector3.one * 0.19f, mB); f.kneeR = Sph(g, Vector3.zero, Vector3.one * 0.19f, mB);
            foreach (int hs in new[] { 0, 1 })
            {
                var h = new GameObject("Hand").transform; h.SetParent(g, false);
                Sph(h, Vector3.zero, new Vector3(0.14f, 0.13f, 0.14f), mB);
                if (hs == 0) f.handL = h; else f.handR = h;
            }
            foreach (int ss in new[] { 0, 1 })
            {
                var s = new GameObject("Shoe").transform; s.SetParent(g, false);
                Sph(s, new Vector3(0, -0.01f, 0.07f), new Vector3(0.2f, 0.14f, 0.34f), mB);
                Sph(s, new Vector3(0, 0.02f, -0.05f), new Vector3(0.18f, 0.16f, 0.18f), mB);
                Cube(s, new Vector3(0, -0.075f, 0.06f), new Vector3(0.2f, 0.02f, 0.34f), mD);
                if (ss == 0) f.shoeL = s; else f.shoeR = s;
            }
            return f;
        }


        // ---- Modular Humanoid Male (Sketchfab, CC-BY, joaobaltieri), split into parts with texture ----
        static System.Collections.Generic.Dictionary<string, Mesh> modMeshes;
        static System.Collections.Generic.Dictionary<string, Mesh> ModMeshes()
        {
            if (modMeshes != null) return modMeshes;
            modMeshes = new System.Collections.Generic.Dictionary<string, Mesh>();
            var ta = Resources.Load<TextAsset>("Fig/modular");
            using (var br = new System.IO.BinaryReader(new System.IO.MemoryStream(ta.bytes)))
            {
                int n = br.ReadInt32();
                for (int i = 0; i < n; i++)
                {
                    int nl = br.ReadInt32();
                    string name = System.Text.Encoding.UTF8.GetString(br.ReadBytes(nl));
                    int vc = br.ReadInt32(); int ic = br.ReadInt32();
                    var v = new Vector3[vc]; var nr = new Vector3[vc]; var uv = new Vector2[vc]; var tr = new int[ic];
                    for (int k = 0; k < vc; k++) v[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    for (int k = 0; k < vc; k++) nr[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    for (int k = 0; k < vc; k++) uv[k] = new Vector2(br.ReadSingle(), br.ReadSingle());
                    for (int k = 0; k < ic; k++) tr[k] = (int)br.ReadUInt32();
                    var m = new Mesh(); m.name = name; m.vertices = v; m.normals = nr; m.uv = uv; m.triangles = tr; m.RecalculateBounds();
                    modMeshes[name] = m;
                }
            }
            return modMeshes;
        }

        const float MSX = 0.177f, MSY = 0.511f, MSZ = -0.011f, MUP = 0.293f, MFO = 0.451f, MHX = 0.098f, MHY = -0.066f, MHZ = -0.009f, MTH = 0.623f, MSH = 0.579f, MANK = 0.13f;

        static Color Retint(Color target, Color baseC)
        {
            return new Color(target.r / Mathf.Max(baseC.r, 0.06f), target.g / Mathf.Max(baseC.g, 0.06f), target.b / Mathf.Max(baseC.b, 0.06f), 1f);
        }

        Fig MakeFigMod(Transform parent, Vector3 pos, bool recolor)
        {
            var f = new Fig(); f.mesh = true; f.mod = true;
            var g = new GameObject("Figure").transform;
            g.SetParent(parent, false); g.localPosition = pos; f.g = g;
            var tex = Resources.Load<Texture2D>("Fig/modular");
            var mBase = Mat(Color.white); mBase.mainTexture = tex;
            Color shirtBase = new Color(0.82f, 0.86f, 0.87f), pantsBase = new Color(0.18f, 0.29f, 0.38f);
            Color shirtT = recolor ? Retint(new Color(0.88f, 0.1f, 0.12f), shirtBase) : Color.white;
            Color pantsT = recolor ? Retint(new Color(0.16f, 0.16f, 0.18f), pantsBase) : Color.white;
            var mShirt = Mat(shirtT); mShirt.mainTexture = tex;
            var mPants = Mat(pantsT); mPants.mainTexture = tex;
            var segs = new System.Collections.Generic.Dictionary<string, Transform>();
            segs["torso"] = g;
            var head = new GameObject("Head").transform; head.SetParent(g, false); head.localPosition = new Vector3(0, 0.59f, -0.01f); f.head = head; segs["head"] = head;
            foreach (var nm in new[] { "upL", "foreL", "handL", "gripL", "thighL", "shinL", "footL", "upR", "foreR", "handR", "gripR", "thighR", "shinR", "footR" })
            { var t = new GameObject(nm).transform; t.SetParent(g, false); segs[nm] = t; }
            foreach (var kv in ModMeshes())
            {
                int dot = kv.Key.IndexOf('.');
                string sg = kv.Key.Substring(0, dot), cat = kv.Key.Substring(dot + 1);
                var o = new GameObject(kv.Key);
                o.transform.SetParent(segs[sg], false);
                o.AddComponent<MeshFilter>().sharedMesh = kv.Value;
                o.AddComponent<MeshRenderer>().sharedMaterial = cat == "shirt" ? mShirt : cat == "pants" ? mPants : mBase;
            }
            f.eyeL = new GameObject("EyeL").transform; f.eyeR = new GameObject("EyeR").transform; f.mouth = new GameObject("Mouth").transform;
            f.eyeL.SetParent(head, false); f.eyeR.SetParent(head, false); f.mouth.SetParent(head, false);
            bool gripH = !recolor;
            segs[gripH ? "handL" : "gripL"].gameObject.SetActive(false); segs[gripH ? "handR" : "gripR"].gameObject.SetActive(false);
            f.upL = segs["upL"]; f.foreL = segs["foreL"]; f.handL = segs[gripH ? "gripL" : "handL"]; f.thighL = segs["thighL"]; f.shinL = segs["shinL"]; f.shoeL = segs["footL"];
            f.upR = segs["upR"]; f.foreR = segs["foreR"]; f.handR = segs[gripH ? "gripR" : "handR"]; f.thighR = segs["thighR"]; f.shinR = segs["shinR"]; f.shoeR = segs["footR"];
            var skin = Mat(new Color(0.91f, 0.72f, 0.58f)); var jeans = Mat(new Color(recolor ? 0.16f : 0.18f, recolor ? 0.16f : 0.29f, recolor ? 0.18f : 0.38f)); var tee = Mat(recolor ? new Color(0.88f, 0.1f, 0.12f) : new Color(0.82f, 0.86f, 0.87f));
            f.elbL = Sph(g, Vector3.zero, Vector3.one * 0.14f, skin); f.elbR = Sph(g, Vector3.zero, Vector3.one * 0.14f, skin);
            f.kneeL = Sph(g, Vector3.zero, Vector3.one * 0.2f, jeans); f.kneeR = Sph(g, Vector3.zero, Vector3.one * 0.2f, jeans);
            Sph(g, new Vector3(-MSX, MSY, MSZ), Vector3.one * 0.2f, tee); Sph(g, new Vector3(MSX, MSY, MSZ), Vector3.one * 0.2f, tee);
            Sph(g, new Vector3(0, 0.0f, 0.0f), new Vector3(0.3f, 0.2f, 0.26f), jeans);
            return f;
        }

        static Vector3 IK2(Vector3 P, Vector3 T, float L1, float L2, Vector3 pole, out Vector3 end)
        {
            Vector3 d = T - P; float dist = d.magnitude; float maxd = (L1 + L2) * 0.995f;
            if (dist > maxd) { T = P + d / dist * maxd; dist = maxd; d = T - P; }
            if (dist < 0.05f) { dist = 0.05f; }
            Vector3 dir = d.normalized;
            float a = (L1 * L1 - L2 * L2 + dist * dist) / (2f * dist);
            float h = Mathf.Sqrt(Mathf.Max(0f, L1 * L1 - a * a));
            Vector3 pp = pole - Vector3.Dot(pole, dir) * dir;
            if (pp.sqrMagnitude < 1e-6f) pp = Vector3.up; pp.Normalize();
            end = T;
            return P + dir * a + pp * h;
        }

        static void ArmMod(Fig f, float side, Vector3 hand)
        {
            Vector3 sh = new Vector3(side * MSX, MSY, MSZ);
            Vector3 wr = hand - (hand - sh).normalized * 0.12f, wrc;
            Vector3 el = IK2(sh, wr, MUP, MFO, new Vector3(side * 0.6f, -1f, -0.4f), out wrc);
            var up = side < 0 ? f.upL : f.upR; var fore = side < 0 ? f.foreL : f.foreR; var h = side < 0 ? f.handL : f.handR;
            PlaceM(up, sh, el, MUP); PlaceM(fore, el, wrc, MFO);
            (side < 0 ? f.elbL : f.elbR).localPosition = el;
            h.localPosition = wrc; h.localRotation = fore.localRotation;
        }


        static void ArmGrip(Fig f, float side, Transform pivot, Vector3 H)
        {
            Transform g = f.g;
            Vector3 nw = g.InverseTransformDirection(pivot.forward).normalized;
            Vector3 cw = g.InverseTransformPoint(pivot.position);
            Vector3 ur = cw - H; ur -= Vector3.Dot(ur, nw) * nw;
            if (ur.sqrMagnitude < 1e-6f) ur = new Vector3(-side, 0, 0);
            ur.Normalize();
            Vector3 zw = -Vector3.Cross(nw, ur);
            Quaternion qw = Quaternion.LookRotation(zw, ur);
            Quaternion ql = Quaternion.LookRotation(new Vector3(0, 0, 1), new Vector3(-side, 0, 0));
            Quaternion Q = qw * Quaternion.Inverse(ql);
            Vector3 cg = new Vector3(-side * 0.025f, 0.124f, -0.016f);
            Vector3 wrist = H - Q * cg;
            Vector3 sh = new Vector3(side * MSX, MSY, MSZ), wrc;
            Vector3 el = IK2(sh, wrist, MUP, MFO, new Vector3(side * 0.6f, -1f, -0.4f), out wrc);
            var up = side < 0 ? f.upL : f.upR; var fore = side < 0 ? f.foreL : f.foreR; var h = side < 0 ? f.handL : f.handR;
            PlaceM(up, sh, el, MUP); PlaceM(fore, el, wrc, MFO);
            (side < 0 ? f.elbL : f.elbR).localPosition = el;
            h.localPosition = wrc; h.localRotation = Q;
        }

        static void LegMod(Fig f, float side, Vector3 foot, float pitch)
        {
            Vector3 hip = new Vector3(side * MHX, MHY, MHZ);
            Vector3 sole = foot + new Vector3(0, -0.02f, 0);
            Quaternion q = Quaternion.Euler(pitch, 0, 0);
            Vector3 ank = sole + q * new Vector3(0, MANK, 0), ankc;
            Vector3 kn = IK2(hip, ank, MTH, MSH, new Vector3(side * 0.15f, 1f, 0.5f), out ankc);
            var th = side < 0 ? f.thighL : f.thighR; var sh = side < 0 ? f.shinL : f.shinR; var shoe = side < 0 ? f.shoeL : f.shoeR;
            PlaceM(th, hip, kn, MTH); PlaceM(sh, kn, ankc, MSH);
            (side < 0 ? f.kneeL : f.kneeR).localPosition = kn;
            shoe.localPosition = sole; shoe.localRotation = q;
        }

        static void PlaceM(Transform t, Vector3 a, Vector3 b, float len0)
        {
            Vector3 d = b - a; float len = d.magnitude;
            if (len < 0.001f) return;
            t.localPosition = a;
            t.localRotation = Quaternion.FromToRotation(Vector3.up, d);
            t.localScale = new Vector3(1f, len / len0, 1f);
        }

        Fig MakeFigHFF(Transform parent, Vector3 pos, Color shirt, bool second)
        {
            var f = new Fig();
            var g = new GameObject("Figure").transform;
            g.SetParent(parent, false); g.localPosition = pos; f.g = g;
            Color tint = Color.Lerp(new Color(0.96f, 0.96f, 0.97f), shirt, 0.5f);
            var mB = Mat(tint); var mD = Mat(Shade(tint, 0.82f));
            var mWhite = Mat(Color.white); var mBlack = Mat(new Color(0.05f, 0.05f, 0.07f));
            var mMouth = Mat(new Color(0.2f, 0.07f, 0.08f));
            Cap(g, new Vector3(0, 0.3f, 0), new Vector3(0.58f, 0.37f, 0.42f), mB);          // torso
            Sph(g, new Vector3(0, 0.0f, 0), new Vector3(0.52f, 0.34f, 0.4f), mB);            // hips
            Sph(g, new Vector3(-0.26f, 0.5f, 0), new Vector3(0.27f, 0.27f, 0.27f), mB);      // shoulders (arm roots)
            Sph(g, new Vector3(0.26f, 0.5f, 0), new Vector3(0.27f, 0.27f, 0.27f), mB);
            Cap(g, new Vector3(0, 0.68f, 0.01f), new Vector3(0.19f, 0.1f, 0.19f), mB);       // neck
            var head = new GameObject("Head").transform;
            head.SetParent(g, false); head.localPosition = new Vector3(0, 0.97f, 0.02f); f.head = head;
            Sph(head, Vector3.zero, new Vector3(0.54f, 0.58f, 0.54f), mB);
            Sph(head, new Vector3(0, -0.14f, 0.04f), new Vector3(0.46f, 0.32f, 0.44f), mB);  // soft jaw
            f.eyeL = new GameObject("EyeL").transform; f.eyeR = new GameObject("EyeR").transform;
            f.eyeL.SetParent(head, false); f.eyeR.SetParent(head, false);
            f.eyeL.localPosition = new Vector3(-0.105f, 0.045f, 0.225f); f.eyeR.localPosition = new Vector3(0.105f, 0.045f, 0.225f);
            foreach (var e in new[] { f.eyeL, f.eyeR })
            {
                Sph(e, Vector3.zero, new Vector3(0.115f, 0.15f, 0.05f), mWhite);
                Sph(e, new Vector3(0, -0.004f, 0.02f), new Vector3(0.075f, 0.1f, 0.03f), mBlack);
                Sph(e, new Vector3(0.014f, 0.026f, 0.038f), new Vector3(0.026f, 0.03f, 0.012f), mWhite);
            }
            f.mouth = new GameObject("Smile").transform; f.mouth.SetParent(head, false);
            f.mouth.localPosition = new Vector3(0, -0.125f, 0.30f);
            for (int k = 0; k < 9; k++)
            {
                float t = k / 8f * 2f - 1f;
                Cube(f.mouth, new Vector3(t * 0.065f, 0.03f * t * t - 0.012f, 0f), new Vector3(0.036f, 0.02f, 0.02f), mMouth, new Vector3(0, 0, t * 32f));
            }
            f.upL = Limb(g, mB); f.foreL = Limb(g, mB); f.upR = Limb(g, mB); f.foreR = Limb(g, mB);
            f.thighL = Limb(g, mB); f.shinL = Limb(g, mB); f.thighR = Limb(g, mB); f.shinR = Limb(g, mB);
            f.elbL = Sph(g, Vector3.zero, Vector3.one * 0.2f, mB); f.elbR = Sph(g, Vector3.zero, Vector3.one * 0.2f, mB);
            f.kneeL = Sph(g, Vector3.zero, Vector3.one * 0.25f, mB); f.kneeR = Sph(g, Vector3.zero, Vector3.one * 0.25f, mB);
            foreach (int hs in new[] { 0, 1 })
            {
                var h = new GameObject("Hand").transform; h.SetParent(g, false);
                Sph(h, Vector3.zero, new Vector3(0.17f, 0.15f, 0.17f), mB);
                Sph(h, new Vector3(-0.06f, 0.04f, 0.05f), new Vector3(0.07f, 0.06f, 0.09f), mB);
                if (hs == 0) f.handL = h; else f.handR = h;
            }
            foreach (int ss in new[] { 0, 1 })
            {
                var s = new GameObject("Shoe").transform; s.SetParent(g, false);
                Sph(s, new Vector3(0, -0.01f, 0.07f), new Vector3(0.22f, 0.15f, 0.36f), mB);
                Sph(s, new Vector3(0, 0.02f, -0.05f), new Vector3(0.2f, 0.17f, 0.2f), mB);
                Cube(s, new Vector3(0, -0.075f, 0.06f), new Vector3(0.21f, 0.02f, 0.36f), mD);
                if (ss == 0) f.shoeL = s; else f.shoeR = s;
            }
            return f;
        }

        Fig MakeFig(Transform parent, Vector3 pos, Color shirt, Color stripe, Color pants, Color skin, Color hair, bool cap)
        {
            if (FigStyle == 3) return MakeFigMod(parent, pos, cap);
            if (FigStyle == 2) return MakeFigModel(parent, pos, cap ? new Color(0.93f, 0.12f, 0.14f) : new Color(0.96f, 0.96f, 0.97f), cap ? new Color(0.97f, 0.97f, 0.97f) : new Color(0.93f, 0.12f, 0.14f));
            if (FigStyle == 1) return MakeFigHFF(parent, pos, shirt, cap);
            var f = new Fig();
            var g = new GameObject("Figure").transform;
            g.SetParent(parent, false);
            g.localPosition = pos;
            f.g = g;
            var mShirt = Mat(shirt); var mStripe = Mat(stripe); var mPants = Mat(pants);
            var mSkin = Mat(skin); var mHair = Mat(hair);
            var mWhite = Mat(Color.white); var mBlack = Mat(new Color(0.04f, 0.04f, 0.05f));
            var mShoe = Mat(new Color(0.96f, 0.96f, 0.98f)); var mSole = Mat(new Color(0.12f, 0.12f, 0.14f));
            var mDarkSkin = Mat(Shade(skin, 0.82f));
            var mMouth = Mat(new Color(0.28f, 0.07f, 0.07f));

            // ---- body ----
            var mShirtDk = Mat(Shade(shirt, 0.78f));
            var mShirtLt = Mat(Color.Lerp(shirt, Color.white, 0.25f));
            var mBelt = Mat(new Color(0.16f, 0.1f, 0.06f));
            var mMetal = Mat(new Color(0.85f, 0.85f, 0.9f));
            var mLip = Mat(Color.Lerp(skin, new Color(0.75f, 0.2f, 0.25f), 0.6f));
            var mPantsDk = Mat(Shade(pants, 0.72f));
            var mIris = Mat(cap ? new Color(0.25f, 0.5f, 0.25f) : new Color(0.32f, 0.2f, 0.1f));
            Sph(g, new Vector3(0, 0.34f, 0), new Vector3(0.56f, 0.5f, 0.34f), mShirt);          // chest
            Cap(g, new Vector3(0, 0.12f, 0), new Vector3(0.44f, 0.24f, 0.31f), mShirt);         // waist
            Sph(g, new Vector3(-0.26f, 0.51f, 0.0f), new Vector3(0.25f, 0.24f, 0.25f), mShirt);     // shoulders
            Sph(g, new Vector3(0.26f, 0.51f, 0.0f), new Vector3(0.25f, 0.24f, 0.25f), mShirt);
            Sph(g, new Vector3(0, 0.0f, 0), new Vector3(0.48f, 0.28f, 0.33f), mPants);            // hips
            Cube(g, new Vector3(0, 0.1f, 0.005f), new Vector3(0.47f, 0.05f, 0.33f), mBelt);       // belt
            Cube(g, new Vector3(0, 0.1f, 0.175f), new Vector3(0.07f, 0.05f, 0.015f), mMetal);     // buckle
            Cap(g, new Vector3(0, 0.62f, 0.0f), new Vector3(0.15f, 0.07f, 0.15f), mSkin);       // neck
            // polo collar / hoodie hood
            if (!cap)
            {
                Cube(g, new Vector3(-0.09f, 0.6f, 0.13f), new Vector3(0.14f, 0.05f, 0.03f), mShirtLt, new Vector3(0, 0, 32));
                Cube(g, new Vector3(0.09f, 0.6f, 0.13f), new Vector3(0.14f, 0.05f, 0.03f), mShirtLt, new Vector3(0, 0, -32));
                Cube(g, new Vector3(0, 0.44f, 0.172f), new Vector3(0.05f, 0.28f, 0.012f), mShirtDk);   // placket
                for (int bi = 0; bi < 3; bi++) Sph(g, new Vector3(0, 0.52f - bi * 0.09f, 0.18f), Vector3.one * 0.028f, mWhite);
                Cube(g, new Vector3(-0.15f, 0.36f, 0.168f), new Vector3(0.1f, 0.1f, 0.012f), mShirtDk);  // chest pocket
            }
            else
            {
                Sph(g, new Vector3(0, 0.6f, -0.1f), new Vector3(0.36f, 0.2f, 0.26f), mShirtDk);      // bunched hood
                Cube(g, new Vector3(-0.06f, 0.46f, 0.175f), new Vector3(0.012f, 0.22f, 0.012f), mWhite);   // drawstrings
                Cube(g, new Vector3(0.06f, 0.46f, 0.175f), new Vector3(0.012f, 0.22f, 0.012f), mWhite);
                Cube(g, new Vector3(0, 0.14f, 0.165f), new Vector3(0.3f, 0.12f, 0.02f), mShirtDk);   // kangaroo pocket
            }
            Sph(g, new Vector3(0, 0.2f, 0), new Vector3(0.5f, 0.06f, 0.35f), mShirtDk);            // hem
            Cube(g, new Vector3(0.0f, 0.37f, 0.2f), new Vector3(0.07f, 0.66f, 0.02f), Mat(new Color(0.05f, 0.05f, 0.06f)), new Vector3(0, 0, -30)); // seatbelt
            Cube(g, new Vector3(-0.15f, 0.17f, 0.205f), new Vector3(0.06f, 0.05f, 0.02f), mMetal);

            // ---- head ----
            var head = new GameObject("Head").transform;
            head.SetParent(g, false); head.localPosition = new Vector3(0, 0.92f, 0.02f);
            f.head = head;
            Sph(head, Vector3.zero, new Vector3(0.5f, 0.54f, 0.5f), mSkin);
            Sph(head, new Vector3(0, -0.14f, 0.05f), new Vector3(0.4f, 0.3f, 0.38f), mSkin);      // jaw
            Sph(head, new Vector3(0, -0.2f, 0.17f), new Vector3(0.17f, 0.1f, 0.12f), mSkin);      // chin
            // ---- simple, friendly face: eyes, brows, smile line (no nose) ----
            var mHair2 = Mat(Shade(hair, 1.25f));
            f.eyeL = new GameObject("EyeL").transform; f.eyeR = new GameObject("EyeR").transform;
            f.eyeL.SetParent(head, false); f.eyeR.SetParent(head, false);
            f.eyeL.localPosition = new Vector3(-0.098f, 0.03f, 0.2f); f.eyeR.localPosition = new Vector3(0.098f, 0.03f, 0.2f);
            int eyeSide = -1;
            foreach (var e in new[] { f.eyeL, f.eyeR })
            {
                Sph(e, Vector3.zero, new Vector3(0.13f, 0.155f, 0.05f), mWhite);                              // eye white
                Sph(e, new Vector3(0, -0.004f, 0.02f), new Vector3(0.095f, 0.113f, 0.03f), mIris);            // iris
                Sph(e, new Vector3(0, -0.004f, 0.033f), new Vector3(0.052f, 0.063f, 0.02f), mBlack);           // pupil
                Sph(e, new Vector3(0.017f, 0.026f, 0.046f), new Vector3(0.026f, 0.03f, 0.012f), mWhite);       // big highlight
                Sph(e, new Vector3(-0.015f, -0.02f, 0.046f), new Vector3(0.013f, 0.013f, 0.01f), mWhite);      // small highlight
                Cube(e, new Vector3(0, 0.077f, 0.025f), new Vector3(0.14f, 0.016f, 0.02f), mBlack, new Vector3(0, 0, eyeSide * -4f)); // upper lash line
                eyeSide = 1;
            }
            foreach (float ex in new[] { -1f, 1f })
            {
                Cube(head, new Vector3(ex * 0.098f, 0.135f, 0.215f), new Vector3(0.11f, 0.024f, 0.02f), mHair, new Vector3(0, 0, -ex * 8f));  // brow
                Sph(head, new Vector3(ex * 0.16f, -0.07f, 0.185f), new Vector3(0.07f, 0.045f, 0.03f), Mat(Color.Lerp(skin, new Color(1f, 0.45f, 0.45f), 0.35f)));  // cheek
                // ears: outer rim, inner hollow, lobe
                Sph(head, new Vector3(ex * 0.248f, -0.015f, -0.01f), new Vector3(0.06f, 0.15f, 0.115f), mSkin);
                Sph(head, new Vector3(ex * 0.268f, -0.012f, 0.0f), new Vector3(0.025f, 0.095f, 0.065f), mDarkSkin);
                Sph(head, new Vector3(ex * 0.245f, -0.1f, 0.0f), new Vector3(0.05f, 0.05f, 0.06f), mSkin);
            }
            // smile line: a thin dark arc (deepens a little with speed)
            f.mouth = new GameObject("Smile").transform; f.mouth.SetParent(head, false);
            f.mouth.localPosition = new Vector3(0, -0.12f, 0.29f);
            for (int k = 0; k < 9; k++)
            {
                float t = k / 8f * 2f - 1f;                      // -1..1
                Cube(f.mouth, new Vector3(t * 0.06f, 0.028f * t * t - 0.012f, 0f), new Vector3(0.034f, 0.019f, 0.02f), mMouth, new Vector3(0, 0, t * 32f));
            }
            // hair
            if (cap)
            {
                Sph(head, new Vector3(0, 0.1f, -0.01f), new Vector3(0.53f, 0.32f, 0.53f), mHair);
                Cube(head, new Vector3(0, 0.1f, 0.29f), new Vector3(0.4f, 0.03f, 0.24f), mHair, new Vector3(14, 0, 0));
                Sph(head, new Vector3(0, 0.26f, 0), new Vector3(0.07f, 0.05f, 0.07f), mStripe);
                var mHairDk = Mat(new Color(0.1f, 0.06f, 0.04f));
                Sph(head, new Vector3(0, -0.02f, -0.22f), new Vector3(0.38f, 0.26f, 0.12f), mHairDk);
                Sph(head, new Vector3(-0.235f, 0.04f, -0.06f), new Vector3(0.06f, 0.15f, 0.14f), mHairDk);
                Sph(head, new Vector3(0.235f, 0.04f, -0.06f), new Vector3(0.06f, 0.15f, 0.14f), mHairDk);
            }
            else
            {
                Sph(head, new Vector3(0, 0.14f, -0.035f), new Vector3(0.535f, 0.3f, 0.5f), mHair);          // scalp
                Sph(head, new Vector3(0, -0.01f, -0.22f), new Vector3(0.42f, 0.32f, 0.16f), mHair);          // back
                Sph(head, new Vector3(-0.245f, 0.07f, -0.04f), new Vector3(0.07f, 0.2f, 0.18f), mHair);      // sides above ears
                Sph(head, new Vector3(0.245f, 0.07f, -0.04f), new Vector3(0.07f, 0.2f, 0.18f), mHair);
                // swept fringe: overlapping tufts across the forehead, longer on the left
                float[] fx = { -0.17f, -0.09f, 0f, 0.09f, 0.17f };
                float[] fz = { 0.12f, 0.15f, 0.16f, 0.15f, 0.1f };
                float[] fy = { 0.19f, 0.2f, 0.205f, 0.2f, 0.185f };
                for (int k = 0; k < 5; k++)
                    Sph(head, new Vector3(fx[k], fy[k], fz[k]), new Vector3(0.17f, 0.1f, 0.13f), k % 2 == 0 ? mHair : mHair2, new Vector3(-10f, 0, (k - 2) * -12f));
                Sph(head, new Vector3(-0.2f, 0.12f, 0.12f), new Vector3(0.1f, 0.12f, 0.08f), mHair);       // left side lock
            }

            // ---- limbs, hands, shoes (placed every frame) ----
            f.upL = Limb(g, mShirt); f.foreL = Limb(g, mSkin); f.upR = Limb(g, mShirt); f.foreR = Limb(g, mSkin);
            f.thighL = Limb(g, mPants); f.shinL = Limb(g, mPants); f.thighR = Limb(g, mPants); f.shinR = Limb(g, mPants);
            f.elbL = Sph(g, Vector3.zero, Vector3.one * 0.19f, mShirt); f.elbR = Sph(g, Vector3.zero, Vector3.one * 0.19f, mShirt);
            f.kneeL = Sph(g, Vector3.zero, Vector3.one * 0.23f, mPants); f.kneeR = Sph(g, Vector3.zero, Vector3.one * 0.23f, mPants);
            f.handL = MakeHand(g, mSkin, mDarkSkin); f.handR = MakeHand(g, mSkin, mDarkSkin);
            f.shoeL = Shoe(g, Mat(cap ? new Color(0.95f, 0.3f, 0.15f) : new Color(0.96f, 0.96f, 0.98f)), mSole, mWhite); f.shoeR = Shoe(g, Mat(cap ? new Color(0.95f, 0.3f, 0.15f) : new Color(0.96f, 0.96f, 0.98f)), mSole, mWhite);
            return f;
        }

        static Transform MakeHand(Transform parent, Material skin, Material dark)
        {
            var h = new GameObject("Hand").transform; h.SetParent(parent, false);
            Sph(h, Vector3.zero, new Vector3(0.15f, 0.13f, 0.15f), skin);                       // fist
            for (int i = 0; i < 4; i++) Sph(h, new Vector3(-0.045f + i * 0.03f, -0.02f, 0.075f), new Vector3(0.042f, 0.05f, 0.05f), skin);   // curled fingers
            Sph(h, new Vector3(-0.07f, 0.035f, 0.045f), new Vector3(0.05f, 0.04f, 0.07f), skin); // thumb over the top
            return h;
        }

        static Transform Shoe(Transform parent, Material upper, Material sole, Material white)
        {
            var s = new GameObject("Shoe").transform;
            s.SetParent(parent, false);
            Sph(s, new Vector3(0, 0.0f, 0.06f), new Vector3(0.21f, 0.14f, 0.36f), upper);                 // body
            Sph(s, new Vector3(0, -0.005f, 0.17f), new Vector3(0.2f, 0.12f, 0.16f), white);                // toe cap
            Sph(s, new Vector3(0, 0.02f, -0.1f), new Vector3(0.19f, 0.15f, 0.14f), upper);                 // heel
            Cube(s, new Vector3(0, -0.07f, 0.06f), new Vector3(0.22f, 0.04f, 0.4f), sole);                 // sole
            Cube(s, new Vector3(0, 0.07f, 0.04f), new Vector3(0.12f, 0.02f, 0.14f), white, new Vector3(-15, 0, 0)); // tongue
            for (int i = 0; i < 3; i++) Cube(s, new Vector3(0, 0.068f - i * 0.004f, 0.0f + i * 0.045f), new Vector3(0.14f, 0.012f, 0.012f), white);  // laces
            Cap(s, new Vector3(0, 0.1f, -0.09f), new Vector3(0.15f, 0.04f, 0.15f), upper);                 // ankle collar
            return s;
        }

        static Transform Limb(Transform parent, Material m) { return P(PrimitiveType.Capsule, parent, Vector3.zero, Vector3.one * 0.1f, m); }

        static void Arm(Fig f, float side, Vector3 hand, float sag)
        {
            if (f.mod) { ArmMod(f, side, hand); return; }
            Vector3 shoulder = new Vector3(side * 0.25f, 0.5f, 0.02f);
            Vector3 elbow = (shoulder + hand) * 0.5f + new Vector3(side * 0.12f, -0.1f - sag, -0.03f);
            var up = side < 0 ? f.upL : f.upR; var fore = side < 0 ? f.foreL : f.foreR; var h = side < 0 ? f.handL : f.handR;
            if (f.mesh) { PlaceM(up, shoulder, elbow, 0.29f); PlaceM(fore, elbow, hand, 0.29f); }
            else { Place(up, shoulder, elbow, 0.1f); Place(fore, elbow, hand, 0.088f); }
            (side < 0 ? f.elbL : f.elbR).localPosition = elbow;
            h.localPosition = hand;
        }

        static void Leg(Fig f, float side, Vector3 foot, float shoePitch)
        {
            if (f.mod) { LegMod(f, side, foot, shoePitch); return; }
            Vector3 hip = new Vector3(side * (f.mesh ? 0.17f : 0.14f), 0.02f, 0.05f);
            Vector3 mid = (hip + foot) * 0.5f;
            Vector3 knee = new Vector3(side * (f.mesh ? 0.17f : 0.14f), Mathf.Max(mid.y + 0.22f, 0.12f), mid.z);
            var th = side < 0 ? f.thighL : f.thighR; var sh = side < 0 ? f.shinL : f.shinR; var shoe = side < 0 ? f.shoeL : f.shoeR;
            if (f.mesh) { PlaceM(th, hip, knee, 0.135f); PlaceM(sh, knee, foot, 0.135f); }
            else { Place(th, hip, knee, 0.125f); Place(sh, knee, foot, 0.105f); }
            (side < 0 ? f.kneeL : f.kneeR).localPosition = knee;
            shoe.localPosition = foot + new Vector3(0, -0.02f, 0);
            shoe.localRotation = Quaternion.Euler(shoePitch, 0, 0);
        }

        // ---------- wheels ----------
        void MakeWheel(Transform r, int idx, Vector3 pos, float rad, float width, Material tire, Material rim, Material hubcap)
        {
            float side = Mathf.Sign(pos.x);
            var h = new GameObject("Wheel").transform;
            h.SetParent(r, false); h.localPosition = pos;
            var s = new GameObject("Spin").transform;
            s.SetParent(h, false);
            P(PrimitiveType.Cylinder, s, Vector3.zero, new Vector3(rad * 2f, width * 0.5f, rad * 2f), tire, new Vector3(0, 0, 90));
            P(PrimitiveType.Cylinder, s, new Vector3(side * width * 0.28f, 0, 0), new Vector3(rad * 1.3f, width * 0.5f, rad * 1.3f), rim, new Vector3(0, 0, 90));
            for (int i = 0; i < 5; i++)
                Cube(s, new Vector3(side * (width * 0.5f + 0.004f), 0, 0), new Vector3(0.025f, rad * 1.18f, 0.06f), tire, new Vector3(i * 36f, 0, 0));
            Sph(s, new Vector3(side * (width * 0.5f + 0.01f), 0, 0), new Vector3(0.09f, 0.14f, 0.14f), hubcap);
            if (idx < 4) { hub[idx] = h; spinT[idx] = s; if (idx + 1 > wheelCount) wheelCount = idx + 1; }
        }

        // ---------- constructor ----------
        public CarVisual(Material body, Material dark, int vehicle = 0)
        {
            var d = Vehicles[((vehicle % Vehicles.Length) + Vehicles.Length) % Vehicles.Length];
            root = new GameObject("Car_" + d.name);
            var r = root.transform;

            var mBody = Mat(d.color);
            var mTrim = Mat(Shade(d.color, 0.45f));
            var mDark = Mat(new Color(0.1f, 0.1f, 0.12f));
            var mChrome = Mat(new Color(0.85f, 0.87f, 0.9f));
            var mGlass = Glassy(new Color(0.55f, 0.78f, 0.92f, 0.3f));
            var mTire = Mat(new Color(0.07f, 0.07f, 0.08f));
            var mRim = Mat(new Color(0.82f, 0.84f, 0.88f));
            var mWhite = Mat(new Color(0.97f, 0.97f, 0.98f));
            var mHead = Mat(new Color(1f, 0.97f, 0.8f), 0.9f);
            tailMat = Mat(new Color(0.55f, 0.04f, 0.05f));
            var mAmber = Mat(new Color(1f, 0.6f, 0.1f), 0.6f);

            float cs, cz, floorY;
            switch (d.kind)
            {
                case Kind.Tractor: BuildTractor(r, d, mBody, mDark, mChrome, mTire, mRim, mGlass, mHead, out cs, out cz, out floorY); break;
                case Kind.Model: BuildModelCar(r, d, mTire, out cs, out cz, out floorY); break;
                case Kind.Fire: BuildFire(r, d, mBody, mDark, mChrome, mTire, mRim, mGlass, mHead, mWhite, out cs, out cz, out floorY); break;
                default: BuildCar(r, d, mBody, mTrim, mDark, mChrome, mGlass, mTire, mRim, mWhite, mHead, mAmber, out cs, out cz, out floorY); break;
            }

            if (d.kind == Kind.Model)
            {   // solid fallback chassis (non-clipped material): stays visible even if the model's shader discards
                Cube(r, new Vector3(0, 0.5f, 0), new Vector3(1.5f, 0.28f, 3.6f), mBody);
                Cube(r, new Vector3(0, 0.78f, -0.1f), new Vector3(1.3f, 0.22f, 1.6f), mTrim);
            }
            BuildBeams(r, d);
            BuildCockpit(r, cs, cz, floorY, mDark, mChrome);
        }


        // ---------- Sketchfab models converted to game data ----------
        [System.Serializable] class MMat { public float[] col; public string tex; public string alpha; }
        [System.Serializable] class MMeta { public MMat[] m; public float[] swC; public float[] swN; public float swR; }

        void BuildModelCar(Transform r, VehicleDef d, Material mTire, out float cs, out float cz, out float floorY)
        {
            string nm = d.name.Substring(2);
            cs = nm == "miata" ? 0.50f : nm == "pickup" ? 0.55f : nm == "cop" || nm == "taxi" ? 0.58f : nm == "pickup2" ? 0.56f : 0.6f; cz = 0; floorY = 0; modelCs = cs;
            var meta = JsonUtility.FromJson<MMeta>(Resources.Load<TextAsset>("Cars/" + nm + "/mats").text);
            var mats = new Material[meta.m.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                var mm = meta.m[i];
                var m = new Material(Shader.Find("BlindDriver/FlatLit")); m.SetFloat("_ClipOn", 1f);
                Color col = new Color(mm.col[0], mm.col[1], mm.col[2], mm.col[3]);
                if (!string.IsNullOrEmpty(mm.tex)) m.mainTexture = Resources.Load<Texture2D>("Cars/" + nm + "/" + mm.tex);
                if (mm.alpha == "BLEND" && col.a < 0.99f) { col.a = 0.22f; m.SetFloat("_ZW", 0f); m.renderQueue = 3000; }
                m.color = col; mats[i] = m;
            }
            var model = new GameObject("Model").transform; model.SetParent(r, false);
            float maxZ = 0f;
            using (var br = new System.IO.BinaryReader(new System.IO.MemoryStream(Resources.Load<TextAsset>("Cars/" + nm + "/model").bytes)))
            {
                int n = br.ReadInt32();
                for (int i = 0; i < n; i++)
                {
                    int nl = br.ReadInt32(); int mi = br.ReadInt32();
                    string pn = System.Text.Encoding.UTF8.GetString(br.ReadBytes(nl));
                    int vc = br.ReadInt32(); int ic = br.ReadInt32();
                    var v = new Vector3[vc]; var nr = new Vector3[vc]; var uv = new Vector2[vc]; var tr = new int[ic];
                    for (int k = 0; k < vc; k++) v[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    for (int k = 0; k < vc; k++) nr[k] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    for (int k = 0; k < vc; k++) uv[k] = new Vector2(br.ReadSingle(), br.ReadSingle());
                    for (int k = 0; k < ic; k++) tr[k] = (int)br.ReadUInt32();
                    string ln = pn.ToLower();
                    if (ln.Contains("numberplate") || ln.Contains("badges")) continue;
                    bool wheel = ln.Contains("wheel") && !ln.Contains("steering");
                    bool steer = ln.Contains("steering");
                    Vector3 ctr = Vector3.zero;
                    if (wheel || steer)
                    {
                        Vector3 mn = v[0], mx = v[0];
                        for (int k = 0; k < vc; k++) { mn = Vector3.Min(mn, v[k]); mx = Vector3.Max(mx, v[k]); }
                        ctr = (mn + mx) * 0.5f;
                        for (int k = 0; k < vc; k++) v[k] -= ctr;
                    }
                    var mesh = new Mesh(); mesh.name = pn;
                    if (vc > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    mesh.vertices = v; mesh.normals = nr; mesh.uv = uv; mesh.triangles = tr; mesh.RecalculateBounds();
                    if (!wheel && !steer) for (int k = 0; k < vc; k++) if (v[k].z > maxZ) maxZ = v[k].z;
                    var go = new GameObject(pn);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = mi >= 0 && mi < mats.Length ? mats[mi] : mTire;
                    if (steer) { modelSteer = go.transform; continue; }
                    if (wheel)
                    {
                        int fi = ln.EndsWith("_fl_") || ln.Contains("_fl_") ? 0 : ln.Contains("_fr_") ? 1 : ln.Contains("_rl_") ? 2 : 3;
                        var h = new GameObject("Wheel").transform; h.SetParent(model, false); h.localPosition = ctr;
                        var sp = new GameObject("Spin").transform; sp.SetParent(h, false);
                        go.transform.SetParent(sp, false);
                        hub[fi] = h; spinT[fi] = sp; if (fi + 1 > wheelCount) wheelCount = fi + 1;
                        continue;
                    }
                    go.transform.SetParent(model, false);
                }
            }
            modelCar = true;
            modelWheelPos = new Vector3(meta.swC[0], meta.swC[1], meta.swC[2]);
            modelWheelN = new Vector3(meta.swN[0], meta.swN[1], meta.swN[2]).normalized;
            modelWheelR = meta.swR;
            frontZ = maxZ > 1f ? maxZ - 0.1f : 2.4f;
            if (modelSteer == null) { modelSteer = new GameObject("NoWheel").transform; }
        }

        // ---------- cockpit: interior + characters ----------

        void BuildProcWheel(Transform t, float R)
        {
            var mW = Mat(new Color(0.46f, 0.47f, 0.52f)); var mS = Mat(new Color(0.7f, 0.72f, 0.76f));
            int n = 36;
            var ring = new GameObject("Ring").transform; ring.SetParent(t, false); ring.localRotation = steerTilt; t = ring;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                Cube(t, new Vector3(Mathf.Cos(a) * (R - 0.015f), Mathf.Sin(a) * (R - 0.015f), 0), new Vector3(0.034f, 2f * Mathf.PI * R / n * 1.25f, 0.034f), mW, new Vector3(0, 0, a * Mathf.Rad2Deg));
            }
            Cube(t, new Vector3(-R * 0.5f, -0.01f, 0), new Vector3(R, 0.03f, 0.02f), mS);
            Cube(t, new Vector3(R * 0.5f, -0.01f, 0), new Vector3(R, 0.03f, 0.02f), mS);
            Cube(t, new Vector3(0, -R * 0.5f, 0), new Vector3(0.03f, R, 0.02f), mS);
            Sph(t, Vector3.zero, new Vector3(0.09f, 0.09f, 0.05f), mW);
            Cube(t, new Vector3(0, R - 0.015f, 0.01f), new Vector3(0.05f, 0.07f, 0.045f), Mat(new Color(0.9f, 0.08f, 0.08f), 0.6f));
        }

        void BuildCockpit(Transform r, float cs, float cz, float floorY, Material mDark, Material mChrome)
        {
            cockpit = new GameObject("Cockpit").transform;
            cockpit.SetParent(r, false);
            cockpit.localScale = Vector3.one * cs;
            cockpit.localPosition = modelCar ? modelWheelPos - cs * new Vector3(-SX, 1.18f, 0.5f) : new Vector3(0, floorY - 0.62f * cs, cz);
            var c = cockpit;
            var mSeat = Mat(new Color(0.24f, 0.2f, 0.2f));
            var mSeatHi = Mat(new Color(0.36f, 0.3f, 0.28f));
            var mDash = Mat(new Color(0.13f, 0.13f, 0.16f));
            var mDial = Mat(new Color(0.25f, 0.9f, 1f), 0.9f);
            var mMetal = Mat(new Color(0.65f, 0.67f, 0.7f));

            if (!modelCar) {
            Cube(c, new Vector3(0, 0.6f, -0.1f), new Vector3(1.9f, 0.05f, 2.0f), Mat(new Color(0.2f, 0.2f, 0.22f)));
            foreach (int s in new[] { -1, 1 })
            {
                Cube(c, new Vector3(s * SX, 0.72f, -0.25f), new Vector3(0.62f, 0.14f, 0.62f), mSeat);
                Cube(c, new Vector3(s * SX, 1.02f, -0.58f), new Vector3(0.62f, 0.58f, 0.12f), mSeat, new Vector3(-8, 0, 0));
                Cube(c, new Vector3(s * SX, 1.38f, -0.6f), new Vector3(0.34f, 0.2f, 0.1f), mSeatHi);
            }
            // dashboard with gauge cluster and vents
            Cube(c, new Vector3(0, 0.98f, 0.85f), new Vector3(2.0f, 0.28f, 0.32f), mDash);
            Cube(c, new Vector3(0, 1.14f, 0.78f), new Vector3(2.0f, 0.06f, 0.4f), mDash);
            Cube(c, new Vector3(-SX, 1.17f, 0.64f), new Vector3(0.36f, 0.12f, 0.03f), mDial);
            for (int i = 0; i < 3; i++) Cube(c, new Vector3(0.1f + i * 0.14f, 1.0f, 0.68f), new Vector3(0.1f, 0.03f, 0.02f), mMetal);
            Cube(c, new Vector3(0, 0.78f, 0.2f), new Vector3(0.2f, 0.18f, 1.0f), mDash);  // center console
            Cube(c, new Vector3(0.05f, 0.9f, 0.1f), new Vector3(0.04f, 0.2f, 0.04f), mMetal); // gear stick
            Sph(c, new Vector3(0.05f, 1.02f, 0.1f), Vector3.one * 0.1f, mDark);
            // door panels
            Cube(c, new Vector3(-1.0f, 0.88f, -0.1f), new Vector3(0.1f, 0.5f, 1.9f), mDash);
            Cube(c, new Vector3(1.0f, 0.88f, -0.1f), new Vector3(0.1f, 0.5f, 1.9f), mDash);
            }

            if (modelCar)
            {
                // seat under the pedal player so he never floats
                var mPS = Mat(new Color(0.2f, 0.18f, 0.18f));
                Cube(c, new Vector3(SX, 0.66f, PedHipZ + 0.02f), new Vector3(0.62f, 0.14f, 0.62f), mPS);
                Cube(c, new Vector3(SX, 0.98f, PedHipZ - 0.32f), new Vector3(0.62f, 0.6f, 0.12f), mPS, new Vector3(-8, 0, 0));
            }

            // steering wheel
            var sp = new GameObject("SteeringPivot");
            sp.transform.SetParent(c, false);
            sp.transform.localPosition = new Vector3(-SX, 1.18f, 0.5f);
            steeringPivot = sp.transform;
            if (modelCar)
            {
                steerTilt = Quaternion.FromToRotation(Vector3.forward, modelWheelN);
                steeringPivot.localRotation = steerTilt;
                modelSteer.SetParent(steeringPivot, false);
                modelSteer.localPosition = Vector3.zero;
                modelSteer.localRotation = Quaternion.Inverse(steerTilt);
                modelSteer.localScale = Vector3.one / cs;
                if (modelSteer.GetComponent<MeshFilter>() == null) BuildProcWheel(modelSteer, modelWheelR);
                handRad = Mathf.Clamp(modelWheelR / cs * 0.92f, 0.12f, 0.3f);
            }
            else {
            var mWheel = Mat(new Color(0.07f, 0.07f, 0.08f));
            var mSpoke = Mat(new Color(0.72f, 0.74f, 0.78f));
            var mInsert = Mat(new Color(0.1f, 0.1f, 0.11f));
            for (int i = 0; i < 28; i++)
            {
                float a = i / 28f * Mathf.PI * 2f;
                if (Mathf.Abs(a - Mathf.PI / 2f) < 0.08f) continue; // gap for the red marker
                Cube(steeringPivot, new Vector3(Mathf.Cos(a) * 0.25f, Mathf.Sin(a) * 0.25f, 0), new Vector3(0.1f, 0.07f, 0.08f), mWheel, new Vector3(0, 0, a * Mathf.Rad2Deg + 90f));
            }
            Cube(steeringPivot, new Vector3(0, 0.25f, 0), new Vector3(0.05f, 0.075f, 0.085f), Mat(new Color(0.9f, 0.08f, 0.08f), 0.6f));
            // three metal spokes: left, right (slightly below horizontal) and bottom
            Cube(steeringPivot, new Vector3(-0.13f, -0.02f, 0), new Vector3(0.2f, 0.07f, 0.035f), mSpoke, new Vector3(0, 0, 8));
            Cube(steeringPivot, new Vector3(0.13f, -0.02f, 0), new Vector3(0.2f, 0.07f, 0.035f), mSpoke, new Vector3(0, 0, -8));
            Cube(steeringPivot, new Vector3(0, -0.13f, 0), new Vector3(0.08f, 0.2f, 0.035f), mSpoke);
            Cube(steeringPivot, new Vector3(-0.17f, -0.03f, 0.02f), new Vector3(0.07f, 0.04f, 0.02f), mInsert);
            Cube(steeringPivot, new Vector3(0.17f, -0.03f, 0.02f), new Vector3(0.07f, 0.04f, 0.02f), mInsert);
            Cube(steeringPivot, new Vector3(0, -0.17f, 0.02f), new Vector3(0.04f, 0.07f, 0.02f), mInsert);
            Sph(steeringPivot, new Vector3(0, 0, 0.01f), new Vector3(0.17f, 0.17f, 0.08f), mWheel);
            Sph(steeringPivot, new Vector3(0, 0, 0.03f), new Vector3(0.12f, 0.12f, 0.04f), Mat(new Color(0.16f, 0.16f, 0.18f)));
            Cube(c, new Vector3(-SX, 1.05f, 0.62f), new Vector3(0.07f, 0.07f, 0.3f), mMetal, new Vector3(20, 0, 0)); // column
            steeringPivot.localRotation = Quaternion.Euler(-20, 0, 0);
            }

            // pedals under the right seat player's feet
            brakePedal = BuildPad(c, new Vector3(SX - 0.17f, 0.7f, 0.58f), 0.2f, 0.17f, new Color(1f, 0.1f, 0.1f));
            gasPedal = BuildPad(c, new Vector3(SX + 0.18f, 0.7f, 0.58f), 0.14f, 0.26f, new Color(0.1f, 1f, 0.2f));
            brakePedal.localRotation = Quaternion.Euler(-35, 0, 0);
            gasPedal.localRotation = Quaternion.Euler(-35, 0, 0);

            wheelFig = MakeFig(c, new Vector3(-SX, 0.82f, -0.14f), new Color(0.2f, 0.45f, 0.95f), new Color(1f, 1f, 1f), new Color(0.2f, 0.25f, 0.45f), new Color(0.82f, 0.6f, 0.45f), new Color(0.18f, 0.1f, 0.06f), false);
            pedalsFig = MakeFig(c, new Vector3(SX, 0.82f, PedHipZ), new Color(1f, 0.55f, 0.1f), new Color(0.2f, 0.2f, 0.2f), new Color(0.35f, 0.3f, 0.25f), new Color(1f, 0.85f, 0.72f), new Color(1f, 0.35f, 0.1f), true);
        }

        // brushed-metal pedal pad with dark rubber slats and a glowing coloured border
        public static Transform BuildPad(Transform parent, Vector3 pos, float w, float len, Color glow)
        {
            var g = new GameObject("Pad").transform; g.SetParent(parent, false); g.localPosition = pos;
            P(PrimitiveType.Cube, g, Vector3.zero, new Vector3(w * 1.14f, 0.03f, len * 1.1f), Mat(glow, 0.9f));
            P(PrimitiveType.Cube, g, new Vector3(0, 0.012f, 0), new Vector3(w, 0.03f, len * 0.94f), Mat(new Color(0.7f, 0.72f, 0.76f)));
            var dark = Mat(new Color(0.07f, 0.07f, 0.08f));
            int n = len > 0.2f ? 6 : 4;
            for (int i = 0; i < n; i++)
            {
                float z = Mathf.Lerp(-len * 0.38f, len * 0.38f, i / (float)(n - 1));
                float ww = w * (0.55f + 0.3f * i / (float)(n - 1));
                P(PrimitiveType.Cube, g, new Vector3(0, 0.03f, z), new Vector3(ww, 0.02f, len * 0.07f), dark, default(Vector3), false);
            }
            return g;
        }

        // ---------- headlight beams (lights on) ----------
        void BuildBeams(Transform r, VehicleDef d)
        {
            beamMat = Glassy(new Color(1f, 0.95f, 0.7f, 0.10f));
            beamMat.SetFloat("_Emis", 1f);
            if (!Lights) return;
            float front = frontZ, hy = headY, hx = headX;
            beamL = P(PrimitiveType.Sphere, r, new Vector3(-hx, hy, front + 3.2f), new Vector3(0.7f, 0.5f, 7f), beamMat, Vector3.zero, false);
            beamR = P(PrimitiveType.Sphere, r, new Vector3(hx, hy, front + 3.2f), new Vector3(0.7f, 0.5f, 7f), beamMat, Vector3.zero, false);
            glowMat = Glassy(new Color(1f, 0.95f, 0.65f, 0.16f)); glowMat.SetFloat("_Emis", 1f);
            groundGlow = P(PrimitiveType.Quad, r, new Vector3(0, 0.05f, front + 4.2f), new Vector3(2.6f, 7.5f, 1f), glowMat, new Vector3(90, 0, 0), false);
        }

        public static bool Lights;
        const float PedHipZ = -0.42f;
        float frontZ = 2.2f, headY = 0.72f, headX = 0.6f;

        // ---------- car-like bodies ----------
        void BuildCar(Transform r, VehicleDef d, Material mBody, Material mTrim, Material mDark, Material mChrome, Material mGlass,
            Material mTire, Material mRim, Material mWhite, Material mHead, Material mAmber, out float cs, out float cz, out float floorY)
        {
            float L = 4.4f, W = 1.86f, gc = 0.30f, wr = 0.37f, wz = 1.38f;
            float cabBase = 0.84f, cabZ = -0.05f, cabL = 1.9f, cabH = 0.62f, lean = 28f;
            bool roof = true;
            cs = 0.6f; cz = 0.12f; floorY = 0.5f;
            switch (d.kind)
            {
                case Kind.SUV: L = 4.6f; W = 1.96f; gc = 0.38f; wr = 0.43f; wz = 1.45f; cabBase = 0.98f; cabZ = -0.25f; cabL = 2.5f; cabH = 0.74f; lean = 14f; cs = 0.66f; cz = 0.05f; floorY = 0.6f; break;
                case Kind.Pickup: L = 5.0f; W = 1.96f; gc = 0.38f; wr = 0.43f; wz = 1.55f; cabBase = 0.98f; cabZ = 0.62f; cabL = 1.5f; cabH = 0.72f; lean = 20f; cs = 0.62f; cz = 0.8f; floorY = 0.58f; break;
                case Kind.Sports: L = 4.3f; W = 1.98f; gc = 0.22f; wr = 0.36f; wz = 1.32f; cabBase = 0.66f; cabZ = 0.2f; cabL = 1.3f; cabH = 0.4f; lean = 38f; roof = false; cs = 0.82f; cz = 0.2f; floorY = 0.42f; break;
                case Kind.Van: L = 4.7f; W = 1.96f; gc = 0.34f; wr = 0.4f; wz = 1.45f; cabBase = 0.9f; cabZ = -0.2f; cabL = 3.1f; cabH = 0.95f; lean = 18f; cs = 0.66f; cz = 0.5f; floorY = 0.58f; break;
            }
            float hl = L / 2f;
            frontZ = hl - 0.05f;
            float lowerH = cabBase - gc;
            bool van = d.kind == Kind.Van, pick = d.kind == Kind.Pickup, sports = d.kind == Kind.Sports;

            // lower body, hood, trunk
            Cube(r, new Vector3(0, gc + lowerH * 0.5f, 0), new Vector3(W * 0.94f, lowerH, L * 0.98f), mBody);
            Cube(r, new Vector3(0, gc + 0.07f, 0), new Vector3(W * 0.97f, 0.1f, L * 0.9f), mTrim); // rocker/sill
            if (!van)
            {
                float hoodLen = hl - (cabZ + cabL / 2f) + 0.25f;
                Sph(r, new Vector3(0, cabBase - 0.04f, hl - hoodLen / 2f - 0.1f), new Vector3(W * 0.93f, 0.34f, hoodLen), mBody);
                Cube(r, new Vector3(0, cabBase + 0.1f, hl - hoodLen / 2f - 0.1f), new Vector3(0.5f, 0.012f, hoodLen * 0.8f), mTrim); // hood stripe
            }
            if (!pick && !van)
            {
                float tl = (cabZ - cabL / 2f) + hl + 0.2f;
                Sph(r, new Vector3(0, cabBase - 0.05f, -hl + tl / 2f + 0.05f), new Vector3(W * 0.93f, 0.3f, tl), mBody);
            }
            // bumpers, grille, plates
            Cube(r, new Vector3(0, gc + 0.12f, hl - 0.04f), new Vector3(W * 0.96f, 0.16f, 0.16f), mDark);
            Cube(r, new Vector3(0, gc + 0.12f, -hl + 0.04f), new Vector3(W * 0.96f, 0.16f, 0.16f), mDark);
            Cube(r, new Vector3(0, cabBase - 0.2f, hl + 0.005f), new Vector3(0.78f, 0.17f, 0.04f), mDark);
            for (int i = -2; i <= 2; i++) Cube(r, new Vector3(i * 0.14f, cabBase - 0.2f, hl + 0.03f), new Vector3(0.015f, 0.15f, 0.015f), mChrome);
            Cube(r, new Vector3(0, gc + 0.14f, hl + 0.05f), new Vector3(0.38f, 0.14f, 0.02f), mWhite);
            Cube(r, new Vector3(0, gc + 0.16f, -hl - 0.02f), new Vector3(0.38f, 0.14f, 0.02f), mWhite);
            // lights
            headX = W * 0.31f; headY = cabBase - 0.1f;
            foreach (int s in new[] { -1, 1 })
            {
                Sph(r, new Vector3(s * headX, headY, hl - 0.05f), new Vector3(0.34f, 0.18f, 0.14f), mHead);
                Sph(r, new Vector3(s * headX * 1.45f, headY - 0.02f, hl - 0.1f), new Vector3(0.12f, 0.1f, 0.12f), mAmber);
                Cube(r, new Vector3(s * (headX + 0.02f), headY - 0.2f, hl - 0.03f), new Vector3(0.28f, 0.05f, 0.04f), mHead);
                Cube(r, new Vector3(s * W * 0.31f, cabBase - 0.06f, -hl + 0.02f), new Vector3(0.38f, 0.16f, 0.06f), tailMat);
                Cube(r, new Vector3(s * (W * 0.31f), cabBase - 0.2f, -hl + 0.02f), new Vector3(0.2f, 0.06f, 0.04f), mWhite);
                // mirrors
                Cube(r, new Vector3(s * (W / 2f + 0.04f), cabBase + 0.22f, cabZ + cabL / 2f - 0.05f), new Vector3(0.14f, 0.11f, 0.08f), mBody);
                Cube(r, new Vector3(s * (W / 2f - 0.02f), cabBase + 0.16f, cabZ + cabL / 2f - 0.05f), new Vector3(0.05f, 0.05f, 0.05f), mDark);
                // door seams + handles
                foreach (float zz in new[] { cabZ + cabL * 0.28f, cabZ - cabL * 0.22f })
                    Cube(r, new Vector3(s * (W * 0.47f + 0.005f), gc + lowerH * 0.55f, zz), new Vector3(0.01f, lowerH * 0.85f, 0.014f), mDark);
                Cube(r, new Vector3(s * (W * 0.47f + 0.015f), cabBase - 0.12f, cabZ + 0.2f), new Vector3(0.03f, 0.03f, 0.2f), mChrome);
                // wheel flares and wheels
                int fi = s < 0 ? 0 : 1;
                Sph(r, new Vector3(s * (W / 2f - 0.14f), gc + wr + 0.12f, wz), new Vector3(0.42f, wr * 1.45f, wr * 2.7f), mBody);
                Sph(r, new Vector3(s * (W / 2f - 0.14f), gc + wr + 0.12f, -wz), new Vector3(0.42f, wr * 1.45f, wr * 2.7f), mBody);
                MakeWheel(r, fi, new Vector3(s * (W / 2f - 0.14f), wr, wz), wr, 0.28f, mTire, mRim, mChrome);
                MakeWheel(r, 2 + fi, new Vector3(s * (W / 2f - 0.14f), wr, -wz), wr, 0.28f, mTire, mRim, mChrome);
            }

            // cabin
            if (van)
            {
                float vh = cabH + 0.0f;
                Cube(r, new Vector3(0, cabBase + vh / 2f, cabZ - 0.3f), new Vector3(W * 0.94f, vh, cabL - 0.6f), mBody);
                Cube(r, new Vector3(0, cabBase + vh + 0.03f, cabZ - 0.3f), new Vector3(W * 0.9f, 0.06f, cabL - 0.5f), mTrim);
                float front = cabZ - 0.3f + (cabL - 0.6f) / 2f;
                float ltan = Mathf.Tan(lean * Mathf.Deg2Rad);
                Sph(r, new Vector3(0, cabBase - 0.04f, front + 0.55f), new Vector3(W * 0.93f, 0.34f, 1.1f), mBody);
                Pane(r, new Vector3(0, cabBase + vh * 0.5f - 0.05f, front + 0.12f), new Vector3(W * 0.84f, vh * 0.78f / Mathf.Cos(lean * Mathf.Deg2Rad), 0.02f), mGlass, new Vector3(-lean * 0.8f, 0, 0));
                foreach (int s in new[] { -1, 1 })
                {
                    Pane(r, new Vector3(s * (W * 0.47f), cabBase + vh * 0.58f, front - 0.5f), new Vector3(0.02f, vh * 0.55f, 1.0f), mGlass);
                    Cube(r, new Vector3(s * (W * 0.47f + 0.005f), cabBase + vh * 0.3f, cabZ - 0.8f), new Vector3(0.012f, vh * 0.5f, 0.02f), mDark);
                }
                Cube(r, new Vector3(0, cabBase + vh * 0.05f, -hl + 0.07f), new Vector3(0.012f, vh * 0.9f, 0.02f), mDark);
                Cube(r, new Vector3(0, cabBase + vh + 0.1f, cabZ - 0.2f), new Vector3(W * 0.7f, 0.07f, 0.12f), mChrome);
            }
            else
            {
                float ltan = Mathf.Tan(lean * Mathf.Deg2Rad);
                float cosL = Mathf.Cos(lean * Mathf.Deg2Rad);
                float zF = cabZ + cabL / 2f, zR = cabZ - cabL / 2f;
                float zFt = zF - cabH * ltan, zRt = zR + cabH * ltan;
                if (pick) zRt = zR + cabH * 0.05f;
                float yMid = cabBase + cabH / 2f;
                // windshield and rear window
                Pane(r, new Vector3(0, yMid, (zF + zFt) / 2f), new Vector3(W * 0.84f, cabH / cosL, 0.02f), mGlass, new Vector3(-lean, 0, 0));
                if (roof)
                    Pane(r, new Vector3(0, yMid, (zR + zRt) / 2f), new Vector3(W * 0.82f, cabH / (pick ? 1f : cosL), 0.02f), mGlass, new Vector3(pick ? 0 : lean, 0, 0));
                foreach (int s in new[] { -1, 1 })
                {
                    float x = s * W * 0.43f;
                    if (roof)
                    {
                        Pane(r, new Vector3(x, yMid, (zFt + zRt) / 2f), new Vector3(0.02f, cabH * 0.96f, (zFt - zRt) * 0.96f), mGlass);
                        Cube(r, new Vector3(x, yMid, (zF + zFt) / 2f), new Vector3(0.07f, cabH / cosL, 0.07f), mBody, new Vector3(-lean, 0, 0)); // A pillar
                        Cube(r, new Vector3(x, yMid, (zR + zRt) / 2f), new Vector3(0.09f, cabH / (pick ? 1f : cosL), 0.09f), mBody, new Vector3(pick ? 0 : lean, 0, 0)); // C pillar
                        Cube(r, new Vector3(x, yMid, cabZ - 0.1f), new Vector3(0.07f, cabH * 0.96f, 0.07f), mBody); // B pillar
                        // fill panel under side glass
                        Cube(r, new Vector3(x, cabBase + 0.03f, cabZ), new Vector3(0.07f, 0.07f, cabL * 0.98f), mBody);
                    }
                    else
                    {
                        Cube(r, new Vector3(s * (W * 0.45f), yMid, (zF + zFt) / 2f), new Vector3(0.07f, cabH / cosL, 0.07f), mChrome, new Vector3(-lean, 0, 0));
                    }
                }
                if (roof)
                {
                    float rl = zFt - zRt + 0.12f;
                    Cube(r, new Vector3(0, cabBase + cabH + 0.04f, (zFt + zRt) / 2f), new Vector3(W * 0.88f, 0.08f, rl), mBody);
                    Sph(r, new Vector3(0, cabBase + cabH + 0.06f, (zFt + zRt) / 2f), new Vector3(W * 0.84f, 0.1f, rl * 0.96f), mBody);
                    if (d.kind == Kind.SUV)
                    {
                        foreach (int s in new[] { -1, 1 }) Cube(r, new Vector3(s * W * 0.34f, cabBase + cabH + 0.14f, (zFt + zRt) / 2f), new Vector3(0.05f, 0.07f, rl * 0.92f), mDark);
                        for (int i = 0; i < 4; i++) Cube(r, new Vector3(0, cabBase + cabH + 0.17f, zRt + 0.2f + i * (rl - 0.5f) / 3f), new Vector3(W * 0.68f, 0.035f, 0.05f), mDark);
                    }
                    if (d.kind == Kind.Taxi)
                    {
                        Cube(r, new Vector3(0, cabBase + cabH + 0.2f, (zFt + zRt) / 2f), new Vector3(0.62f, 0.16f, 0.26f), mWhite);
                        Cube(r, new Vector3(0, cabBase + cabH + 0.2f, (zFt + zRt) / 2f + 0.14f), new Vector3(0.5f, 0.1f, 0.01f), Mat(new Color(0.1f, 0.1f, 0.12f)));
                        for (int i = 0; i < 12; i++)
                        {
                            var chk = (i % 2 == 0) ? mDark : mWhite;
                            foreach (int s in new[] { -1, 1 }) Cube(r, new Vector3(s * (W * 0.472f), gc + lowerH * 0.6f, -hl * 0.9f + i * 0.32f), new Vector3(0.006f, 0.08f, 0.16f), chk);
                        }
                    }
                    if (d.kind == Kind.Police)
                    {
                        var mRed = Mat(new Color(1f, 0.12f, 0.1f), 1f); var mBlue = Mat(new Color(0.15f, 0.35f, 1f), 1f);
                        float lz = (zFt + zRt) / 2f;
                        Cube(r, new Vector3(0, cabBase + cabH + 0.15f, lz), new Vector3(0.9f, 0.08f, 0.3f), mDark);
                        Cube(r, new Vector3(-0.22f, cabBase + cabH + 0.22f, lz), new Vector3(0.4f, 0.1f, 0.26f), mRed);
                        Cube(r, new Vector3(0.22f, cabBase + cabH + 0.22f, lz), new Vector3(0.4f, 0.1f, 0.26f), mBlue);
                        foreach (int s in new[] { -1, 1 })
                        {
                            Cube(r, new Vector3(s * (W * 0.472f), gc + lowerH * 0.55f, cabZ + 0.4f), new Vector3(0.008f, lowerH * 0.8f, 1.3f), mWhite);
                            Cube(r, new Vector3(s * (W * 0.472f), gc + lowerH * 0.55f, cabZ - 0.95f), new Vector3(0.008f, lowerH * 0.8f, 0.9f), mWhite);
                        }
                        Cube(r, new Vector3(0, cabBase + 0.1f, hl - 0.2f), new Vector3(W * 0.5f, 0.02f, 0.4f), mWhite);
                    }
                }
                else
                {
                    // roadster: roll hoops, tonneau, spoiler
                    foreach (int s in new[] { -1, 1 }) Cube(r, new Vector3(s * 0.45f, cabBase + 0.28f, cabZ - 0.7f), new Vector3(0.08f, 0.55f, 0.08f), mChrome);
                    Cube(r, new Vector3(0, cabBase + 0.55f, cabZ - 0.7f), new Vector3(1.0f, 0.07f, 0.08f), mChrome);
                    Cube(r, new Vector3(0, cabBase + 0.2f, -hl + 0.2f), new Vector3(W * 0.9f, 0.05f, 0.4f), mDark);
                    foreach (int s in new[] { -1, 1 }) Cube(r, new Vector3(s * W * 0.34f, cabBase + 0.1f, -hl + 0.25f), new Vector3(0.06f, 0.2f, 0.12f), mDark);
                    Cube(r, new Vector3(0, cabBase + 0.0f, hl * 0.2f), new Vector3(0.32f, 0.01f, L * 0.8f), mWhite);
                }
                if (pick)
                {
                    // open bed behind the cab
                    float bedZ = (zR - 0.1f - hl + 0.1f) / 2f - 0.05f;
                    float bedL = (zR - 0.05f) - (-hl + 0.05f);
                    Cube(r, new Vector3(0, cabBase - 0.12f, bedZ + 0.02f), new Vector3(W * 0.86f, 0.06f, bedL), mDark);
                    foreach (int s in new[] { -1, 1 })
                    {
                        Cube(r, new Vector3(s * W * 0.46f, cabBase + 0.06f, bedZ), new Vector3(0.08f, 0.36f, bedL), mBody);
                        Cube(r, new Vector3(s * W * 0.46f, cabBase + 0.25f, bedZ), new Vector3(0.1f, 0.04f, bedL), mTrim);
                    }
                    Cube(r, new Vector3(0, cabBase + 0.06f, -hl + 0.06f), new Vector3(W * 0.9f, 0.36f, 0.08f), mBody);
                    Cube(r, new Vector3(0, cabBase + 0.06f, zR - 0.02f), new Vector3(W * 0.9f, 0.36f, 0.08f), mBody);
                    Cube(r, new Vector3(0.3f, cabBase - 0.02f, bedZ - 0.4f), new Vector3(0.5f, 0.2f, 0.5f), Mat(new Color(0.7f, 0.5f, 0.25f)));
                }
            }
        }

        // ---------- tractor ----------
        void BuildTractor(Transform r, VehicleDef d, Material mBody, Material mDark, Material mChrome, Material mTire, Material mRim, Material mGlass, Material mHead,
            out float cs, out float cz, out float floorY)
        {
            var mYellow = Mat(new Color(1f, 0.82f, 0.1f));
            var mHub = Mat(new Color(0.95f, 0.75f, 0.1f));
            cs = 0.85f; cz = -0.55f; floorY = 1.0f;
            frontZ = 2.1f; headY = 1.0f; headX = 0.5f;
            Cube(r, new Vector3(0, 0.75f, 0.2f), new Vector3(1.0f, 0.3f, 3.6f), mDark); // chassis
            Cube(r, new Vector3(0, 1.1f, 1.15f), new Vector3(1.05f, 0.85f, 1.75f), mBody);  // engine hood
            Sph(r, new Vector3(0, 1.5f, 1.2f), new Vector3(0.95f, 0.3f, 1.6f), mBody);
            Cube(r, new Vector3(0, 1.0f, 2.08f), new Vector3(0.9f, 0.6f, 0.08f), mDark);  // grille
            for (int i = -3; i <= 3; i++) Cube(r, new Vector3(i * 0.12f, 1.0f, 2.13f), new Vector3(0.02f, 0.55f, 0.02f), mChrome);
            Cube(r, new Vector3(0, 0.82f, 0.4f), new Vector3(1.3f, 0.12f, 1.0f), mDark); // platform
            Cap(r, new Vector3(0.38f, 1.95f, 0.75f), new Vector3(0.1f, 0.6f, 0.1f), mChrome); // exhaust
            Cube(r, new Vector3(0, 1.3f, -0.55f), new Vector3(1.5f, 0.1f, 1.5f), mBody); // fenders base
            Cube(r, new Vector3(0, 0.9f, -0.55f), new Vector3(1.0f, 0.1f, 1.4f), mDark);
            // canopy frame
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
                    Cube(r, new Vector3(sx * 0.7f, 2.1f, -0.55f + sz * 0.65f), new Vector3(0.07f, 1.6f, 0.07f), mChrome);
            Cube(r, new Vector3(0, 2.92f, -0.55f), new Vector3(1.6f, 0.09f, 1.6f), mBody);
            Pane(r, new Vector3(0, 2.25f, 0.1f), new Vector3(1.3f, 0.85f, 0.02f), mGlass);
            foreach (int s in new[] { -1, 1 })
            {
                Sph(r, new Vector3(s * 0.4f, 1.0f, 2.05f), new Vector3(0.28f, 0.2f, 0.16f), mHead);
                // big rear wheels with fenders; small front wheels
                Sph(r, new Vector3(s * 1.0f, 1.25f, -0.55f), new Vector3(0.5f, 0.75f, 1.9f), mBody);
                MakeWheel(r, s < 0 ? 2 : 3, new Vector3(s * 1.0f, 0.78f, -0.55f), 0.78f, 0.5f, mTire, mRim, mHub);
                MakeWheel(r, s < 0 ? 0 : 1, new Vector3(s * 0.68f, 0.42f, 1.55f), 0.42f, 0.3f, mTire, mRim, mHub);
                Cube(r, new Vector3(s * 0.55f, 0.9f, 0.75f), new Vector3(0.06f, 0.06f, 1.7f), mChrome, new Vector3(0, s * -6f, 0));
            }
            Sph(r, new Vector3(0, 0.05f, 0), Vector3.zero, mDark);
            tailBase = 0.6f;
            Cube(r, new Vector3(-0.5f, 1.45f, -1.28f), new Vector3(0.3f, 0.15f, 0.06f), tailMat);
            Cube(r, new Vector3(0.5f, 1.45f, -1.28f), new Vector3(0.3f, 0.15f, 0.06f), tailMat);
        }

        // ---------- fire truck ----------
        void BuildFire(Transform r, VehicleDef d, Material mBody, Material mDark, Material mChrome, Material mTire, Material mRim, Material mGlass, Material mHead, Material mWhite,
            out float cs, out float cz, out float floorY)
        {
            float W = 2.1f, L = 6.6f, hl = L / 2f;
            cs = 0.66f; cz = 2.35f; floorY = 0.95f;
            frontZ = hl - 0.05f; headY = 0.95f; headX = 0.7f;
            var mTrim = Mat(new Color(0.55f, 0.04f, 0.04f));
            var mAmber = Mat(new Color(1f, 0.6f, 0.1f), 0.7f);
            var mRed = Mat(new Color(1f, 0.15f, 0.1f), 1f); var mBlue = Mat(new Color(0.2f, 0.4f, 1f), 1f);
            Cube(r, new Vector3(0, 0.6f, 0), new Vector3(W * 0.94f, 0.5f, L * 0.98f), mDark); // chassis
            // cab
            Cube(r, new Vector3(0, 1.35f, 2.3f), new Vector3(W * 0.94f, 1.5f, 1.9f), mBody);
            Cube(r, new Vector3(0, 0.78f, 3.28f), new Vector3(W * 0.96f, 0.3f, 0.16f), mDark);
            Pane(r, new Vector3(0, 1.62f, 3.26f), new Vector3(W * 0.82f, 0.8f, 0.02f), mGlass, new Vector3(-8, 0, 0));
            Cube(r, new Vector3(0, 1.3f, 3.27f), new Vector3(W * 0.7f, 0.22f, 0.03f), mDark);
            foreach (int s in new[] { -1, 1 })
            {
                Pane(r, new Vector3(s * W * 0.475f, 1.62f, 2.45f), new Vector3(0.02f, 0.75f, 1.2f), mGlass);
                Sph(r, new Vector3(s * 0.7f, 0.95f, hl - 0.1f), new Vector3(0.36f, 0.2f, 0.14f), mHead);
                Cube(r, new Vector3(s * 0.85f, 0.95f, -hl + 0.02f), new Vector3(0.3f, 0.16f, 0.06f), tailMat);
                Cube(r, new Vector3(s * (W / 2f + 0.05f), 1.55f, 3.0f), new Vector3(0.14f, 0.3f, 0.1f), mDark);
                int fi = s < 0 ? 0 : 1;
                Sph(r, new Vector3(s * (W / 2f - 0.15f), 0.82f, 2.35f), new Vector3(0.46f, 1.0f, 1.45f), mBody);
                MakeWheel(r, fi, new Vector3(s * (W / 2f - 0.17f), 0.5f, 2.35f), 0.52f, 0.34f, mTire, mRim, mChrome);
                MakeWheel(r, 2 + fi, new Vector3(s * (W / 2f - 0.17f), 0.5f, -1.8f), 0.52f, 0.34f, mTire, mRim, mChrome);
                Sph(r, new Vector3(s * (W / 2f - 0.15f), 0.82f, -1.8f), new Vector3(0.46f, 1.0f, 1.45f), mBody);
                Cube(r, new Vector3(s * (W * 0.47f + 0.005f), 1.1f, -0.9f), new Vector3(0.01f, 0.9f, 3.6f), mWhite);
            }
            // equipment body
            Cube(r, new Vector3(0, 1.35f, -1.15f), new Vector3(W * 0.94f, 1.5f, 3.9f), mBody);
            Cube(r, new Vector3(0, 0.95f, -1.15f), new Vector3(W * 0.96f, 0.08f, 3.92f), mWhite);
            for (int i = 0; i < 3; i++) foreach (int s in new[] { -1, 1 })
                    Cube(r, new Vector3(s * (W * 0.472f), 1.45f, -2.4f + i * 1.2f), new Vector3(0.008f, 0.6f, 0.9f), mTrim);
            // ladder on top and light bar
            Cube(r, new Vector3(-0.3f, 2.2f, -1.2f), new Vector3(0.06f, 0.06f, 3.8f), mChrome);
            Cube(r, new Vector3(0.3f, 2.2f, -1.2f), new Vector3(0.06f, 0.06f, 3.8f), mChrome);
            for (int i = 0; i < 12; i++) Cube(r, new Vector3(0, 2.2f, -2.9f + i * 0.32f), new Vector3(0.6f, 0.04f, 0.04f), mChrome);
            Cube(r, new Vector3(0, 2.2f, 2.5f), new Vector3(1.4f, 0.1f, 0.3f), mDark);
            Cube(r, new Vector3(-0.35f, 2.28f, 2.5f), new Vector3(0.5f, 0.1f, 0.26f), mRed);
            Cube(r, new Vector3(0.35f, 2.28f, 2.5f), new Vector3(0.5f, 0.1f, 0.26f), mBlue);
            Cube(r, new Vector3(0, 0.58f, hl - 0.04f), new Vector3(W * 0.96f, 0.2f, 0.16f), mChrome);
            tailBase = 0.55f;
        }

        // ---------- animation ----------
        public bool studio;
        public Transform SteerT { get { return steeringPivot; } }
        public Transform FigT(bool left) { return left ? wheelFig.g : pedalsFig.g; }
        // studio view for character close-ups: hide the car shell, keep one figure + its controls
        public void StudioOnly(bool left)
        {
            studio = true;
            var fig = FigT(left);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                bool keep = r.transform.IsChildOf(fig) || (left && r.transform.IsChildOf(steeringPivot)) || (!left && (r.transform.IsChildOf(gasPedal) || r.transform.IsChildOf(brakePedal)));
                r.enabled = keep;
            }
        }

        public float ClipWorldY() { return root.transform.TransformPoint(modelWheelPos).y - 0.04f; }

        public void Apply(Vector3 pos, float heading, float steer, float speed, float dt)
        {
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0, heading, 0);
            spin += speed / 0.4f * Mathf.Rad2Deg * dt;
            float sy = steer * 28f;
            for (int i = 0; i < wheelCount; i++)
            {
                if (hub[i] == null) continue;
                hub[i].localRotation = Quaternion.Euler(0, i < 2 ? sy : 0f, 0);
                spinT[i].localRotation = Quaternion.Euler(spin, 0, 0);
            }
            if (tailMat != null)
            {
                tailMat.color = Color.Lerp(new Color(0.55f, 0.04f, 0.05f), new Color(1f, 0.1f, 0.08f), brakeInput);
                tailMat.SetFloat("_Emis", Mathf.Lerp(0.15f, 1f, brakeInput));
            }
            if (steeringPivot == null) return;
            steeringPivot.localRotation = steerTilt * Quaternion.AngleAxis(-steer * 140f, Vector3.forward);

            gasPedal.localRotation = Quaternion.Euler(-35 + gasInput * 14f, 0, 0);
            brakePedal.localRotation = Quaternion.Euler(-35 + brakeInput * 14f, 0, 0);

            wobble += dt * (3f + Mathf.Abs(speed) * 0.35f);
            float v01 = Mathf.Clamp01(Mathf.Abs(speed) / 10f);
            float lean = steer * v01;
            float bob = Mathf.Sin(wobble) * 0.03f * Mathf.Clamp01(Mathf.Abs(speed) / 8f);
            float sway = Mathf.Sin(wobble * 0.7f) * 4f * Mathf.Clamp01(Mathf.Abs(speed) / 12f);
            wheelFig.g.localRotation = Quaternion.Euler(sway * 0.5f, 0, -lean * 14f + sway);
            pedalsFig.g.localRotation = Quaternion.Euler(-gasInput * 6f + brakeInput * 12f, 0, -lean * 10f - sway);
            wheelFig.g.localPosition = new Vector3(-SX, 0.82f + bob, -0.14f);
            pedalsFig.g.localPosition = new Vector3(SX, 0.82f + bob, PedHipZ);

            // faces: blink, mouth opens with speed, heads look into turns
            blinkT -= dt;
            float blink = blinkT < 0.12f ? 0.1f : 1f;
            if (blinkT < 0f) blinkT = 2f + Mathf.Abs(Mathf.Sin(Time.time * 1.7f)) * 3f;
            float mouth = 0.5f + v01 * 1.4f + brakeInput * 0.8f;
            foreach (var f in new[] { wheelFig, pedalsFig })
            {
                f.eyeL.localScale = new Vector3(1, blink, 1); f.eyeR.localScale = new Vector3(1, blink, 1);
                f.mouth.localScale = new Vector3(1f, 0.8f + 0.35f * mouth, 1f);
                f.head.localRotation = Quaternion.Euler(-brakeInput * 8f + gasInput * 4f, steer * 20f, -lean * 8f);
            }

            // wheel figure: hands follow the rim, feet rest
            Vector3 hl = wheelFig.g.InverseTransformPoint(steeringPivot.TransformPoint(new Vector3(-handRad, 0.04f, 0)));
            Vector3 hr = wheelFig.g.InverseTransformPoint(steeringPivot.TransformPoint(new Vector3(handRad, 0.04f, 0)));
            if (wheelFig.mod)
            {
                ArmGrip(wheelFig, -1, steeringPivot, wheelFig.g.InverseTransformPoint(steeringPivot.TransformPoint(new Vector3(-handRad, 0f, 0))));
                ArmGrip(wheelFig, 1, steeringPivot, wheelFig.g.InverseTransformPoint(steeringPivot.TransformPoint(new Vector3(handRad, 0f, 0))));
            }
            else { Arm(wheelFig, -1, hl, 0.02f); Arm(wheelFig, 1, hr, 0.02f); }
            Leg(wheelFig, -1, new Vector3(-0.1f, -0.34f, 0.72f), 10f);
            Leg(wheelFig, 1, new Vector3(0.1f, -0.34f, 0.72f), 10f);

            // pedals figure: hands flail, feet press pedals
            float fa = Mathf.Sin(wobble * 1.3f) * 0.05f;
            if (pedalsFig.mod) { Arm(pedalsFig, -1, new Vector3(-0.2f, 0.02f + fa, 0.34f), 0.0f); Arm(pedalsFig, 1, new Vector3(0.2f, 0.06f - fa, 0.36f), 0.0f); }
            else { Arm(pedalsFig, -1, new Vector3(-0.3f, 0.7f + fa, 0.4f), 0.0f); Arm(pedalsFig, 1, new Vector3(0.3f, 0.78f - fa, 0.42f), 0.0f); }
            Vector3 brakeFoot = pedalsFig.g.InverseTransformPoint(cockpit.TransformPoint(brakePedal.localPosition + new Vector3(0, 0.09f - brakeInput * 0.04f, 0.0f)));
            Vector3 gasFoot = pedalsFig.g.InverseTransformPoint(cockpit.TransformPoint(gasPedal.localPosition + new Vector3(0, 0.09f - gasInput * 0.05f, 0.0f)));
            Leg(pedalsFig, -1, brakeFoot, -20f + brakeInput * 12f);
            Leg(pedalsFig, 1, gasFoot, -20f + gasInput * 12f);
        }
    }
}
