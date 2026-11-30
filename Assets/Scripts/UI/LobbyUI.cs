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

        readonly GameObject root, menuGroup, roomGroup, creditsGroup;
        readonly Text statusTxt, codeTxt;
        readonly GameObject rolePanel;
        Button pedalsBtn, wheelBtn;
        GameObject shareBtn; Text tagline;

        static Sprite TexSpr(string path)
        {
            var t = Resources.Load<Texture2D>(path);
            return t == null ? null : Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
        }
        static RectTransform Img(Transform parent, Sprite sp, Vector2 anchor, Vector2 pos, Vector2 size, float rot, Color c)
        {
            var go = new GameObject("Img", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size; rt.localRotation = Quaternion.Euler(0, 0, rot);
            var im = go.GetComponent<Image>(); im.sprite = sp; im.preserveAspect = true; im.color = c; im.raycastTarget = false;
            return rt;
        }
        static GameObject Group(Transform parent, string name)
        {
            var g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(parent, false);
            var r = (RectTransform)g.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            return g;
        }

        public LobbyUI(Canvas canvas)
        {
            root = new GameObject("Lobby", typeof(RectTransform));
            root.transform.SetParent(canvas.transform, false);
            var rr = (RectTransform)root.transform;
            rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one;
            rr.offsetMin = rr.offsetMax = Vector2.zero;
            var t = root.transform;

            UIFactory.GradientBg(t);
            // decoration: wheel on the left, pedals on the right
            int decoA = t.childCount;
            Img(t, TexSpr("UI/wheel"), new Vector2(0.13f, 0.42f), Vector2.zero, new Vector2(300, 300), 14f, new Color(1, 1, 1, 0.95f));
            Img(t, TexSpr("UI/pedal_brake"), new Vector2(0.78f, 0.27f), Vector2.zero, new Vector2(150, 190), -6f, new Color(1, 1, 1, 0.95f));
            Img(t, TexSpr("UI/pedal_gas"), new Vector2(0.9f, 0.3f), Vector2.zero, new Vector2(150, 200), 6f, new Color(1, 1, 1, 0.95f));
            decoB = t.childCount; decoT = t;

            UIFactory.Shadowed(UIFactory.Label(t, "السواق الأعمى", 88, new Vector2(0.5f, 0.84f), Vector2.zero, new Color(1f, 0.85f, 0.3f)));
            tagline = UIFactory.Label(t, "واحد دوسات وواحد دريكسيون - مكالمة واتساب بينكم", 28, new Vector2(0.5f, 0.71f), Vector2.zero, new Color(1, 1, 1, 0.85f));

            // ---- menu ----
            menuGroup = Group(t, "Menu");
            UIFactory.BigButton(menuGroup.transform, "اعمل أوضة جديدة", new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(520, 100), new Color(0.15f, 0.5f, 0.85f), () => OnCreate?.Invoke());
            UIFactory.BigButton(menuGroup.transform, "ادخل أوضة بكود", new Vector2(0.5f, 0.34f), Vector2.zero, new Vector2(520, 100), new Color(0.2f, 0.65f, 0.35f), AskCode);
            UIFactory.BigButton(menuGroup.transform, "الشكر والحقوق", new Vector2(0.5f, 0.15f), Vector2.zero, new Vector2(300, 64), new Color(0.35f, 0.38f, 0.48f), () => creditsGroup.SetActive(true));

            // ---- room ----
            roomGroup = Group(t, "Room");
            UIFactory.RoundPanel(roomGroup.transform, new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(520, 130), new Color(0.03f, 0.05f, 0.1f, 0.9f));
            UIFactory.Label(roomGroup.transform, "كود الأوضة", 20, new Vector2(0.5f, 0.6f), new Vector2(0, 40), new Color(1, 1, 1, 0.7f));
            codeTxt = UIFactory.Label(roomGroup.transform, "", 76, new Vector2(0.5f, 0.6f), new Vector2(0, -10), Color.cyan);
            UIFactory.Shadowed(codeTxt);
            shareBtn = UIFactory.BigButton(roomGroup.transform, "ابعت دعوة بلينك", new Vector2(0.84f, 0.6f), Vector2.zero, new Vector2(300, 84), new Color(0.1f, 0.6f, 0.45f), () => OnShare?.Invoke()).gameObject;
            rolePanel = Group(roomGroup.transform, "RolePanel");
            UIFactory.RoundPanel(rolePanel.transform, new Vector2(0.5f, 0.3f), Vector2.zero, new Vector2(900, 150), new Color(0.03f, 0.05f, 0.1f, 0.9f));
            UIFactory.Label(rolePanel.transform, "اختار دورك:", 26, new Vector2(0.5f, 0.3f), new Vector2(0, 45), Color.white);
            pedalsBtn = UIFactory.BigButton(rolePanel.transform, "أنا البنزين والفرامل", new Vector2(0.5f, 0.3f), new Vector2(-215, -15), new Vector2(400, 76), new Color(0.85f, 0.45f, 0.1f), () => OnRole?.Invoke("pedals"));
            wheelBtn = UIFactory.BigButton(rolePanel.transform, "أنا الدريكسيون", new Vector2(0.5f, 0.3f), new Vector2(215, -15), new Vector2(400, 76), new Color(0.5f, 0.25f, 0.75f), () => OnRole?.Invoke("wheel"));

            statusTxt = UIFactory.Label(t, "", 30, new Vector2(0.5f, 0.075f), Vector2.zero, new Color(1f, 0.7f, 0.25f));
            UIFactory.Shadowed(statusTxt);

            // ---- credits ----
            creditsGroup = Group(t, "Credits");
            var cbg = UIFactory.Panel(creditsGroup.transform, new Vector2(0.5f, 0.5f), new Vector2(4000, 4000), new Color(0, 0, 0, 0.8f));
            cbg.gameObject.GetComponent<Image>().raycastTarget = true;
            UIFactory.RoundPanel(creditsGroup.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1060, 470), new Color(0.08f, 0.11f, 0.2f, 1f));
            UIFactory.Shadowed(UIFactory.Label(creditsGroup.transform, "الشكر والحقوق", 40, new Vector2(0.5f, 0.5f), new Vector2(0, 190), new Color(1f, 0.85f, 0.3f)));
            string[] lines = {
                "Characters: Modular Humanoid Characters (Male) by joaobaltieri, CC BY 4.0",
                "Characters: Human Fall Flat Player 1 by YourBoy, CC BY 4.0",
                "Cars (CC BY 4.0): Canyon '75, Lightbody '85, Fairheaven '80, LCT 3000 '95 by Daniel Zhabotinsky",
                "Mazda Miata by Lexyc16 | Ural 4320 by Ford mondeo | Chevrolet C10 by ROH3D",
                "Animals (CC BY 4.0): Camel by kdev66 | Cow by Josue Boisvert | Sheep by creosine | Goat by sambasivarao | Horse by abhayexe",
                "Road and ground textures: ambientCG.com, CC0",
                "Font: Tajawal, SIL Open Font License 1.1",
                "Sources: sketchfab.com and ambientcg.com"
            };
            for (int i = 0; i < lines.Length; i++) UIFactory.Label(creditsGroup.transform, lines[i], 21, new Vector2(0.5f, 0.5f), new Vector2(0, 140 - i * 36), new Color(0.9f, 0.92f, 0.97f));
            UIFactory.BigButton(creditsGroup.transform, "رجوع", new Vector2(0.5f, 0.5f), new Vector2(0, -190), new Vector2(240, 66), new Color(0.35f, 0.38f, 0.48f), () => creditsGroup.SetActive(false));
            creditsGroup.SetActive(false);

            roomGroup.SetActive(false);
            rolePanel.SetActive(false);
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
            menuGroup.SetActive(false); roomGroup.SetActive(true); Decos(false); if (tagline != null) tagline.gameObject.SetActive(false);
            codeTxt.text = code;
            if (shareBtn != null) shareBtn.SetActive(true);
        }
        int decoB; Transform decoT; int decoA0 = -1;
        void Decos(bool on) { if (decoT == null) return; for (int i = Mathf.Max(0, decoB - 3); i < decoB && i < decoT.childCount; i++) decoT.GetChild(i).gameObject.SetActive(on); }
        public void ShowRolePick(bool show) { rolePanel.SetActive(show); }
        public void MarkRole(string role)
        {
            // grey out the taken role
            if (role == "pedals" && pedalsBtn != null) pedalsBtn.interactable = false;
            if (role == "wheel" && wheelBtn != null) wheelBtn.interactable = false;
        }
        public void OpenCredits(bool on) { creditsGroup.SetActive(on); }
        public void Hide() { root.SetActive(false); }
        public void Show()
        {
            root.SetActive(true); Decos(true); if (tagline != null) tagline.gameObject.SetActive(true); menuGroup.SetActive(true); roomGroup.SetActive(false); rolePanel.SetActive(false); creditsGroup.SetActive(false);
            if (pedalsBtn != null) pedalsBtn.interactable = true; if (wheelBtn != null) wheelBtn.interactable = true;
        }
    }
}
