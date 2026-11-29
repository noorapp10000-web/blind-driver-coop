using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace BlindDriver.UI
{
    // Blind driver's dashboard: opaque panel, two big pedals, speed, damage, status.
    public class DriverHUD
    {
        public float Throttle { get; private set; }
        public float Brake { get; private set; }

        readonly Text speedTxt, statusTxt, dmgTxt, cpTxt;
        readonly RectTransform dmgFill;
        readonly RectTransform root;

        public void Destroy() { if (root != null) Object.Destroy(root.gameObject); }

        public DriverHUD(Canvas canvas)
        {
            root = UIFactory.Panel(canvas.transform, new Vector2(0.5f, 0.5f), new Vector2(4000, 4000), new Color(0.05f, 0.05f, 0.08f));

            UIFactory.Label(root, "انت السواق - مش شايف الطريق!", 30, new Vector2(0.5f, 0.97f), Vector2.zero, new Color(1f, 0.85f, 0.3f));

            speedTxt = UIFactory.Label(root, "0", 120, new Vector2(0.5f, 0.78f), Vector2.zero, Color.white);
            UIFactory.Label(root, "كم/س", 28, new Vector2(0.5f, 0.70f), Vector2.zero, Color.gray);

            cpTxt = UIFactory.Label(root, "", 30, new Vector2(0.12f, 0.9f), Vector2.zero, Color.cyan);
            dmgTxt = UIFactory.Label(root, "العربية", 24, new Vector2(0.88f, 0.92f), Vector2.zero, Color.white);
            var dmgBg = UIFactory.Panel(root, new Vector2(0.88f, 0.88f), new Vector2(200, 18), Color.black);
            dmgFill = UIFactory.Panel(dmgBg, new Vector2(0, 0.5f), new Vector2(200, 18), new Color(0.2f, 0.9f, 0.3f));
            dmgFill.pivot = new Vector2(0, 0.5f);
            dmgFill.anchoredPosition = Vector2.zero;

            statusTxt = UIFactory.Label(root, "", 34, new Vector2(0.5f, 0.55f), Vector2.zero, new Color(1f, 0.6f, 0.2f));

            Pedal(root, "فرامل", new Vector2(0.2f, 0.25f), new Color(0.8f, 0.15f, 0.15f), v => Brake = v);
            Pedal(root, "بنزين", new Vector2(0.8f, 0.25f), new Color(0.15f, 0.7f, 0.2f), v => Throttle = v);
        }

        static void Pedal(Transform parent, string label, Vector2 anchor, Color color, System.Action<float> set)
        {
            var go = new GameObject("Pedal", typeof(RectTransform), typeof(Image), typeof(EventTrigger));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.sizeDelta = new Vector2(330, 420);
            var img = go.GetComponent<Image>();
            img.color = color;
            UIFactory.Label(rt, label, 48, new Vector2(0.5f, 0.5f), Vector2.zero, Color.white);

            var trig = go.GetComponent<EventTrigger>();
            Add(trig, EventTriggerType.PointerDown, () => { set(1f); img.color = color * 1.5f; });
            Add(trig, EventTriggerType.PointerUp, () => { set(0f); img.color = color; });
            Add(trig, EventTriggerType.PointerExit, () => { set(0f); img.color = color; });
        }

        static void Add(EventTrigger t, EventTriggerType type, System.Action act)
        {
            var e = new EventTrigger.Entry { eventID = type };
            e.callback.AddListener(_ => act());
            t.triggers.Add(e);
        }

        public void SetSpeed(float ms) { speedTxt.text = Mathf.RoundToInt(Mathf.Abs(ms) * 3.6f).ToString(); }
        public void SetDamage(int dmg)
        {
            dmgFill.sizeDelta = new Vector2(200 * (1 - dmg / 100f), 18);
            dmgFill.GetComponent<Image>().color = dmg > 60 ? Color.red : (dmg > 30 ? Color.yellow : new Color(0.2f, 0.9f, 0.3f));
        }
        public void SetStatus(string s) { statusTxt.text = BlindDriver.Util.ArabicShaper.IsArabic(s) ? BlindDriver.Util.ArabicShaper.Shape(s) : s; }
        public void SetCheckpoint(int cp, int total) { cpTxt.text = cp + " / " + total; }
    }
}
