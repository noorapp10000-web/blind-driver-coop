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

            Color pill = new Color(0.04f, 0.05f, 0.09f, 0.55f);
            UIFactory.RoundPanel(parent, new Vector2(0.5f, 0.955f), Vector2.zero, new Vector2(900, 66), pill, false);
            UIFactory.RoundPanel(parent, new Vector2(0.5f, 0.775f), Vector2.zero, new Vector2(190, 118), pill, false);
            UIFactory.RoundPanel(parent, new Vector2(0.12f, 0.9f), Vector2.zero, new Vector2(210, 66), pill, false);
            UIFactory.RoundPanel(parent, new Vector2(0.88f, 0.9f), Vector2.zero, new Vector2(250, 66), pill, false);
            UIFactory.Shadowed(UIFactory.Label(parent, "كم/س", 24, new Vector2(0.5f, 0.735f), Vector2.zero, new Color(0.88f, 0.93f, 1f)));
            UIFactory.Label(parent, "انت شايف الطريق - وجّه صاحبك!", 38, new Vector2(0.5f, 0.955f), Vector2.zero, new Color(1f, 0.85f, 0.3f));

            speedTxt = UIFactory.Label(parent, "0", 64, new Vector2(0.5f, 0.795f), Vector2.zero, Color.white);
            cpTxt = UIFactory.Label(parent, "", 42, new Vector2(0.12f, 0.9f), Vector2.zero, Color.cyan);
            dmgTxt = UIFactory.Label(parent, "", 42, new Vector2(0.88f, 0.9f), Vector2.zero, new Color(1f, 0.4f, 0.4f));
            statusTxt = UIFactory.Label(parent, "", 40, new Vector2(0.5f, 0.62f), Vector2.zero, new Color(1f, 0.6f, 0.2f));
            { var ol = statusTxt.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.9f); ol.effectDistance = new Vector2(2.5f, -2.5f); UIFactory.Shadowed(statusTxt); }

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

        static Sprite MudBlob(int seed)
        {
            int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); tex.wrapMode = TextureWrapMode.Clamp;
            var r = new System.Random(seed);
            float[] ph = new float[5], am = new float[5]; for (int k = 0; k < 5; k++) { ph[k] = (float)r.NextDouble() * 6.28f; am[k] = 0.10f / (k + 1) + 0.02f; }
            float[] dx = { (float)r.NextDouble() * 0.5f - 0.25f, (float)r.NextDouble() * 0.5f - 0.25f };
            // satellite droplets flung around the main splat
            int nsat = 9 + r.Next(5); float[] sx = new float[nsat], sy = new float[nsat], sr = new float[nsat];
            for (int q = 0; q < nsat; q++) { double sa = r.NextDouble() * 6.283; double sd = 0.55 + r.NextDouble() * 0.55; sx[q] = (float)(Mathf.Cos((float)sa) * sd); sy[q] = (float)(Mathf.Sin((float)sa) * sd * 0.85f); sr[q] = 0.015f + (float)r.NextDouble() * 0.05f; }
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = (x - N * 0.5f) / (N * 0.5f), v = (y - N * 0.42f) / (N * 0.5f);
                float d = Mathf.Sqrt(u * u + v * v), ang = Mathf.Atan2(v, u);
                float rad = 0.58f; for (int k = 0; k < 5; k++) rad += am[k] * 1.25f * Mathf.Sin(ang * (k + 2) + ph[k]);
                float inside = rad - d;
                // drips downward
                float drip = 0f; for (int q = 0; q < 2; q++) { float cx = dx[q] * 0.8f; float w = 0.05f + 0.02f * q; if (Mathf.Abs(u - cx) < w && v < 0f && v > -0.95f + 0.3f * q) drip = Mathf.Max(drip, 0.02f); }
                // per-pixel grain so it reads as thrown dirt, not a smooth blob
                float gn = Mathf.Abs(Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f) % 1f;
                float gn2 = Mathf.Abs(Mathf.Sin(x * 39.346f + y * 11.135f) * 24634.6345f) % 1f;
                float a = Mathf.Clamp01((inside + drip) * 10f) * (0.45f + 0.55f * gn);
                for (int q = 0; q < nsat; q++) { float du = u - sx[q], dv = v - sy[q]; float dd = du * du + dv * dv; if (dd < sr[q] * sr[q]) a = Mathf.Max(a, (0.5f + 0.5f * gn2) * Mathf.Clamp01((sr[q] * sr[q] - dd) / (sr[q] * sr[q]) * 3f)); }
                float shade = Mathf.Clamp01(0.35f + inside * 1.4f + (gn2 - 0.5f) * 0.5f);
                Color c = Color.Lerp(new Color(0.16f, 0.09f, 0.04f), new Color(0.45f, 0.3f, 0.15f), shade);
                { float hl = Mathf.Clamp01((u * 0.9f + v * 0.9f) * 0.8f + 0.1f) * Mathf.Clamp01(inside * 6f) * 0.25f; c = Color.Lerp(c, new Color(0.6f, 0.46f, 0.28f), hl); }
                tex.SetPixel(x, y, new Color(c.r, c.g, c.b, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
        }


        public static readonly Color[] PzCols = { new Color(0.9f, 0.2f, 0.2f), new Color(0.2f, 0.75f, 0.3f), new Color(0.2f, 0.4f, 0.95f), new Color(0.98f, 0.8f, 0.15f) };
        public static readonly string[] PzNames = { "أحمر", "أخضر", "أزرق", "أصفر" };
        GameObject pzRoot;
        public void ShowPuzzle(int[] seq, int progress)
        {
            HidePuzzle();
            pzRoot = new GameObject("Puzzle", typeof(RectTransform));
            pzRoot.transform.SetParent(root.transform, false);
            var pr = (RectTransform)pzRoot.transform; pr.anchorMin = Vector2.zero; pr.anchorMax = Vector2.one; pr.offsetMin = pr.offsetMax = Vector2.zero;
            UIFactory.RoundPanel(pr, new Vector2(0.5f, 0.5f), new Vector2(-410, 10), new Vector2(430, 190), new Color(0.04f, 0.05f, 0.09f, 0.72f), false);
            UIFactory.Shadowed(UIFactory.Label(pr, "لغز! قول لصاحبك الألوان", 28, new Vector2(0.5f, 0.5f), new Vector2(-410, 85), new Color(1f, 0.85f, 0.3f)));
            for (int i = 0; i < seq.Length; i++)
            {
                float x = -410f + (i - (seq.Length - 1) / 2f) * 130f;
                var b = UIFactory.RoundPanel(pr, new Vector2(0.5f, 0.5f), new Vector2(x, 0), new Vector2(115, 100), PzCols[seq[i]], false);
                UIFactory.Shadowed(UIFactory.Label(pr, i < progress ? "تمام" : PzNames[seq[i]], 28, new Vector2(0.5f, 0.5f), new Vector2(x, 0), i < progress ? new Color(1, 1, 1, 0.55f) : Color.white));
                if (i < progress) b.GetComponent<UnityEngine.UI.Image>().color = new Color(PzCols[seq[i]].r, PzCols[seq[i]].g, PzCols[seq[i]].b, 0.35f);
            }
        }
        public void HidePuzzle() { if (pzRoot != null) { Object.Destroy(pzRoot); pzRoot = null; } }

        GameObject mudRoot; CanvasGroup mudCg; float mudT, mudDur;
        public void Mud(float dur)
        {
            if (mudRoot != null) Object.Destroy(mudRoot);
            mudRoot = new GameObject("Mud", typeof(RectTransform), typeof(CanvasGroup));
            mudRoot.transform.SetParent(root.transform, false);
            var mr = (RectTransform)mudRoot.transform; mr.anchorMin = Vector2.zero; mr.anchorMax = Vector2.one; mr.offsetMin = mr.offsetMax = Vector2.zero;
            mudCg = mudRoot.GetComponent<CanvasGroup>(); mudCg.blocksRaycasts = false; mudCg.interactable = false;
            var rnd = new System.Random((int)(Time.realtimeSinceStartup * 100f));
            for (int i = 0; i < 6; i++) // fewer, smaller splats, mostly near the screen edges like real thrown mud
            {
                float w = 50 + rnd.Next(0, 75);
                var go = new GameObject("Splat", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(mudRoot.transform, false);
                var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                int ex = rnd.Next(0, 3);
                int px = ex == 0 ? rnd.Next(-560, -250) : ex == 1 ? rnd.Next(250, 560) : rnd.Next(-150, 150);
                rt.anchoredPosition = new Vector2(px, rnd.Next(-40, 210)); rt.sizeDelta = new Vector2(w, w * 1.25f);
                var im = go.GetComponent<Image>(); im.sprite = MudBlob(rnd.Next()); im.raycastTarget = false;
                im.color = new Color(1f, 1f, 1f, 0.85f);
            }
            mudT = mudDur = dur;
        }

        float shown;
        public void Tick()
        {
            if (mudRoot != null) { mudT -= Time.unscaledDeltaTime; mudCg.alpha = Mathf.Clamp01(mudT / (mudDur * 0.45f)); if (mudT <= 0f) { Object.Destroy(mudRoot); mudRoot = null; } }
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
