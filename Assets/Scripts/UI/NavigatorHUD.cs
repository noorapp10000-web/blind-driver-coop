using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace BlindDriver.UI
{
    // Navigator: sees the road, steers with a bottom drag strip + wheel visual.
    public class NavigatorHUD
    {
        public float Steer { get; private set; }

        readonly RectTransform wheel;
        readonly Text speedTxt, statusTxt, dmgTxt, cpTxt;
        readonly GameObject root;

        public void Destroy() { if (root != null) Object.Destroy(root); }

        public NavigatorHUD(Canvas canvas)
        {
            root = new GameObject("NavigatorHUD", typeof(RectTransform));
            root.transform.SetParent(canvas.transform, false);
            var rr = (RectTransform)root.transform;
            rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one;
            rr.offsetMin = rr.offsetMax = Vector2.zero;
            var parent = root.transform;

            UIFactory.Label(parent, "انت شايف الطريق - وجّه صاحبك!", 22, new Vector2(0.5f, 0.945f), Vector2.zero, new Color(1f, 0.85f, 0.3f));

            speedTxt = UIFactory.Label(parent, "0", 56, new Vector2(0.5f, 0.84f), Vector2.zero, Color.white);
            cpTxt = UIFactory.Label(parent, "", 30, new Vector2(0.12f, 0.9f), Vector2.zero, Color.cyan);
            dmgTxt = UIFactory.Label(parent, "", 30, new Vector2(0.88f, 0.9f), Vector2.zero, new Color(1f, 0.4f, 0.4f));
            statusTxt = UIFactory.Label(parent, "", 40, new Vector2(0.5f, 0.62f), Vector2.zero, new Color(1f, 0.6f, 0.2f));

            // the real wheel photo is the steering control: drag around it to turn it
            var hit = new GameObject("WheelHit", typeof(RectTransform), typeof(Image), typeof(EventTrigger));
            hit.transform.SetParent(parent, false);
            var hrt = (RectTransform)hit.transform;
            hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 0.15f);
            hrt.sizeDelta = new Vector2(440, 440);
            hit.GetComponent<Image>().color = new Color(1, 1, 1, 0.01f);
            var wheelGo = new GameObject("Wheel", typeof(RectTransform), typeof(Image));
            wheelGo.transform.SetParent(hrt, false);
            wheel = (RectTransform)wheelGo.transform;
            wheel.anchorMin = wheel.anchorMax = new Vector2(0.5f, 0.5f);
            wheel.anchoredPosition = Vector2.zero;
            wheel.sizeDelta = new Vector2(280, 280);
            var wimg = wheelGo.GetComponent<Image>();
            wimg.raycastTarget = false;
            var tex = Resources.Load<Texture2D>("UI/wheel");
            if (tex != null) { wimg.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f)); wimg.preserveAspect = true; }
            else { tex = MakeWheelTexture(); wimg.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f)); }

            var trig = hit.GetComponent<EventTrigger>();
            int touchId = -1; float startAng = 0f;
            System.Func<PointerEventData, float> ang = p =>
            {
                Vector2 c = RectTransformUtility.WorldToScreenPoint(p.pressEventCamera, wheel.position);
                Vector2 d = p.position - c;
                return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            };
            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(d => { var p = (PointerEventData)d; touchId = p.pointerId; startAng = ang(p); });
            trig.triggers.Add(down);
            var drag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            drag.callback.AddListener(d =>
            {
                var p = (PointerEventData)d;
                if (p.pointerId != touchId) return;
                float cw = -Mathf.DeltaAngle(startAng, ang(p)); // clockwise = steer right
                Steer = Mathf.Clamp(cw / 110f, -1f, 1f);
            });
            trig.triggers.Add(drag);
            var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            up.callback.AddListener(d => { touchId = -1; Steer = 0; });
            trig.triggers.Add(up);
        }

        float shown;
        public void Tick()
        {
            shown = Mathf.Lerp(shown, Steer * 110f, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            wheel.localRotation = Quaternion.Euler(0, 0, -shown);
        }

        static Texture2D MakeWheelTexture()
        {
            int s = 128; var t = new Texture2D(s, s, TextureFormat.RGBA32, false);
            var px = new Color[s * s];
            float r = s * 0.46f, cx = s / 2f, cy = s / 2f;
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                float dx = x - cx, dy = y - cy;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                bool ring = Mathf.Abs(dist - r) < 5f;
                bool spoke = (Mathf.Abs(dy) < 4f && dist < r) || (Mathf.Abs(dx) < 4f && dy < 0 && dist < r);
                bool hub = dist < 12f;
                px[y * s + x] = (ring || spoke || hub) ? new Color(0.15f, 0.15f, 0.18f) : Color.clear;
            }
            t.SetPixels(px); t.Apply();
            return t;
        }

        public void SetSpeed(float ms) { speedTxt.text = Mathf.RoundToInt(Mathf.Abs(ms) * 3.6f).ToString(); }
        public void SetDamage(int dmg) { dmgTxt.text = dmg > 0 ? ("ضرر " + dmg + "%") : ""; }
        public void SetStatus(string s) { statusTxt.text = BlindDriver.Util.ArabicShaper.IsArabic(s) ? BlindDriver.Util.ArabicShaper.Shape(s) : s; }
        public void SetCheckpoint(int cp, int total) { cpTxt.text = cp + " / " + total; }
    }
}
