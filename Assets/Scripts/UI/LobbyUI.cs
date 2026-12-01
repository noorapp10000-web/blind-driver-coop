using UnityEngine;
using UnityEngine.UI;
using BlindDriver.Util;

namespace BlindDriver.UI
{
    // Main menu, join-by-code screen, shared room screen (pick role, host starts), credits.
    public class LobbyUI
    {
        public event System.Action OnCreate;
        public event System.Action<string> OnJoin;
        public event System.Action OnShare;
        public event System.Action<string> OnRole;   // "pedals" | "wheel"
        public event System.Action OnStart;

        readonly GameObject root, menuGroup, joinGroup, roomGroup, creditsGroup, creditsFull;
        readonly Text statusTxt, codeTxt;
        GameObject decoRoot, shareBtn, startBtn;
        Text startLbl, hostLbl, peerLbl, waitLbl, joinErr;
        Image startImg;
        readonly Text[] digitTxt = new Text[4];
        readonly Image[] digitBox = new Image[4];
        string joinCode = "";

        class Card { public Button btn; public Image img; public Text chip; public Image chipBg; }
        readonly Card wheelCard = new Card(), pedalsCard = new Card();
        string curMy, curPeer; bool curPeerHere, curHost;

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
        static void SetT(Text t, string s) { t.text = ArabicShaper.IsArabic(s) ? ArabicShaper.Shape(s) : s; }
        static readonly Vector2 C = new Vector2(0.5f, 0.5f);

        public LobbyUI(Canvas canvas)
        {
            root = new GameObject("Lobby", typeof(RectTransform));
            root.transform.SetParent(canvas.transform, false);
            var rr = (RectTransform)root.transform;
            rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one;
            rr.offsetMin = rr.offsetMax = Vector2.zero;
            var t = root.transform;

            UIFactory.GradientBg(t);
            // soft road stripes at the bottom as a backdrop
            for (int i = 0; i < 7; i++)
                UIFactory.Panel(t, new Vector2(0.5f, 0f), new Vector2(120, 14), new Color(1, 1, 1, 0.07f)).anchoredPosition = new Vector2(-540 + i * 180, 34);

            // decoration: wheel on the left, pedals on the right (menu only)
            decoRoot = Group(t, "Deco");
            Img(decoRoot.transform, TexSpr("UI/wheel"), C, new Vector2(-470, -10), new Vector2(300, 300), 14f, new Color(1, 1, 1, 0.95f));
            Img(decoRoot.transform, TexSpr("UI/pedal_brake"), C, new Vector2(400, -70), new Vector2(150, 190), -6f, new Color(1, 1, 1, 0.95f));
            Img(decoRoot.transform, TexSpr("UI/pedal_gas"), C, new Vector2(530, -60), new Vector2(150, 200), 6f, new Color(1, 1, 1, 0.95f));

            // ---- menu ----
            menuGroup = Group(t, "Menu");
            UIFactory.Shadowed(UIFactory.Label(menuGroup.transform, "السواق الأعمى", 104, C, new Vector2(0, 205), new Color(1f, 0.85f, 0.3f)));
            UIFactory.Label(menuGroup.transform, "واحد بيسوق وواحد على البنزين، ومكالمة واتساب بينكم", 32, C, new Vector2(0, 118), new Color(1, 1, 1, 0.88f));
            UIFactory.BigButton(menuGroup.transform, "اعمل أوضة جديدة", C, new Vector2(0, 15), new Vector2(560, 104), new Color(0.15f, 0.5f, 0.85f), () => OnCreate?.Invoke());
            UIFactory.BigButton(menuGroup.transform, "ادخل أوضة بكود", C, new Vector2(0, -105), new Vector2(560, 104), new Color(0.2f, 0.65f, 0.35f), () => OpenJoin(true));
            UIFactory.BigButton(menuGroup.transform, "الشكر والحقوق", C, new Vector2(0, -210), new Vector2(300, 62), new Color(0.35f, 0.38f, 0.48f), () => creditsGroup.SetActive(true));

            // ---- join by code (own number pad, no system keyboard) ----
            joinGroup = Group(t, "Join");
            var jb = UIFactory.Panel(joinGroup.transform, C, new Vector2(4000, 4000), new Color(0, 0, 0, 0.55f));
            jb.gameObject.GetComponent<Image>().raycastTarget = true;
            UIFactory.RoundPanel(joinGroup.transform, C, Vector2.zero, new Vector2(820, 520), new Color(0.08f, 0.11f, 0.2f, 1f));
            UIFactory.Shadowed(UIFactory.Label(joinGroup.transform, "اكتب كود الأوضة", 44, C, new Vector2(0, 205), new Color(1f, 0.85f, 0.3f)));
            for (int i = 0; i < 4; i++)
            {
                var p = UIFactory.RoundPanel(joinGroup.transform, C, new Vector2(-165 + i * 110, 120), new Vector2(96, 110), new Color(0.03f, 0.05f, 0.1f, 1f), false);
                digitBox[i] = p.GetComponent<Image>();
                digitTxt[i] = UIFactory.Label(joinGroup.transform, "", 78, C, new Vector2(-165 + i * 110, 120), Color.cyan);
            }
            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" };
            for (int i = 0; i < 10; i++)
            {
                string k = keys[i]; int col = i % 5, row = i / 5;
                UIFactory.BigButton(joinGroup.transform, k, C, new Vector2(-240 + col * 120, 20 - row * 82), new Vector2(104, 70), new Color(0.2f, 0.28f, 0.5f), () => JoinKey(k));
            }
            joinErr = UIFactory.Label(joinGroup.transform, "", 26, C, new Vector2(0, -110), new Color(1f, 0.5f, 0.45f));
            UIFactory.BigButton(joinGroup.transform, "مسح", C, new Vector2(-280, -185), new Vector2(190, 72), new Color(0.75f, 0.3f, 0.25f), () => JoinKey("<"));
            UIFactory.BigButton(joinGroup.transform, "ادخل", C, new Vector2(0, -185), new Vector2(330, 80), new Color(0.2f, 0.65f, 0.35f), SubmitJoin);
            UIFactory.BigButton(joinGroup.transform, "رجوع", C, new Vector2(280, -185), new Vector2(190, 72), new Color(0.35f, 0.38f, 0.48f), () => OpenJoin(false));
            joinGroup.SetActive(false);

            // ---- room: one shared screen for both players ----
            roomGroup = Group(t, "Room");
            UIFactory.RoundPanel(roomGroup.transform, C, new Vector2(-50, 218), new Vector2(480, 104), new Color(0.03f, 0.05f, 0.1f, 0.92f));
            UIFactory.Label(roomGroup.transform, "كود الأوضة", 24, C, new Vector2(-205, 218), new Color(1, 1, 1, 0.75f));
            codeTxt = UIFactory.Label(roomGroup.transform, "", 74, C, new Vector2(15, 218), Color.cyan);
            UIFactory.Shadowed(codeTxt);
            shareBtn = UIFactory.BigButton(roomGroup.transform, "ابعت دعوة بلينك", C, new Vector2(400, 218), new Vector2(340, 84), new Color(0.1f, 0.6f, 0.45f), () => OnShare?.Invoke()).gameObject;

            MakeCard(roomGroup.transform, wheelCard, new Vector2(300, 28), "UI/wheel", "الدريكسيون", "بتشوف الطريق وبتوجّه صاحبك", "wheel");
            MakeCard(roomGroup.transform, pedalsCard, new Vector2(-300, 28), "UI/pedal_gas", "البنزين والفرامل", "مبتشوفش الطريق وبتسمع كلام صاحبك", "pedals");

            hostLbl = UIFactory.Label(roomGroup.transform, "", 30, C, new Vector2(300, -135), Color.white);
            peerLbl = UIFactory.Label(roomGroup.transform, "", 30, C, new Vector2(-300, -135), Color.white);
            startBtn = UIFactory.BigButton(roomGroup.transform, "يلا نبدأ!", C, new Vector2(0, -215), new Vector2(520, 92), new Color(0.2f, 0.7f, 0.3f), () => OnStart?.Invoke()).gameObject;
            startImg = startBtn.GetComponent<Image>();
            waitLbl = UIFactory.Label(roomGroup.transform, "", 32, C, new Vector2(0, -215), new Color(1f, 0.75f, 0.3f));
            roomGroup.SetActive(false);

            statusTxt = UIFactory.Label(t, "", 32, new Vector2(0.5f, 0.06f), Vector2.zero, new Color(1f, 0.7f, 0.25f));
            UIFactory.Shadowed(statusTxt);

            // ---- credits ----
            creditsGroup = Group(t, "Credits");
            var cbg = UIFactory.Panel(creditsGroup.transform, C, new Vector2(4000, 4000), new Color(0, 0, 0, 0.8f));
            cbg.gameObject.GetComponent<Image>().raycastTarget = true;
            UIFactory.RoundPanel(creditsGroup.transform, C, Vector2.zero, new Vector2(1160, 520), new Color(0.08f, 0.11f, 0.2f, 1f));
            UIFactory.Shadowed(UIFactory.Label(creditsGroup.transform, "الشكر والحقوق", 44, C, new Vector2(0, 218), new Color(1f, 0.85f, 0.3f)));
            string[] lines = {
                "Characters: Modular Humanoid Characters (Male) by joaobaltieri, CC BY 4.0",
                "Cars (CC BY 4.0): Canyon '75, Lightbody '85, Fairheaven '80, LCT 3000 '95 by Daniel Zhabotinsky",
                "Mazda Miata by Lexyc16 | Ural4320 fire truck by tnikita | Chevrolet C10 by ROH3D",
                "Animals (CC BY 4.0): Camel by E.A.Cornell | Cow by Josue Boisvert | Sheep by creosine | Goat by sambasivarao | Horse by abhayexe",
                "Trees (CC BY 4.0): Palm by Next Spring | Saguaro cactus and Norway spruce by PlantCatalog | Birch by evolveduk",
                "Desert props (CC BY 4.0): Ruins by local.yany | Bedouin tent by Jamil_Khalili | Old well by glowbox3d",
                "Stop sign by Yanez-Designs | Donkey by WildMesh_3D | Tires by ZiemniaQ | Barriers by sabriayes, sousinho",
                "Chapters (CC BY 4.0): Log chalet by artel_3D | Beach set by jungle_jim | Fisher boat by Batuhan13",
                "Neon sign by alexbescg | Race arch by OneUpGameAssets",
                "Rocks, props and skies: Poly Haven (polyhaven.com), CC0 1.0",
                "Road and ground textures: ambientCG.com and Poly Haven, CC0 1.0",
                "Font: IBM Plex Sans Arabic, SIL Open Font License 1.1",
                "Full list: CREDITS.md | Sources: sketchfab.com, polyhaven.com, ambientcg.com"
            };
            for (int i = 0; i < lines.Length; i++) { var lt = UIFactory.Label(creditsGroup.transform, lines[i], 23, C, new Vector2(0, 165 - i * 31), new Color(0.9f, 0.92f, 0.97f)); ((RectTransform)lt.transform).sizeDelta = new Vector2(1120, 40); lt.horizontalOverflow = HorizontalWrapMode.Wrap; lt.resizeTextForBestFit = true; lt.resizeTextMaxSize = 23; lt.resizeTextMinSize = 12; }
            UIFactory.BigButton(creditsGroup.transform, "رجوع", C, new Vector2(-200, -215), new Vector2(260, 70), new Color(0.35f, 0.38f, 0.48f), () => creditsGroup.SetActive(false));
            creditsGroup.SetActive(false);

            // ---- full credits page (scrollable, bundled CREDITS.md) ----
            creditsFull = Group(t, "CreditsFull");
            var fbg = UIFactory.Panel(creditsFull.transform, C, new Vector2(4000, 4000), new Color(0, 0, 0, 0.85f));
            fbg.gameObject.GetComponent<Image>().raycastTarget = true;
            UIFactory.RoundPanel(creditsFull.transform, C, Vector2.zero, new Vector2(1160, 720), new Color(0.08f, 0.11f, 0.2f, 1f));
            UIFactory.Shadowed(UIFactory.Label(creditsFull.transform, "Full Credits", 36, C, new Vector2(0, 322), new Color(1f, 0.85f, 0.3f)));
            var scrollGO = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
            var srt = (RectTransform)scrollGO.transform; srt.SetParent(creditsFull.transform, false);
            srt.anchorMin = C; srt.anchorMax = C; srt.pivot = new Vector2(0.5f, 0.5f); srt.anchoredPosition = new Vector2(0, 8); srt.sizeDelta = new Vector2(1100, 560);
            var vpGO = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            var vrt = (RectTransform)vpGO.transform; vrt.SetParent(srt, false);
            vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one; vrt.offsetMin = Vector2.zero; vrt.offsetMax = Vector2.zero;
            vpGO.GetComponent<Image>().color = new Color(0, 0, 0, 0.25f);
            var ctGO = new GameObject("Content", typeof(RectTransform), typeof(ContentSizeFitter), typeof(VerticalLayoutGroup));
            var crt = (RectTransform)ctGO.transform; crt.SetParent(vrt, false);
            crt.anchorMin = new Vector2(0, 1); crt.anchorMax = new Vector2(1, 1); crt.pivot = new Vector2(0.5f, 1); crt.anchoredPosition = Vector2.zero;
            ctGO.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var vlg = ctGO.GetComponent<VerticalLayoutGroup>(); vlg.childControlWidth = true; vlg.childControlHeight = true; vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false; vlg.padding = new RectOffset(18, 18, 10, 10);
            var ctxt = UIFactory.Label(crt, "", 16, new Vector2(0, 1), Vector2.zero, new Color(0.9f, 0.92f, 0.97f));
            ctxt.alignment = TextAnchor.UpperLeft; ctxt.horizontalOverflow = HorizontalWrapMode.Wrap; ctxt.verticalOverflow = VerticalWrapMode.Overflow;
            var creditsAsset = Resources.Load<TextAsset>("UI/credits");
            ctxt.text = creditsAsset != null ? creditsAsset.text : "Full credits: see CREDITS.md on the release page.";
            var sr = scrollGO.GetComponent<ScrollRect>(); sr.viewport = vrt; sr.content = crt; sr.horizontal = false;
            UIFactory.BigButton(creditsFull.transform, "رجوع", C, new Vector2(0, -322), new Vector2(260, 60), new Color(0.35f, 0.38f, 0.48f), () => creditsFull.SetActive(false));
            creditsFull.SetActive(false);
            UIFactory.BigButton(creditsGroup.transform, "القائمة الكاملة", C, new Vector2(200, -215), new Vector2(280, 70), new Color(0.3f, 0.42f, 0.5f), () => creditsFull.SetActive(true));
        }

        void MakeCard(Transform parent, Card cd, Vector2 pos, string icon, string title, string sub, string role)
        {
            cd.btn = UIFactory.BigButton(parent, "", C, pos, new Vector2(540, 270), new Color(0.16f, 0.22f, 0.4f), () => OnCardTap(role));
            var rt = (RectTransform)cd.btn.transform;
            cd.img = cd.btn.GetComponent<Image>();
            var lab = rt.Find("Label"); if (lab != null) lab.gameObject.SetActive(false);
            var gl = rt.Find("Gloss"); if (gl != null) gl.gameObject.SetActive(false);
            Img(rt, TexSpr(icon), C, new Vector2(0, 62), new Vector2(120, 120), role == "wheel" ? 10f : 0f, Color.white);
            UIFactory.Shadowed(UIFactory.Label(rt, title, 44, C, new Vector2(0, -22), new Color(1f, 0.9f, 0.4f)));
            var st = UIFactory.Label(rt, sub, 25, C, new Vector2(0, -66), new Color(1, 1, 1, 0.9f));
            ((RectTransform)st.transform).sizeDelta = new Vector2(500, 40);
            var cp = UIFactory.RoundPanel(rt, C, new Vector2(0, -108), new Vector2(330, 48), new Color(0, 0, 0, 0.45f), false);
            cd.chipBg = cp.GetComponent<Image>();
            cd.chip = UIFactory.Label(rt, "", 28, C, new Vector2(0, -108), Color.white);
        }

        void OnCardTap(string role)
        {
            if (curPeer == role) return;           // friend already has it
            OnRole?.Invoke(role);
        }

        // ---- join pad ----
        void JoinKey(string k)
        {
            if (k == "<") { if (joinCode.Length > 0) joinCode = joinCode.Substring(0, joinCode.Length - 1); }
            else if (joinCode.Length < 4) joinCode += k;
            if (joinErr != null) SetT(joinErr, "");
            RefreshJoin();
        }
        void RefreshJoin()
        {
            for (int i = 0; i < 4; i++)
            {
                digitTxt[i].text = i < joinCode.Length ? joinCode[i].ToString() : "";
                digitBox[i].color = i == joinCode.Length ? new Color(0.1f, 0.3f, 0.45f, 1f) : new Color(0.03f, 0.05f, 0.1f, 1f);
            }
        }
        void SubmitJoin()
        {
            if (joinCode.Length < 4) { SetT(joinErr, "اكتب الكود كله (٤ أرقام)"); return; }
            SetT(joinErr, "بيدخل...");
            OnJoin?.Invoke(joinCode);
        }
        public void OpenJoin(bool on)
        {
            joinGroup.SetActive(on);
            if (on) { joinCode = ""; if (joinErr != null) SetT(joinErr, ""); RefreshJoin(); }
        }
        public void JoinError(string msg) { if (joinGroup.activeSelf) SetT(joinErr, msg); }

        // kept for the old call site: no system keyboard anymore
        public string PollKeyboard() { return null; }

        public void ShowStatus(string s) { SetT(statusTxt, s); }

        // ---- room ----
        public void ShowRoom(string code, bool host)
        {
            menuGroup.SetActive(false); joinGroup.SetActive(false); roomGroup.SetActive(true); decoRoot.SetActive(false);
            codeTxt.text = code;
            curHost = host;
            shareBtn.SetActive(host);
            SetRoom(null, null, !host);
        }
        public void SetRoom(string my, string peer, bool peerHere)
        {
            curMy = my; curPeer = peer; curPeerHere = peerHere;
            ApplyCard(wheelCard, "wheel");
            ApplyCard(pedalsCard, "pedals");
            SetT(hostLbl, curHost ? "إنت: صاحب الأوضة" : "إنت: ضيف");
            SetT(peerLbl, peerHere ? "صاحبك: دخل" : "صاحبك: لسه مدخلش");
            peerLbl.color = peerHere ? new Color(0.5f, 1f, 0.6f) : new Color(1f, 0.7f, 0.3f);
            bool ready = peerHere && my != null && peer != null && my != peer;
            startBtn.SetActive(curHost);
            waitLbl.gameObject.SetActive(!curHost);
            if (curHost)
            {
                startImg.color = ready ? new Color(0.2f, 0.7f, 0.3f) : new Color(0.3f, 0.33f, 0.4f);
                var l = startBtn.transform.Find("Label");
                if (l != null) { var tx = l.GetComponent<Text>(); SetT(tx, ready ? "يلا نبدأ!" : (!peerHere ? "مستنيين صاحبك يدخل" : "اختاروا الأدوار الأول")); }
                startBtn.GetComponent<Button>().interactable = ready;
            }
            else
            {
                SetT(waitLbl, ready ? "مستني صاحب الأوضة يدوس ابدأ" : (my == null ? "اختار دورك" : "مستني صاحبك يختار"));
            }
        }
        void ApplyCard(Card cd, string role)
        {
            bool mine = curMy == role, theirs = curPeer == role;
            cd.img.color = mine ? new Color(0.12f, 0.58f, 0.36f) : (theirs ? new Color(0.78f, 0.42f, 0.12f) : new Color(0.16f, 0.22f, 0.4f));
            SetT(cd.chip, mine ? "دورك" : (theirs ? "دور صاحبك" : "اضغط عشان تختاره"));
            cd.chipBg.color = mine ? new Color(0, 0.25f, 0.1f, 0.6f) : (theirs ? new Color(0.3f, 0.12f, 0, 0.6f) : new Color(0, 0, 0, 0.45f));
        }

        public void OpenCredits(bool on) { creditsGroup.SetActive(on); if (!on) creditsFull.SetActive(false); }
        public void Hide() { root.SetActive(false); }
        public void Show()
        {
            root.SetActive(true); decoRoot.SetActive(true); menuGroup.SetActive(true); joinGroup.SetActive(false); roomGroup.SetActive(false); creditsGroup.SetActive(false); creditsFull.SetActive(false);
            curMy = null; curPeer = null;
        }
    }
}
