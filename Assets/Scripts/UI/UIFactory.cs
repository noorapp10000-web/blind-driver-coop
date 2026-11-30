using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using BlindDriver.Util;

namespace BlindDriver.UI
{
    // Code-built uGUI helpers. All Arabic strings go through the shaper.
    public static class UIFactory
    {
        static Font f;
        public static Font DefaultFont { get { if (f == null) { f = Resources.Load<Font>("Fonts/IBMPlexSansArabic-Bold"); if (f == null) f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } return f; } }

        public static Canvas EnsureCanvas()
        {
            var existing = Object.FindFirstObjectByType<Canvas>();
            if (existing != null) return existing;
            var go = new GameObject("Canvas");
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = go.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1280, 720);
            go.AddComponent<GraphicRaycaster>();
            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }
            return c;
        }

        public static RectTransform Panel(Transform parent, Vector2 anchor, Vector2 size, Color color)
        {
            var go = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
            go.GetComponent<Image>().color = color;
            return rt;
        }

        public static Text Label(Transform parent, string text, int size, Vector2 anchor, Vector2 pos, Color color)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = DefaultFont;
            t.text = ArabicShaper.IsArabic(text) ? ArabicShaper.Shape(text) : text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(900, size * 1.6f);
            return t;
        }

        static Sprite roundSpr, gradSpr;
        public static Sprite RoundSprite
        {
            get
            {
                if (roundSpr != null) return roundSpr;
                int n = 64; float r = 22f;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
                var px = new Color[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Max(0, Mathf.Max(r - x - 0.5f, x + 0.5f - (n - r)));
                    float cy = Mathf.Max(0, Mathf.Max(r - y - 0.5f, y + 0.5f - (n - r)));
                    float d = Mathf.Sqrt(cx * cx + cy * cy);
                    px[y * n + x] = new Color(1, 1, 1, Mathf.Clamp01(r - d + 0.5f));
                }
                t.SetPixels(px); t.Apply();
                roundSpr = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(24, 24, 24, 24));
                return roundSpr;
            }
        }
        public static Sprite GradientSprite
        {
            get
            {
                if (gradSpr != null) return gradSpr;
                int h = 128;
                var t = new Texture2D(4, h, TextureFormat.RGBA32, false);
                t.wrapMode = TextureWrapMode.Clamp;
                for (int y = 0; y < h; y++) { float v = y / (float)(h - 1); var c = Color.Lerp(new Color(0.03f, 0.04f, 0.08f), new Color(0.12f, 0.18f, 0.32f), v * v); for (int x = 0; x < 4; x++) t.SetPixel(x, y, c); }
                t.Apply();
                gradSpr = Sprite.Create(t, new Rect(0, 0, 4, h), new Vector2(0.5f, 0.5f));
                return gradSpr;
            }
        }

        // full-screen vertical gradient background
        public static RectTransform GradientBg(Transform parent)
        {
            var go = new GameObject("Bg", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var im = go.GetComponent<Image>(); im.sprite = GradientSprite; im.raycastTarget = false;
            return rt;
        }

        public static RectTransform RoundPanel(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color, bool shadow = true)
        {
            if (shadow)
            {
                var sh = new GameObject("Shadow", typeof(RectTransform), typeof(Image));
                sh.transform.SetParent(parent, false);
                var srt = (RectTransform)sh.transform;
                srt.anchorMin = srt.anchorMax = anchor; srt.anchoredPosition = pos + new Vector2(0, -8); srt.sizeDelta = size + new Vector2(6, 6);
                var si = sh.GetComponent<Image>(); si.sprite = RoundSprite; si.type = Image.Type.Sliced; si.color = new Color(0, 0, 0, 0.45f); si.raycastTarget = false;
            }
            var go = new GameObject("RoundPanel", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            var im = go.GetComponent<Image>(); im.sprite = RoundSprite; im.type = Image.Type.Sliced; im.color = color; im.raycastTarget = false;
            return rt;
        }

        public static Text Shadowed(Text t) { var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.7f); sh.effectDistance = new Vector2(2, -3); return t; }

        public static Button BigButton(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, Color bg, System.Action onClick)
        {
            var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var im = go.GetComponent<Image>(); im.sprite = RoundSprite; im.type = Image.Type.Sliced;
            im.color = bg;
            var lipSh = go.AddComponent<Shadow>(); lipSh.effectColor = new Color(bg.r * 0.35f, bg.g * 0.35f, bg.b * 0.35f, 1f); lipSh.effectDistance = new Vector2(0, -7);
            var dropSh = go.AddComponent<Shadow>(); dropSh.effectColor = new Color(0, 0, 0, 0.35f); dropSh.effectDistance = new Vector2(0, -13);
            var b = go.GetComponent<Button>();
            b.targetGraphic = im;
            var cb = b.colors; cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f); cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f); cb.disabledColor = new Color(0.45f, 0.45f, 0.5f, 0.6f); b.colors = cb;
            b.onClick.AddListener(() => onClick());
            // glossy top highlight
            var gl = new GameObject("Gloss", typeof(RectTransform), typeof(Image));
            gl.transform.SetParent(rt, false);
            var grt = (RectTransform)gl.transform;
            grt.anchorMin = new Vector2(0.04f, 0.52f); grt.anchorMax = new Vector2(0.96f, 0.95f); grt.offsetMin = grt.offsetMax = Vector2.zero;
            var gi = gl.GetComponent<Image>(); gi.sprite = RoundSprite; gi.type = Image.Type.Sliced; gi.color = new Color(1, 1, 1, 0.13f); gi.raycastTarget = false;
            var lab = Label(rt, text, (int)(size.y * 0.42f), new Vector2(0.5f, 0.5f), Vector2.zero, Color.white);
            lab.raycastTarget = false;
            Shadowed(lab);
            lab.GetComponent<RectTransform>().sizeDelta = new Vector2(size.x - 20, size.y);
            lab.horizontalOverflow = HorizontalWrapMode.Wrap; lab.resizeTextForBestFit = true; lab.resizeTextMaxSize = (int)(size.y * 0.42f); lab.resizeTextMinSize = 12;
            return b;
        }
    }
}
