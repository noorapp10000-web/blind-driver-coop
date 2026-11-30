using UnityEngine;
using UnityEngine.UI;

namespace BlindDriver.UI
{
    // Full-screen story cards: chapter intro and result card with stars.
    public class CardUI
    {
        readonly GameObject root;
        readonly RectTransform rt;
        static Sprite starSpr;

        public CardUI(Canvas canvas)
        {
            root = new GameObject("Cards", typeof(RectTransform));
            root.transform.SetParent(canvas.transform, false);
            rt = (RectTransform)root.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            root.SetActive(false);
        }

        public bool Visible { get { return root.activeSelf; } }

        void Clear() { for (int i = rt.childCount - 1; i >= 0; i--) Object.Destroy(rt.GetChild(i).gameObject); }

        static Text Wrapped(Transform parent, string text, int size, Vector2 anchor, Vector2 pos, Vector2 box, Color c)
        {
            var t = UIFactory.Label(parent, text, size, anchor, pos, c);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            ((RectTransform)t.transform).sizeDelta = box;
            return t;
        }

        // five-point star sprite
        static Sprite StarSprite()
        {
            if (starSpr != null) return starSpr;
            int n = 96; var t = new Texture2D(n, n, TextureFormat.RGBA32, false); t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[n * n];
            Vector2[] v = new Vector2[10];
            for (int i = 0; i < 10; i++) { float a = Mathf.PI / 2f + i * Mathf.PI / 5f; float r = (i % 2 == 0) ? 0.47f : 0.2f; v[i] = new Vector2(0.5f + Mathf.Cos(a) * r, 0.52f + Mathf.Sin(a) * r); }
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                var p = new Vector2((x + 0.5f) / n, (y + 0.5f) / n);
                bool inside = false;
                for (int i = 0, j = 9; i < 10; j = i++)
                    if (((v[i].y > p.y) != (v[j].y > p.y)) && (p.x < (v[j].x - v[i].x) * (p.y - v[i].y) / (v[j].y - v[i].y) + v[i].x)) inside = !inside;
                float shade = 0.85f + 0.15f * p.y;
                px[y * n + x] = inside ? new Color(shade, shade, shade, 1) : Color.clear;
            }
            t.SetPixels(px); t.Apply();
            starSpr = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            return starSpr;
        }

        public void ShowChapter(int idx, int total, string place, string title, string story, string tip, string car = "")
        {
            Clear(); root.SetActive(true); root.transform.SetAsLastSibling();
            var t = root.transform;
            UIFactory.GradientBg(t);
            UIFactory.Label(t, "الفصل " + (idx + 1) + " من " + total, 34, new Vector2(0.5f, 0.88f), Vector2.zero, new Color(0.5f, 0.9f, 1f));
            UIFactory.Shadowed(UIFactory.Label(t, title, 74, new Vector2(0.5f, 0.74f), Vector2.zero, new Color(1f, 0.85f, 0.3f)));
            UIFactory.Label(t, car.Length > 0 ? place + "  -  العربية: " + car : place, 34, new Vector2(0.5f, 0.62f), Vector2.zero, new Color(1, 1, 1, 0.75f));
            UIFactory.RoundPanel(t, new Vector2(0.5f, 0.38f), Vector2.zero, new Vector2(1000, 170), new Color(0.03f, 0.05f, 0.1f, 0.9f));
            Wrapped(t, story, 32, new Vector2(0.5f, 0.38f), Vector2.zero, new Vector2(950, 150), Color.white);
            UIFactory.RoundPanel(t, new Vector2(0.5f, 0.16f), Vector2.zero, new Vector2(1000, 76), new Color(0.12f, 0.35f, 0.4f, 0.9f), false);
            Wrapped(t, "نصيحة: " + tip, 27, new Vector2(0.5f, 0.16f), Vector2.zero, new Vector2(940, 60), new Color(0.85f, 1f, 1f));
        }

        // stars 1..3. onNext null = waiting text for the player who cannot press next.
        public void ShowResult(int idx, int total, int stars, float time, int dmg, string line, bool last, System.Action onNext, System.Action onRetry)
        {
            Clear(); root.SetActive(true); root.transform.SetAsLastSibling();
            var t = root.transform;
            var dim = UIFactory.Panel(t, new Vector2(0.5f, 0.5f), new Vector2(4000, 4000), new Color(0, 0, 0, 0.72f));
            dim.GetComponent<Image>().raycastTarget = true;
            UIFactory.RoundPanel(t, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 470), new Color(0.08f, 0.11f, 0.2f, 1f));
            UIFactory.Shadowed(UIFactory.Label(t, last ? "وصلتوا الفرح!!" : "وصلنا!!", 64, new Vector2(0.5f, 0.5f), new Vector2(0, 175), new Color(1f, 0.85f, 0.3f)));
            for (int i = 0; i < 3; i++)
            {
                var g = new GameObject("Star", typeof(RectTransform), typeof(Image));
                g.transform.SetParent(t, false);
                var r = (RectTransform)g.transform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = new Vector2((i - 1) * 110, 80 + (i == 1 ? 12 : 0)); r.sizeDelta = new Vector2(i == 1 ? 120 : 96, i == 1 ? 120 : 96);
                var im = g.GetComponent<Image>(); im.sprite = StarSprite(); im.raycastTarget = false;
                im.color = i < stars ? new Color(1f, 0.82f, 0.15f) : new Color(0.25f, 0.28f, 0.36f);
            }
            Wrapped(t, line, 28, new Vector2(0.5f, 0.5f), new Vector2(0, -8), new Vector2(820, 80), Color.white);
            UIFactory.Label(t, "الوقت " + time.ToString("0.0") + " ثانية      الضرر " + dmg + "%", 32, new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Color(0.6f, 0.9f, 1f));
            if (onNext != null)
            {
                UIFactory.BigButton(t, last ? "العبوا تاني من الأول" : "الفصل الجاي", new Vector2(0.5f, 0.5f), new Vector2(150, -150), new Vector2(340, 80), new Color(0.15f, 0.6f, 0.9f), () => onNext());
                if (onRetry != null) UIFactory.BigButton(t, "نعيد الفصل", new Vector2(0.5f, 0.5f), new Vector2(-150, -150), new Vector2(260, 80), new Color(0.85f, 0.5f, 0.15f), () => onRetry());
            }
            else UIFactory.Label(t, "مستنيين صاحبك يختار...", 32, new Vector2(0.5f, 0.5f), new Vector2(0, -150), new Color(1f, 0.7f, 0.25f));
        }

        public void Hide() { root.SetActive(false); }
    }
}
