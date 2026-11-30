using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace BlindDriver.UI
{
    // Pedal player's screen: footwell scene (3D) with a slim instrument bar on top (speedometer, checkpoint,
    // car health), a real-looking gear shifter on the far right above the pedals, and the photo pedals.
    public class DriverHUD
    {
        public float Throttle { get; private set; }
        public float Brake { get; private set; }
        public int Gear { get; private set; } = 1; // -1 R, 0 N, 1 D

        readonly Text speedTxt, statusTxt, dmgTxt, cpTxt;
        readonly RectTransform dmgFill, needle, knob, knobShadow;
        readonly Text[] gearLbl = new Text[3];
        readonly Image[] gearLed = new Image[3];
        readonly RectTransform root;
        float knobY, knobTarget;
        const float SlotStep = 78f;

        public void Destroy() { if (root != null) Object.Destroy(root.gameObject); }

        static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Sprite sp, Color c, bool ray = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            var im = go.GetComponent<Image>(); im.sprite = sp; im.color = c; im.raycastTarget = ray;
            return rt;
        }

        static Sprite Spr(Texture2D t) { return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f)); }

        public DriverHUD(Canvas canvas)
        {
            root = new GameObject("DriverHUD", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(canvas.transform, false);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;

            // slim instrument bar
            var bar = Rect(root, "Bar", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(4000, 96), null, new Color(0.03f, 0.03f, 0.05f, 0.88f));
            bar.pivot = new Vector2(0.5f, 1f);
            Rect(root, "BarLine", new Vector2(0.5f, 1f), new Vector2(0, -96), new Vector2(4000, 3), null, new Color(0.75f, 0.77f, 0.82f, 0.9f)).pivot = new Vector2(0.5f, 1f);

            // speedometer (sits in the bar, dial overhangs below it a little)
            var drt = Rect(root, "Dial", new Vector2(0.5f, 1f), new Vector2(0, -100), new Vector2(190, 190), Spr(MakeDial()), Color.white);
            for (int i = 0; i <= 6; i++)
            {
                float ang = (-135f + i / 6f * 270f) * Mathf.Deg2Rad;
                var l = UIFactory.Label(drt, (i * 20).ToString(), 17, new Vector2(0.5f, 0.5f), new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * 58f, new Color(0.92f, 0.92f, 0.95f));
                if (i >= 5) l.color = new Color(1f, 0.35f, 0.3f);
            }
            var nd = Rect(drt, "Needle", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5, 78), null, new Color(1f, 0.28f, 0.2f));
            nd.pivot = new Vector2(0.5f, 0.08f); needle = nd;
            Rect(drt, "Hub", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20, 20), Spr(MakeKnobTex(0.5f)), Color.white);
            speedTxt = UIFactory.Label(drt, "0", 34, new Vector2(0.5f, 0.5f), new Vector2(0, -42), Color.white);
            UIFactory.Label(drt, "km/h", 13, new Vector2(0.5f, 0.5f), new Vector2(0, -66), new Color(0.6f, 0.62f, 0.68f));

            UIFactory.Label(root, "انت السواق - مش شايف الطريق!", 20, new Vector2(0.2f, 0.945f), Vector2.zero, new Color(1f, 0.85f, 0.3f));
            cpTxt = UIFactory.Label(root, "", 26, new Vector2(0.2f, 0.885f), Vector2.zero, Color.cyan);
            dmgTxt = UIFactory.Label(root, "العربية", 18, new Vector2(0.82f, 0.945f), Vector2.zero, Color.white);
            var dmgBg = UIFactory.Panel(root, new Vector2(0.82f, 0.9f), new Vector2(200, 16), new Color(0.12f, 0.12f, 0.14f));
            dmgFill = UIFactory.Panel(dmgBg, new Vector2(0, 0.5f), new Vector2(200, 16), new Color(0.2f, 0.9f, 0.3f));
            dmgFill.pivot = new Vector2(0, 0.5f); dmgFill.anchoredPosition = Vector2.zero;
            statusTxt = UIFactory.Label(root, "", 34, new Vector2(0.5f, 0.66f), Vector2.zero, new Color(1f, 0.6f, 0.2f));

            // ---- gear shifter: far right, above the pedals ----
            var gate = Rect(root, "Gate", new Vector2(0.925f, 0.66f), Vector2.zero, new Vector2(150, 262), Spr(MakeGateTex()), Color.white, true);
            string[] gl = { "R", "N", "D" };
            for (int i = 0; i < 3; i++)
            {
                float y = SlotStep - i * SlotStep;
                gearLbl[i] = UIFactory.Label(gate, gl[i], 30, new Vector2(0.5f, 0.5f), new Vector2(44, y), new Color(0.5f, 0.5f, 0.55f));
                gearLed[i] = Rect(gate, "Led", new Vector2(0.5f, 0.5f), new Vector2(66, y), new Vector2(7, 7), null, new Color(0.25f, 0.2f, 0.08f)).GetComponent<Image>();
            }
            knobShadow = Rect(gate, "KnobShadow", new Vector2(0.5f, 0.5f), new Vector2(-18, 0), new Vector2(84, 84), Spr(MakeKnobTex(-1f)), new Color(0, 0, 0, 0.55f));
            knob = Rect(gate, "Knob", new Vector2(0.5f, 0.5f), new Vector2(-24, 0), new Vector2(84, 84), Spr(MakeKnobTex(1f)), Color.white);
            var gtrig = gate.gameObject.AddComponent<EventTrigger>();
            System.Action<PointerEventData> pick = p =>
            {
                Vector2 lp;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(gate, p.position, p.pressEventCamera, out lp)) return;
                int idx = Mathf.Clamp(Mathf.RoundToInt((SlotStep - lp.y) / SlotStep), 0, 2);
                if (idx - 1 != Gear) SetGear(idx - 1);
                knobTarget = Mathf.Clamp(lp.y, -SlotStep, SlotStep);
            };
            var d1 = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown }; d1.callback.AddListener(d => pick((PointerEventData)d)); gtrig.triggers.Add(d1);
            var d2 = new EventTrigger.Entry { eventID = EventTriggerType.Drag }; d2.callback.AddListener(d => pick((PointerEventData)d)); gtrig.triggers.Add(d2);
            var d3 = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp }; d3.callback.AddListener(d => knobTarget = SlotStep - (Gear + 1) * SlotStep); gtrig.triggers.Add(d3);
            SetGear(1); knobY = knobTarget = SlotStep - 2 * SlotStep;
            knob.anchoredPosition = new Vector2(-24, knobY);

            Pedal(root, new Vector2(0.84f, 0.235f), true, v => Throttle = v);
            Pedal(root, new Vector2(0.16f, 0.2f), false, v => Brake = v);
        }

        public void SetGear(int g)
        {
            Gear = g;
            knobTarget = SlotStep - (g + 1) * SlotStep;
            for (int i = 0; i < 3; i++)
            {
                bool on = i - 1 == g;
                gearLbl[i].color = on ? new Color(1f, 0.78f, 0.15f) : new Color(0.5f, 0.5f, 0.55f);
                gearLed[i].color = on ? new Color(1f, 0.7f, 0.1f) : new Color(0.25f, 0.2f, 0.08f);
            }
        }

        void Animate()
        {
            float dt = Time.unscaledDeltaTime;
            knobY = Mathf.Lerp(knobY, knobTarget, 1f - Mathf.Exp(-22f * dt));
            knob.anchoredPosition = new Vector2(-24, knobY);
            knobShadow.anchoredPosition = new Vector2(-17, knobY - 7);
        }

        static void Pedal(Transform parent, Vector2 anchor, bool gas, System.Action<float> set)
        {
            var tex = Resources.Load<Texture2D>(gas ? "UI/pedal_gas" : "UI/pedal_brake");
            var go = new GameObject(gas ? "Gas" : "Brake", typeof(RectTransform), typeof(Image), typeof(EventTrigger));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.sizeDelta = gas ? new Vector2(235, 318) : new Vector2(235, 254);
            var img = go.GetComponent<Image>();
            if (tex != null) { img.sprite = Spr(tex); img.preserveAspect = true; }
            var idle = new Color(1, 1, 1, 0.9f);
            img.color = idle;
            var trig = go.GetComponent<EventTrigger>();
            Add(trig, EventTriggerType.PointerDown, () => { set(1f); img.color = Color.white; rt.localScale = Vector3.one * 0.93f; });
            Add(trig, EventTriggerType.PointerUp, () => { set(0f); img.color = idle; rt.localScale = Vector3.one; });
            Add(trig, EventTriggerType.PointerExit, () => { set(0f); img.color = idle; rt.localScale = Vector3.one; });
        }

        static void Add(EventTrigger t, EventTriggerType type, System.Action act)
        {
            var e = new EventTrigger.Entry { eventID = type };
            e.callback.AddListener(_ => act());
            t.triggers.Add(e);
        }

        // ---------- procedural art ----------
        // glossy leather-and-chrome gear knob (sign < 0 = flat blob for the shadow)
        static Texture2D MakeKnobTex(float sign)
        {
            int s = 128; var t = new Texture2D(s, s, TextureFormat.RGBA32, false);
            var px = new Color[s * s];
            float c = (s - 1) / 2f, R = s * 0.48f;
            Vector3 L = new Vector3(-0.45f, 0.55f, 0.7f).normalized;
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                float dx = (x - c) / R, dy = (y - c) / R; float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((1.0f - d) * R * 0.7f);
                if (a <= 0f) { px[y * s + x] = Color.clear; continue; }
                if (sign < 0) { px[y * s + x] = new Color(0, 0, 0, a); continue; }
                float nz = Mathf.Sqrt(Mathf.Max(0f, 1f - d * d));
                Vector3 n = new Vector3(dx, -dy, nz);
                float diff = Mathf.Max(0f, Vector3.Dot(n, L));
                float spec = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(n, L)), 38f);
                Color col = new Color(0.06f, 0.06f, 0.075f) + Color.white * (diff * 0.30f + spec * 0.9f);
                if (d > 0.84f) { float k = (d - 0.84f) / 0.16f; float ch = 0.55f + 0.4f * Mathf.Abs(Vector3.Dot(n, L)) + (0.2f * (1f - k)); col = new Color(ch, ch, ch + 0.04f); if (d > 0.93f) col *= 0.6f; }
                // thumb button on top
                float bd = Mathf.Sqrt(dx * dx + (dy + 0.25f) * (dy + 0.25f) * 2.2f);
                if (bd < 0.22f) col = Color.Lerp(col, new Color(0.7f, 0.7f, 0.74f), 0.85f);
                // stitching rings
                if (Mathf.Abs(d - 0.7f) < 0.012f && ((int)(Mathf.Atan2(dy, dx) * 14f) & 1) == 0) col = new Color(0.55f, 0.55f, 0.6f);
                col.a = a;
                px[y * s + x] = col;
            }
            t.SetPixels(px); t.Apply();
            return t;
        }

        // shifter plate: carbon-dark body, chrome frame, deep slot with inner shadow, detent notches
        static Texture2D MakeGateTex()
        {
            int w = 150, h = 262; var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1), v = y / (float)(h - 1);
                float ex = Mathf.Min(x, w - 1 - x), ey = Mathf.Min(y, h - 1 - y);
                float r = 20f;
                float cx = Mathf.Max(0, r - ex), cy = Mathf.Max(0, r - ey);
                float corner = Mathf.Sqrt(cx * cx + cy * cy);
                if (corner > r) { px[y * w + x] = Color.clear; continue; }
                float e = Mathf.Min(ex, ey);
                float edge = Mathf.Min(r - corner, e);
                Color col;
                if (r - corner < 5f || e < 5f) { float g = 0.55f + 0.35f * Mathf.Sin(u * 3.1f + v * 2f); col = new Color(g, g, g + 0.05f); }
                else if (r - corner < 8f || e < 8f) col = new Color(0.12f, 0.12f, 0.14f);
                else
                {
                    float weave = (((x / 4) + (y / 4)) & 1) == 0 ? 0.07f : 0.09f;
                    col = new Color(weave, weave, weave + 0.01f);
                    col += Color.white * 0.05f * (1f - v);
                }
                // slot (knob rides in it, left of centre)
                float sx = (x - 51f), sy = (y - h / 2f);
                float halfH = 112f;
                float dy2 = Mathf.Max(0, Mathf.Abs(sy) - (halfH - 22f));
                float sd = Mathf.Sqrt(sx * sx * 0.0f + 0f);
                float dist = Mathf.Sqrt(Mathf.Pow(Mathf.Max(0, Mathf.Abs(sx) - 0f), 2) + dy2 * dy2);
                if (dist < 22f && Mathf.Abs(sy) < halfH)
                {
                    float depth = 1f - dist / 22f;
                    col = new Color(0.01f, 0.01f, 0.015f) + Color.white * 0.06f * (1f - depth);
                    if (dist > 19f) col = new Color(0.45f, 0.46f, 0.5f);
                }
                // detent notches at each gear slot
                for (int i = 0; i < 3; i++)
                {
                    float ny = h / 2f - (78f - i * 78f);
                    if (Mathf.Abs(y - ny) < 1.2f && x > 74 && x < 128) col = new Color(0.3f, 0.3f, 0.34f);
                }
                px[y * w + x] = col;
            }
            t.SetPixels(px); t.Apply();
            return t;
        }

        static Texture2D MakeDial()
        {
            int s = 512; var t = new Texture2D(s, s, TextureFormat.RGBA32, false);
            var px = new Color[s * s];
            float c = (s - 1) / 2f, R = s * 0.49f;
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                float dx = x - c, dy = y - c; float d = Mathf.Sqrt(dx * dx + dy * dy) / R;
                Color col = Color.clear;
                if (d < 1f)
                {
                    col = Color.Lerp(new Color(0.02f, 0.02f, 0.03f), new Color(0.11f, 0.12f, 0.16f), d);
                    if (d > 0.93f) { float g = 0.5f + 0.4f * Mathf.Abs(Mathf.Sin(Mathf.Atan2(dy, dx) * 1.5f)); col = new Color(g, g, g + 0.04f); }
                    else if (d > 0.9f) col = new Color(0.04f, 0.04f, 0.05f);
                    float ang = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg; // 0 = up, clockwise positive
                    if (ang > -137f && ang < 137f && d > 0.66f && d < 0.88f)
                    {
                        float q = (ang + 135f) / 270f * 120f; // 0..120 km/h
                        float nearMajor = Mathf.Abs(q / 10f - Mathf.Round(q / 10f)) * 10f; // km/h away from a 10
                        float nearMinor = Mathf.Abs(q / 5f - Mathf.Round(q / 5f)) * 5f;
                        bool red = q > 98f;
                        Color tick = red ? new Color(1f, 0.3f, 0.25f) : Color.white;
                        if (d > 0.76f && nearMajor < 0.6f) col = tick;
                        else if (d > 0.82f && nearMinor < 0.4f) col = tick * 0.8f;
                        if (red && d > 0.86f && d < 0.88f) col = new Color(0.9f, 0.15f, 0.12f);
                    }
                }
                px[y * s + x] = col;
            }
            t.SetPixels(px); t.Apply();
            return t;
        }


        GameObject pzRoot;
        public void ShowPuzzle(System.Action<int> pick)
        {
            HidePuzzle();
            pzRoot = new GameObject("Puzzle", typeof(RectTransform));
            pzRoot.transform.SetParent(root, false);
            var pr = (RectTransform)pzRoot.transform; pr.anchorMin = Vector2.zero; pr.anchorMax = Vector2.one; pr.offsetMin = pr.offsetMax = Vector2.zero;
            UIFactory.Shadowed(UIFactory.Label(pr, "لغز! اضغط الألوان بالترتيب اللي صاحبك بيقوله", 34, new Vector2(0.5f, 0.74f), Vector2.zero, new Color(1f, 0.85f, 0.3f)));
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                UIFactory.BigButton(pr, NavigatorHUD.PzNames[i], new Vector2(0.5f, 0.6f), new Vector2((i - 1.5f) * 200f, 0), new Vector2(180, 120), NavigatorHUD.PzCols[i], () => pick(k));
            }
        }
        public void HidePuzzle() { if (pzRoot != null) { Object.Destroy(pzRoot); pzRoot = null; } }

        public void SetSpeed(float ms)
        {
            float kmh = Mathf.Abs(ms) * 3.6f;
            speedTxt.text = Mathf.RoundToInt(kmh).ToString();
            needle.localRotation = Quaternion.Euler(0, 0, 135f - Mathf.Clamp01(kmh / 120f) * 270f);
            Animate();
        }
        public void SetDamage(int dmg)
        {
            dmgFill.sizeDelta = new Vector2(200 * (1 - dmg / 100f), 16);
            dmgFill.GetComponent<Image>().color = dmg > 60 ? Color.red : (dmg > 30 ? Color.yellow : new Color(0.2f, 0.9f, 0.3f));
        }
        public void SetStatus(string s) { statusTxt.text = BlindDriver.Util.ArabicShaper.IsArabic(s) ? BlindDriver.Util.ArabicShaper.Shape(s) : s; }
        public void SetCheckpoint(int cp, int total) { cpTxt.text = cp + " / " + total; }
    }
}
