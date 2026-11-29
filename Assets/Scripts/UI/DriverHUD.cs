using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace BlindDriver.UI
{
    // Pedal player's screen: the footwell scene (3D) behind a dashboard strip with a speedometer needle,
    // gear selector (R N D) and two big touch pedals.
    public class DriverHUD
    {
        public float Throttle { get; private set; }
        public float Brake { get; private set; }
        public int Gear { get; private set; } = 1; // -1 R, 0 N, 1 D

        readonly Text speedTxt, statusTxt, dmgTxt, cpTxt;
        readonly RectTransform dmgFill, needle;
        readonly Image[] gearImg = new Image[3];
        readonly Image gasImg, brakeImg;
        readonly RectTransform root;

        public void Destroy() { if (root != null) Object.Destroy(root.gameObject); }

        public DriverHUD(Canvas canvas)
        {
            root = new GameObject("DriverHUD", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(canvas.transform, false);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;

            // dashboard strip
            var strip = UIFactory.Panel(root, new Vector2(0.5f, 1f), new Vector2(4000, 250), new Color(0.04f, 0.04f, 0.07f, 0.92f));
            strip.pivot = new Vector2(0.5f, 1f); strip.anchoredPosition = Vector2.zero;

            UIFactory.Label(root, "انت السواق - مش شايف الطريق!", 22, new Vector2(0.2f, 0.95f), Vector2.zero, new Color(1f, 0.85f, 0.3f));

            // speedometer dial
            var dial = new GameObject("Dial", typeof(RectTransform), typeof(Image));
            dial.transform.SetParent(root, false);
            var drt = (RectTransform)dial.transform;
            drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0.84f);
            drt.sizeDelta = new Vector2(210, 210);
            var dtex = MakeDial();
            dial.GetComponent<Image>().sprite = Sprite.Create(dtex, new Rect(0, 0, dtex.width, dtex.height), new Vector2(0.5f, 0.5f));
            var nd = new GameObject("Needle", typeof(RectTransform), typeof(Image));
            nd.transform.SetParent(drt, false);
            needle = (RectTransform)nd.transform;
            needle.anchorMin = needle.anchorMax = new Vector2(0.5f, 0.5f);
            needle.pivot = new Vector2(0.5f, 0f);
            needle.sizeDelta = new Vector2(7, 84);
            nd.GetComponent<Image>().color = new Color(1f, 0.25f, 0.2f);
            speedTxt = UIFactory.Label(drt, "0", 52, new Vector2(0.5f, 0.3f), Vector2.zero, Color.white);
            UIFactory.Label(drt, "كم/س", 18, new Vector2(0.5f, 0.17f), Vector2.zero, Color.gray);

            cpTxt = UIFactory.Label(root, "", 28, new Vector2(0.1f, 0.9f), Vector2.zero, Color.cyan);
            dmgTxt = UIFactory.Label(root, "العربية", 20, new Vector2(0.9f, 0.93f), Vector2.zero, Color.white);
            var dmgBg = UIFactory.Panel(root, new Vector2(0.9f, 0.88f), new Vector2(200, 18), Color.black);
            dmgFill = UIFactory.Panel(dmgBg, new Vector2(0, 0.5f), new Vector2(200, 18), new Color(0.2f, 0.9f, 0.3f));
            dmgFill.pivot = new Vector2(0, 0.5f); dmgFill.anchoredPosition = Vector2.zero;
            statusTxt = UIFactory.Label(root, "", 34, new Vector2(0.5f, 0.68f), Vector2.zero, new Color(1f, 0.6f, 0.2f));

            // gear selector (right side column) R / N / D
            string[] gl = { "R", "N", "D" };
            for (int i = 0; i < 3; i++)
            {
                int gi = i;
                var b = UIFactory.BigButton(root, gl[i], new Vector2(0.5f + 0.17f, 0.9f - i * 0.0f), new Vector2((i - 1) * 90 + 0, -20), new Vector2(80, 80), new Color(0.2f, 0.2f, 0.25f), () => SetGear(gi - 1));
                gearImg[i] = b.GetComponent<Image>();
            }
            SetGear(1);

            gasImg = Pedal(root, "بنزين", new Vector2(0.84f, 0.27f), new Color(0.15f, 0.7f, 0.2f, 0.35f), v => Throttle = v);
            brakeImg = Pedal(root, "فرامل", new Vector2(0.16f, 0.27f), new Color(0.8f, 0.15f, 0.15f, 0.35f), v => Brake = v);
        }

        void SetGear(int g)
        {
            Gear = g;
            for (int i = 0; i < 3; i++) gearImg[i].color = (i - 1 == g) ? new Color(0.95f, 0.75f, 0.1f) : new Color(0.2f, 0.2f, 0.25f);
        }

        static Image Pedal(Transform parent, string label, Vector2 anchor, Color color, System.Action<float> set)
        {
            var go = new GameObject("Pedal", typeof(RectTransform), typeof(Image), typeof(EventTrigger));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.sizeDelta = new Vector2(260, 300);
            var img = go.GetComponent<Image>();
            var glow = new Color(color.r * 1.4f, color.g * 1.4f, color.b * 1.4f, 1f);
            img.color = new Color(glow.r, glow.g, glow.b, 0.35f);
            color = img.color;
            Sub(rt, new Vector2(0.06f, 0.05f), new Vector2(0.94f, 0.95f), new Color(0.04f, 0.04f, 0.05f, 0.9f));
            Sub(rt, new Vector2(0.12f, 0.1f), new Vector2(0.88f, 0.9f), new Color(0.68f, 0.7f, 0.74f, 1f));
            for (int i = 0; i < 5; i++)
                Sub(rt, new Vector2(0.2f, 0.17f + i * 0.145f), new Vector2(0.8f, 0.17f + i * 0.145f + 0.085f), new Color(0.08f, 0.08f, 0.09f, 1f));
            UIFactory.Label(rt, label, 40, new Vector2(0.5f, 0.5f), Vector2.zero, new Color(1, 1, 1, 0.95f));
            var trig = go.GetComponent<EventTrigger>();
            var c2 = new Color(color.r, color.g, color.b, 0.85f);
            Add(trig, EventTriggerType.PointerDown, () => { set(1f); img.color = c2; });
            Add(trig, EventTriggerType.PointerUp, () => { set(0f); img.color = color; });
            Add(trig, EventTriggerType.PointerExit, () => { set(0f); img.color = color; });
            return img;
        }

        static void Sub(RectTransform parent, Vector2 mn, Vector2 mx, Color c)
        {
            var g = new GameObject("p", typeof(RectTransform), typeof(Image));
            g.transform.SetParent(parent, false);
            var r = (RectTransform)g.transform; r.anchorMin = mn; r.anchorMax = mx; r.offsetMin = r.offsetMax = Vector2.zero;
            var im = g.GetComponent<Image>(); im.color = c; im.raycastTarget = false;
        }

        static void Add(EventTrigger t, EventTriggerType type, System.Action act)
        {
            var e = new EventTrigger.Entry { eventID = type };
            e.callback.AddListener(_ => act());
            t.triggers.Add(e);
        }

        static Texture2D MakeDial()
        {
            int s = 256; var t = new Texture2D(s, s, TextureFormat.RGBA32, false);
            var px = new Color[s * s];
            float c = s / 2f, R = s * 0.48f;
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                float dx = x - c, dy = y - c; float d = Mathf.Sqrt(dx * dx + dy * dy);
                Color col = Color.clear;
                if (d < R) col = new Color(0.08f, 0.08f, 0.11f);
                if (d < R && d > R - 8) col = new Color(0.8f, 0.8f, 0.85f);
                if (d < R - 12 && d > R - 34)
                {
                    float ang = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg; // 0 = up, clockwise positive
                    if (ang > -135 && ang < 135)
                    {
                        float q = (ang + 135f) / 270f * 10f;
                        if (Mathf.Abs(q - Mathf.Round(q)) < 0.09f) col = Color.white;
                        if (q > 8.2f) col = new Color(0.9f, 0.2f, 0.2f);
                    }
                }
                px[y * s + x] = col;
            }
            t.SetPixels(px); t.Apply();
            return t;
        }

        public void SetSpeed(float ms)
        {
            float kmh = Mathf.Abs(ms) * 3.6f;
            speedTxt.text = Mathf.RoundToInt(kmh).ToString();
            needle.localRotation = Quaternion.Euler(0, 0, 135f - Mathf.Clamp01(kmh / 100f) * 270f);
        }
        public void SetDamage(int dmg)
        {
            dmgFill.sizeDelta = new Vector2(200 * (1 - dmg / 100f), 18);
            dmgFill.GetComponent<Image>().color = dmg > 60 ? Color.red : (dmg > 30 ? Color.yellow : new Color(0.2f, 0.9f, 0.3f));
        }
        public void SetStatus(string s) { statusTxt.text = BlindDriver.Util.ArabicShaper.IsArabic(s) ? BlindDriver.Util.ArabicShaper.Shape(s) : s; }
        public void SetCheckpoint(int cp, int total) { cpTxt.text = cp + " / " + total; }
    }
}
