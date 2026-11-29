using UnityEngine;
using UnityEngine.UI;

namespace BlindDriver.UI
{
    // Main menu: create room, join room, pick role. All callbacks into GameManager.
    public class LobbyUI
    {
        public event System.Action OnCreate;
        public event System.Action<string> OnJoin;
        public event System.Action OnShare;
        public event System.Action<string> OnRole;   // "pedals" | "wheel"

        readonly GameObject root;
        readonly Text statusTxt, codeTxt;
        readonly GameObject rolePanel;
        Button pedalsBtn, wheelBtn;
        GameObject shareBtn;

        public LobbyUI(Canvas canvas)
        {
            root = new GameObject("Lobby", typeof(RectTransform));
            root.transform.SetParent(canvas.transform, false);
            var rr = (RectTransform)root.transform;
            rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one;
            rr.offsetMin = rr.offsetMax = Vector2.zero;

            var bg = UIFactory.Panel(root.transform, new Vector2(0.5f, 0.5f), new Vector2(4000, 4000), new Color(0.07f, 0.09f, 0.14f));
            UIFactory.Label(bg, "السواق الأعمى", 80, new Vector2(0.5f, 0.82f), Vector2.zero, new Color(1f, 0.85f, 0.3f));
            UIFactory.Label(bg, "واحد دوسات وواحد دريكسيون - مكالمة واتساب بينكم", 30, new Vector2(0.5f, 0.72f), Vector2.zero, Color.white);

            UIFactory.BigButton(bg, "اعمل أوضة جديدة", new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(480, 110), new Color(0.15f, 0.5f, 0.8f), () => OnCreate?.Invoke());
            UIFactory.BigButton(bg, "ادخل أوضة بكود", new Vector2(0.5f, 0.38f), Vector2.zero, new Vector2(480, 110), new Color(0.2f, 0.65f, 0.35f), AskCode);

            statusTxt = UIFactory.Label(bg, "", 34, new Vector2(0.5f, 0.22f), Vector2.zero, new Color(1f, 0.6f, 0.2f));
            codeTxt = UIFactory.Label(bg, "", 90, new Vector2(0.5f, 0.62f), Vector2.zero, Color.cyan);

            rolePanel = UIFactory.Panel(bg, new Vector2(0.5f, 0.42f), new Vector2(1000, 260), new Color(0, 0, 0, 0.65f)).gameObject;
            UIFactory.Label(rolePanel.transform, "اختار دورك:", 36, new Vector2(0.5f, 0.85f), Vector2.zero, Color.white);
            pedalsBtn = UIFactory.BigButton(rolePanel.transform, "أنا البنزين والفرامل", new Vector2(0.25f, 0.35f), Vector2.zero, new Vector2(430, 110), new Color(0.8f, 0.45f, 0.1f), () => OnRole?.Invoke("pedals"));
            wheelBtn = UIFactory.BigButton(rolePanel.transform, "أنا الدريكسيون", new Vector2(0.75f, 0.35f), Vector2.zero, new Vector2(430, 110), new Color(0.5f, 0.2f, 0.7f), () => OnRole?.Invoke("wheel"));
            shareBtn = UIFactory.BigButton(bg, "ابعت دعوة بلينك", new Vector2(0.5f, 0.28f), Vector2.zero, new Vector2(420, 90), new Color(0.1f, 0.6f, 0.45f), () => OnShare?.Invoke()).gameObject;
            shareBtn.SetActive(false);
            rolePanel.SetActive(false);
            codeTxt.gameObject.SetActive(false);
        }

        TouchScreenKeyboard kb;
        void AskCode()
        {
            kb = TouchScreenKeyboard.Open("", TouchScreenKeyboardType.NumberPad, false, false, false, false, "code", 6);
        }

        // Called every frame by GameManager. Returns the code once the keyboard closes with text.
        public string PollKeyboard()
        {
            if (kb != null && (kb.status == TouchScreenKeyboard.Status.Done || kb.status == TouchScreenKeyboard.Status.Canceled))
            {
                var t = kb.text;
                kb = null;
                if (!string.IsNullOrEmpty(t)) return t.Trim();
            }
            return null;
        }

        public void ShowStatus(string s)
        {
            statusTxt.text = BlindDriver.Util.ArabicShaper.IsArabic(s) ? BlindDriver.Util.ArabicShaper.Shape(s) : s;
        }
        public void ShowCode(string code)
        {
            codeTxt.gameObject.SetActive(true);
            codeTxt.text = code;
            if (shareBtn != null) shareBtn.SetActive(true);
        }
        public void ShowRolePick(bool show) { rolePanel.SetActive(show); }
        public void MarkRole(string role)
        {
            // grey out the taken role
            if (role == "pedals" && pedalsBtn != null) pedalsBtn.interactable = false;
            if (role == "wheel" && wheelBtn != null) wheelBtn.interactable = false;
        }
        public void Hide() { root.SetActive(false); }
        public void Show() { root.SetActive(true); rolePanel.SetActive(false); codeTxt.gameObject.SetActive(false); if (shareBtn != null) shareBtn.SetActive(false); }
    }
}
