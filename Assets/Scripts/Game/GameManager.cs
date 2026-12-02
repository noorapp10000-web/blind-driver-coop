using BlindDriver.Net;
using BlindDriver.UI;
using UnityEngine;

namespace BlindDriver.Game
{
    public class GameManager : MonoBehaviour
    {
        public const string RELAY_URL = "wss://relay-production-4900ba11.up.railway.app";

        enum Phase { Lobby, Countdown, Racing, Finished, Paused }
        Phase pausedFrom = Phase.Racing;
        public const string INVITE_BASE = "https://relay-production-4900ba11.up.railway.app/j/";

        RelayClient net;
        LobbyUI lobby;
        DriverHUD driverHUD;
        NavigatorHUD navHUD;
        GameAudio audio_;
        float talkTimer; int talkN;
        GameObject[] zoo;
        Canvas canvas;

        Phase phase = Phase.Lobby;
        string myRole;            // "pedals" | "wheel"
        string peerRole;
        bool isHost, peerPresent;
        void RefreshRoom() { lobby.SetRoom(myRole, peerRole, peerPresent); }
        bool Master { get { return myRole == "wheel"; } }

        Track track;
        CarSim sim = new CarSim();
        CarVisual car;
        GameObject worldRoot;
        Camera cam;
        int levelIdx;
        int nextCheckpoint;       // index into checkpoint stations
        float raceTime;
        float countdown;
        float stateTimer, inputTimer;
        float invuln;
        MsgState lastRemote;
        float finishTime; CardUI cards; int crashN; int lastZone = -1; float lastS;

        Material roadMat, groundMat, obMat, cpMat, bodyMat, darkMat;

        void Start()
        {
            Shader.SetGlobalFloat("_BDClipY", 1e9f);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            canvas = UIFactory.EnsureCanvas();
            audio_ = new GameAudio(gameObject);

            MakeMaterials();
            SetupCameraAndLight();

            lobby = new LobbyUI(canvas);
            cards = new CardUI(canvas);
            lobby.OnCreate += () => { isHost = true; peerPresent = false; lobby.ShowStatus("بيفتح الأوضة..."); EnsureNet(); net.Send(new MsgCreate()); };
            lobby.OnJoin += (code) => { isHost = false; peerPresent = false; lobby.ShowStatus("بيدخل..."); EnsureNet(); net.Send(MsgJoin.Of(code)); };
            lobby.OnRole += PickRole;
            lobby.OnStart += () => { if (isHost && peerPresent && myRole != null && peerRole != null && myRole != peerRole) { NL("host pressed start"); net.Send(MsgEvent.Of("start:" + levelIdx)); BeginCountdown(); } };
            lobby.OnShare += () => { if (net != null && net.RoomCode != null) ShareInvite(net.RoomCode); };
            Application.deepLinkActivated += OnDeepLink;
            if (!string.IsNullOrEmpty(Application.absoluteURL)) OnDeepLink(Application.absoluteURL);

#if BD_DEMO_AUTOSTART
            StartCoroutine(DemoRun());
#else
            if (System.Environment.CommandLine.Contains("-bd-demo")) StartCoroutine(DemoRun());
#endif
        }

        void EnsureNet()
        {
            if (net != null) return;
            net = new RelayClient(RELAY_URL);
            net.OnJson += HandleJson;
            net.OnErrorEvt += e => lobby.ShowStatus("مشكلة نت: حاول تاني");
            net.OnClosed += () => { if (phase == Phase.Lobby) lobby.ShowStatus("الاتصال اتقطع"); };
            net.OnDropped += () => PauseGame("النت فصل عندك... بحاول أرجع");
            net.OnRestored += () => ResumeGame();
            net.OnRejoinFailed += () => BackToLobby("الاتصال راح، ابدأوا أوضة جديدة");
            net.Connect();
        }

        void MakeMaterials()
        {
            roadMat = Mat(new Color(0.25f, 0.25f, 0.28f));
            groundMat = Mat(new Color(0.35f, 0.55f, 0.3f));
            obMat = Mat(new Color(0.9f, 0.15f, 0.1f));
            cpMat = Mat(new Color(1f, 0.85f, 0.1f));
            bodyMat = Mat(new Color(0.85f, 0.2f, 0.15f));
            darkMat = Mat(new Color(0.1f, 0.1f, 0.12f));
        }
        static Material Mat(Color c)
        {
            var m = new Material(Shader.Find("BlindDriver/FlatLit"));
            m.color = c;
            return m;
        }

        Light sunLight;
        void SetupCameraAndLight()
        {
            var camGo = new GameObject("MainCamera");
            cam = camGo.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.Skybox;
            var lightGo = new GameObject("Sun");
            var l = lightGo.AddComponent<Light>(); sunLight = l;
            l.type = LightType.Directional;
            l.intensity = 1.25f;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.42f;
            l.shadowBias = 0.05f;
            l.shadowNormalBias = 0.4f;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowDistance = 55f;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowCascades = 2;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            lightGo.transform.rotation = Quaternion.Euler(50, -30, 0);
            RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.7f);
        }

        int vehicleIdx = 0;
        GameObject studioBack, studioFloor;
        float vehTimer;

        void BuildWorld(int idx)
        { camSnap = true;
            if (worldRoot != null) Destroy(worldRoot);
            if (car != null && car.root != null) Destroy(car.root);
            Resources.UnloadUnusedAssets();
            levelIdx = Mathf.Clamp(idx, 0, TrackData.Levels().Length - 1);

            var th = Theme.Get(TrackData.Levels()[levelIdx].theme);
            groundMat.color = th.groundTint; roadMat.color = th.roadTint;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable; groundMat.mainTexture = Resources.Load<Texture2D>("Tex/" + th.ground); groundMat.SetFloat("_Det", 1f); if (groundMat.mainTexture != null) { groundMat.mainTexture.anisoLevel = 8; groundMat.mainTexture.filterMode = FilterMode.Trilinear; }
            roadMat.mainTexture = Resources.Load<Texture2D>("Tex/" + th.road);
            CarVisual.Lights = th.sky.r + th.sky.g + th.sky.b < 1.2f || th.fogDensity >= .01f;
            obMat.color = th.obstacle; cpMat.color = th.checkpoint;
            RenderSettings.ambientLight = th.ambient;
            if (sunLight != null) { bool des = TrackData.Levels()[levelIdx].theme == 1; sunLight.color = des ? new Color(1f, 0.9f, 0.72f) : Color.white; sunLight.intensity = des ? 1.35f : 1.25f; sunLight.transform.rotation = des ? Quaternion.Euler(38, -35, 0) : Quaternion.Euler(50, -30, 0); }
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = th.fog;
            Shader.SetGlobalColor("_BDFogCol", th.fog); Shader.SetGlobalFloat("_BDFogD", th.fogDensity);

            if (skyDome != null) Destroy(skyDome);
            if (true)
            {
                var gt = new Texture2D(2, 64, TextureFormat.RGBA32, false); gt.wrapMode = TextureWrapMode.Clamp;
                Color top = TrackData.Levels()[levelIdx].theme == 1 ? new Color(0.22f, 0.5f, 0.92f) : th.sky * 0.9f, hor = TrackData.Levels()[levelIdx].theme == 1 ? new Color(0.98f, 0.86f, 0.66f) : th.fog; top.a = 1f; hor.a = 1f;
                for (int y = 0; y < 64; y++) { float v = y / 63f; Color cc = v < 0.5f ? hor : Color.Lerp(hor, top, Mathf.Pow(Mathf.Clamp01((v - 0.5f) * 2f), 0.3f)); for (int x = 0; x < 2; x++) gt.SetPixel(x, y, cc); }
                gt.Apply();
                skyDome = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(skyDome.GetComponent<Collider>());
                skyDome.transform.localScale = Vector3.one * 120f;
                var sm = new Material(Shader.Find("BlindDriver/FlatLit")); sm.mainTexture = gt; sm.SetFloat("_Emis", 1f); sm.SetFloat("_TexEm", 1f); sm.SetFloat("_ZW", 0f); sm.renderQueue = 1000;
                skyDome.GetComponent<MeshRenderer>().sharedMaterial = sm; skyDome.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var sun = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(sun.GetComponent<Collider>());
                sun.transform.SetParent(skyDome.transform, false); sun.transform.localPosition = new Vector3(0.18f, 0.2f, 0.42f); sun.transform.localScale = Vector3.one * 0.045f;
                var sn = new Material(Shader.Find("BlindDriver/FlatLit")); sn.color = new Color(1f, 0.96f, 0.75f); sn.SetFloat("_Emis", 1f); sn.SetFloat("_ZW", 0f); sn.renderQueue = 1001;
                sun.GetComponent<MeshRenderer>().sharedMaterial = sn; sun.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; sun.SetActive(th.sky.r + th.sky.g + th.sky.b > 1.5f && !th.snow);
                { var skyTex = Resources.Load<Texture2D>("Sky/sky" + (levelIdx % 12)); if (skyTex != null) { skyTex.wrapMode = TextureWrapMode.Repeat; skyTex.filterMode = FilterMode.Bilinear; sm.mainTexture = skyTex; sun.SetActive(false); } }
            }
            var data = TrackData.Levels()[levelIdx];
            track = new Track(data);
            worldRoot = track.BuildVisual(roadMat, groundMat, obMat, cpMat);
            vehicleIdx = Story.VehicleFor(levelIdx);
            car = new CarVisual(bodyMat, darkMat, vehicleIdx);
            sim.Reset(track.StartPos, track.StartHeading);
            nextCheckpoint = 0;
            raceTime = 0;
            invuln = 0;
            lastS = 0; lastZone = -1; warned = null; mudNext = 0f; pzOn = false; pzNext = 30f;
        }

        bool netTest;
        static void NL(string m) { Debug.Log("[BD-NET] " + m); }

        void PickRole(string role)
        {
            NL("pick role " + role);
            if (peerRole == role) return;
            myRole = role;
            net?.Send(MsgRole.Of(role));
            RefreshRoom();
            CheckStart();
        }

        void CheckStart()
        {
            if (myRole == null || peerRole == null || myRole == peerRole) return;
            if (netTest && isHost) { NL("both ready, starting"); net.Send(MsgEvent.Of("start:" + levelIdx)); BeginCountdown(); }
        }

        public bool IsPaused { get { return phase == Phase.Paused; } }

        void PauseGame(string msg)
        {
            NL("PauseGame phase=" + phase);
            if (phase == Phase.Lobby) { lobby.ShowStatus(msg); return; }
            if (phase == Phase.Finished) return;
            if (phase != Phase.Paused) pausedFrom = phase;
            phase = Phase.Paused;
            remoteTh = 0; remoteBr = 0; remoteGear = 1;
            if (audio_ != null) audio_.SetSpeed(0, 27f);
            SetStatus(msg);
        }

        void ResumeGame()
        {
            NL("ResumeGame phase=" + phase);
            if (phase != Phase.Paused) { if (phase == Phase.Lobby) lobby.ShowStatus("صاحبك رجع"); return; }
            // short countdown so nobody is surprised, held inputs are cleared
            remoteTh = 0; remoteBr = 0; remoteGear = 1;
            phase = Phase.Countdown;
            countdown = 3.2f;
            resumeToRacing = pausedFrom == Phase.Racing;
        }
        bool resumeToRacing;

        void BackToLobby(string msg)
        {
            phase = Phase.Lobby;
            if (driverHUD != null) { driverHUD.Destroy(); driverHUD = null; }
            if (navHUD != null) { navHUD.Destroy(); navHUD = null; }
            lobby.Show();
            lobby.ShowStatus(msg);
            myRole = null; peerRole = null; peerPresent = false; isHost = false;
            if (net != null) { net.Close(); net = null; }
        }

        public void ShareInvite(string code)
        {
            string link = INVITE_BASE + code;
            string text = "تعالى نلعب السواق الأعمى! دوس على اللينك وادخل الأوضة (كود " + code + "): " + link;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var intentClass = new AndroidJavaClass("android.content.Intent");
                var intent = new AndroidJavaObject("android.content.Intent");
                intent.Call<AndroidJavaObject>("setAction", intentClass.GetStatic<string>("ACTION_SEND"));
                intent.Call<AndroidJavaObject>("setType", "text/plain");
                intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_TEXT"), text);
                var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, "ابعت الدعوة");
                var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                up.GetStatic<AndroidJavaObject>("currentActivity").Call("startActivity", chooser);
            }
            catch (System.Exception e) { Debug.Log("share failed " + e.Message); }
#else
            GUIUtility.systemCopyBuffer = text;
#endif
        }

        // blinddriver://join/1234  (opened from the https invite page)
        void OnDeepLink(string url)
        {
            if (string.IsNullOrEmpty(url) || phase != Phase.Lobby) return;
            var m = System.Text.RegularExpressions.Regex.Match(url, @"join/(\d{4})");
            if (!m.Success) return;
            lobby.ShowStatus("بيدخل الأوضة من الدعوة...");
            isHost = false; peerPresent = false;
            EnsureNet();
            net.Send(MsgJoin.Of(m.Groups[1].Value));
        }

        void BeginCountdown()
        {
            BuildWorld(levelIdx);
            lobby.Hide();
            phase = Phase.Countdown;
            countdown = 6.5f;
            SetupHud();
            var chp = Story.Get(levelIdx);
            cards.ShowChapter(levelIdx, TrackData.Levels().Length, chp.place, chp.title, chp.story, chp.tip, Story.VehicleName(Story.VehicleFor(levelIdx)));
        }

        void SetupHud()
        {
            if (driverHUD != null) { driverHUD.Destroy(); driverHUD = null; }
            if (navHUD != null) { navHUD.Destroy(); navHUD = null; }
            if (pedalView == null) pedalView = new PedalView();
            if (myRole == "pedals") { driverHUD = new DriverHUD(canvas); driverHUD.SetStatus("استعداد..."); }
            else { navHUD = new NavigatorHUD(canvas); navHUD.SetStatus("استعداد..."); }
            UpdateCpHud();
        }

        // Checkpoint reached: players swap roles (pedals <-> wheel).
        void SwapRoles()
        {
            pzOn = false;
            if (autoRun) { arSwaps++; return; }
            NL("SwapRoles before=" + myRole + " cp=" + nextCheckpoint);
            myRole = myRole == "pedals" ? "wheel" : "pedals";
            remoteTh = 0; remoteBr = 0; remoteGear = 1;
            if (track != null) { track.Project(sim.pos, out float ps0, out _); lastS = ps0; lastZone = track.ZoneAt(ps0); }
            SetupHud();
            NL("SwapRoles after=" + myRole + " drvThrottle=" + (driverHUD != null ? driverHUD.Throttle : -1f) + " remoteTh=" + remoteTh);
            SetStatus(Story.SwapLine(nextCheckpoint));
            audio_.Beep();
            CancelInvoke(nameof(ClearStatus));
            Invoke(nameof(ClearStatus), 2.2f);
        }

        void HandleJson(string json)
        {
            var t = Proto.Type(json);
            if (t != "state" && t != "input") NL("rx " + t + " " + (t == "event" ? json : ""));
            switch (t)
            {
                case "room":
                    var room = JsonUtility.FromJson<MsgRoom>(json);
                    NL("ROOMCODE=" + room.code);
                    isHost = true; peerPresent = false;
                    lobby.ShowRoom(room.code, true);
                    lobby.ShowStatus("");
                    break;
                case "joined":
                    var jr = JsonUtility.FromJson<MsgRoom>(json);
                    isHost = false; peerPresent = true;
                    lobby.ShowRoom(jr.code, false);
                    lobby.ShowStatus("");
                    RefreshRoom();
                    break;
                case "peer_left":
                    if (phase == Phase.Lobby) { peerPresent = false; peerRole = null; RefreshRoom(); lobby.ShowStatus("صاحبك فصل"); break; }
                    PauseGame("صاحبك فصل... مستنيينه");
                    break;
                case "peer_back":
                    ResumeGame();
                    break;
                case "peer_gone":
                    BackToLobby("صاحبك مرجعش. اعملوا أوضة جديدة");
                    break;
                case "peer_joined":
                    peerPresent = true;
                    lobby.ShowStatus("");
                    if (myRole != null) net.Send(MsgRole.Of(myRole));
                    RefreshRoom();
                    if (netTest && myRole == null) PickRole("wheel");
                    break;
                case "error":
                    lobby.ShowStatus(JsonUtility.FromJson<MsgErr>(json).msg);
                    break;
                case "role":
                    peerRole = JsonUtility.FromJson<MsgRole>(json).role;
                    if (peerRole == myRole) { if (isHost) { net.Send(MsgRole.Of(myRole)); } else { myRole = null; } } // tie: host keeps it
                    RefreshRoom();
                    CheckStart();
                    break;
                case "input":
                    if (Master) { var m = JsonUtility.FromJson<MsgInput>(json); remoteTh = m.th; remoteBr = m.br; remoteGear = m.g; }
                    break;
                case "state":
                    lastRemote = JsonUtility.FromJson<MsgState>(json);
                    break;
                case "event":
                    HandleEvent(JsonUtility.FromJson<MsgEvent>(json).kind);
                    break;
            }
        }

        void HandleEvent(string kind)
        {
            if (kind.StartsWith("start:"))
            {
                levelIdx = int.Parse(kind.Split(':')[1]);
                BeginCountdown();
            }
            else if (kind == "crash" && !Master) { audio_.Crash(30); SetStatus(Story.CrashLine(crashN++)); }
            else if (kind.StartsWith("talk:") && !Master) { SetStatus(Story.TalkLine(int.Parse(kind.Substring(5)))); }
            else if (kind.StartsWith("pz:") && !Master) { if (driverHUD != null) driverHUD.ShowPuzzle(PzPick); SetStatus("لغز! اسمع صاحبك"); }
            else if (kind.StartsWith("pp:") && Master) { PzApply(int.Parse(kind.Substring(3))); }
            else if (kind.StartsWith("pr:") && !Master) { PzClose(kind == "pr:1"); }
            else if (kind.StartsWith("zone:") && !Master) { ZoneNote(int.Parse(kind.Substring(5))); }
            else if (kind == "swap" && !Master) { nextCheckpoint++; UpdateCpHud(); SwapRoles(); }
            else if (kind == "finish" && !Master) { phase = Phase.Finished; audio_.Win(); SetStatus("وصلنا!!"); ShowNext(); }
            else if (kind.StartsWith("restart")) { if (kind.Contains(":")) levelIdx = int.Parse(kind.Split(':')[1]); BeginCountdown(); }
        }

        float remoteTh, remoteBr; int remoteGear = 1; float nextNetLog;
        PedalView pedalView;

        float pfAcc, pfMax, pfT; int pfN;
        int perfOn = -1;
        void PerfTick()
        {
            if (perfOn < 0) perfOn = Resources.Load<TextAsset>("demo_focus") != null ? 1 : 0;
            if (perfOn == 0) return;
            float dt = Time.unscaledDeltaTime;
            pfAcc += dt; pfN++; if (dt > pfMax) pfMax = dt; pfT += dt;
            if (pfT >= 5f)
            {
                long tris = 0; int rends = 0;
                foreach (var mf in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)) { if (mf.sharedMesh != null && mf.GetComponent<Renderer>() != null && mf.GetComponent<Renderer>().enabled) { tris += (int)(mf.sharedMesh.GetIndexCount(0) / 3); rends++; } }
                Debug.Log("[BD-PERF] fps=" + (pfN / pfAcc).ToString("0.0") + " worst_ms=" + (pfMax * 1000f).ToString("0") + " tris=" + tris + " renderers=" + rends
                    + " totalMB=" + (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576) + " monoMB=" + (UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576));
                pfAcc = 0; pfN = 0; pfMax = 0; pfT = 0;
            }
        }

        void Update()
        {
            PerfTick();
            net?.Tick();
            if (netTest && Time.time > nextNetLog)
            {
                nextNetLog = Time.time + 1f;
                NL("status role=" + myRole + " phase=" + phase + " cp=" + nextCheckpoint + " speed=" + sim.speed.ToString("0.0") + " pedTh=" + (driverHUD != null ? driverHUD.Throttle : -1f) + " remoteTh=" + remoteTh + " hasDriverHUD=" + (driverHUD != null) + " hasNavHUD=" + (navHUD != null));
            }

            if (phase == Phase.Lobby && lobby != null)
            {
                return;
            }

            if (phase == Phase.Countdown)
            {
                countdown -= Time.deltaTime;
                int n = Mathf.CeilToInt(countdown);
                if (cards != null && cards.Visible && countdown < 3.3f) cards.Hide();
                SetStatus(countdown > 3.3f ? "" : (countdown > 0.2f ? n.ToString() : "يلا!!"));
                if (countdown <= 0) { phase = Phase.Racing; SetStatus(""); resumeToRacing = false; }
                return;
            }

            if (phase != Phase.Racing) return;

            raceTime += Time.deltaTime;
            invuln -= Time.deltaTime;
            if (track != null) track.UpdateMovers(raceTime);

            if (autoRun)
            {
                remoteGear = 1; remoteTh = sim.speed < 13f ? 1f : 0f; remoteBr = 0f;
                if (track.data.movers != null)
                {
                    track.Project(sim.pos, out float aps, out float _al);
                    foreach (var am in track.data.movers)
                    {
                        float ad = am.s * track.Length - aps;
                        if (am.kind >= 5 && ad > -2f && ad < 20f) { remoteTh = sim.speed < 7f ? 1f : 0f; remoteBr = sim.speed > 8f ? 0.6f : 0f; break; }
                    }
                }
                if (raceTime - arLastLog > 10f) { arLastLog = raceTime; track.Project(sim.pos, out float lps, out float llat); Debug.Log("[BD-RUN] prog ch=" + (levelIdx + 1) + " t=" + raceTime.ToString("0") + " s=" + lps.ToString("0") + "/" + track.Length.ToString("0") + " lat=" + llat.ToString("0.0") + " v=" + sim.speed.ToString("0.0") + " dmg=" + sim.damage); }
                if (raceTime > 150f && phase == Phase.Racing) { Debug.Log("[BD-RUN] ch=" + (levelIdx + 1) + " result=TIMEOUT dmg=" + sim.damage); finishTime = raceTime; phase = Phase.Finished; AutoNext_(); return; }
            }
            if (Master) MasterTick();
            else ClientTick();

            UpdateHudAndCamera();
        }

        Transform propRow; float[] propSize = new float[32]; float[] propMidY = new float[32];
        float mudNext; bool[] warned; int startIdxAR = 0; bool autoRun; int arSwaps; float arLastLog;
        float AutoSteer()
        {
            track.Project(sim.pos, out float ps, out float plat);
            float want = 0f;
            var obs = track.data.obstacles;
            float bestD = 999f;
            if (obs != null)
                for (int i = 0; i < obs.Length; i++)
                {
                    track.Project(new Vector3(obs[i].x, 0, obs[i].y), out float os, out float olat);
                    float ds = os - ps;
                    if (ds > 1f && ds < 24f && ds < bestD && Mathf.Abs(olat - plat) < 2.6f)
                    {
                        bestD = ds;
                        float hw = track.data.width * 0.5f - 1.2f;
                        float left = olat - 2.4f, right = olat + 2.4f;
                        bool leftOk = left > -hw, rightOk = right < hw;
                        if (leftOk && (!rightOk || Mathf.Abs(left - plat) < Mathf.Abs(right - plat))) want = left; else if (rightOk) want = right; else want = olat > 0 ? -hw : hw;
                    }
                }
            Vector3 atan; track.AtStation(ps + 8f, out atan); float dh = Mathf.DeltaAngle(sim.heading, Mathf.Atan2(atan.x, atan.z) * Mathf.Rad2Deg);
            return Mathf.Clamp(dh * 0.05f - (plat - want) * 0.1f, -1f, 1f);
        }

        void AutoNext_() { StartCoroutine(AutoNext()); }
        void AutoFinish()
        {
            Debug.Log("[BD-RUN] ch=" + (levelIdx + 1) + " result=FINISHED time=" + finishTime.ToString("0.0") + " dmg=" + sim.damage + " swaps=" + arSwaps + " cps=" + track.CheckpointCount);
            StartCoroutine(AutoNext());
        }
        System.Collections.IEnumerator AutoNext()
        {
            yield return new WaitForSeconds(1.5f);
            arSwaps = 0; arLastLog = 0;
            if (levelIdx + 1 >= TrackData.Levels().Length) { Debug.Log("[BD-RUN] ALL DONE"); yield break; }
            levelIdx++; BeginCountdown();
        }


        // ---- co-op puzzle: the wheel player (sees the road) reads a colour code, the pedals player taps it
        bool pzOn; int[] pzSeq = new int[3]; int pzIdx; float pzEnd, pzNext = 30f; int pzCount; float pzAuto;
        void StartPuzzle()
        {
            var r = new System.Random(levelIdx * 131 + pzCount * 17 + 5); pzCount++;
            for (int i = 0; i < 3; i++) pzSeq[i] = r.Next(0, 4);
            pzOn = true; pzIdx = 0; pzEnd = raceTime + 18f; pzAuto = raceTime + 5f;
            net.Send(MsgEvent.Of("pz:" + pzSeq[0] + pzSeq[1] + pzSeq[2]));
            if (navHUD != null) navHUD.ShowPuzzle(pzSeq, 0);
            if (driverHUD != null) driverHUD.ShowPuzzle(PzPick);
        }
        void PzPick(int c)
        {
            if (Master) PzApply(c); else net.Send(MsgEvent.Of("pp:" + c));
        }
        void PzApply(int c)
        {
            if (!pzOn) return;
            if (c == pzSeq[pzIdx]) { pzIdx++; if (navHUD != null) navHUD.ShowPuzzle(pzSeq, pzIdx); if (pzIdx >= 3) PzEnd(true); }
            else { pzIdx = 0; if (navHUD != null) navHUD.ShowPuzzle(pzSeq, 0); audio_.Crash(6f); }
        }
        void PzEnd(bool ok)
        {
            pzOn = false; pzNext = raceTime + 55f;
            net.Send(MsgEvent.Of("pr:" + (ok ? 1 : 0)));
            PzClose(ok);
            if (ok) { sim.speed = Mathf.Min(sim.speed + 6f, 30f); } else { sim.speed *= 0.5f; }
        }
        void PzClose(bool ok)
        {
            if (navHUD != null) navHUD.HidePuzzle();
            if (driverHUD != null) driverHUD.HidePuzzle();
            SetStatus(ok ? "برافو!! حليتوا اللغز" : "فشلتوا في اللغز!");
        }
        void PzTick()
        {
            if (!pzOn && raceTime > 30f && raceTime > pzNext && phase == Phase.Racing) StartPuzzle();
            if (pzOn)
            {
                if (autoRun && raceTime > pzAuto) { pzAuto = raceTime + 0.8f; PzApply(pzSeq[pzIdx]); }
                if (raceTime > pzEnd) PzEnd(false);
            }
        }

        void MasterTick()
        {
            float th = remoteGear == 1 ? remoteTh : (remoteGear == -1 ? -remoteTh * 0.7f : 0f), br = remoteBr, steer = navHUD != null ? navHUD.Steer : 0f;
            if (netTest) { track.Project(sim.pos, out float _s0, out float lat0); steer = Mathf.Clamp(-lat0 * 0.15f, -1, 1); invuln = 99f; }
            if (autoRun) steer = AutoSteer();
            car.gasInput = remoteTh; car.brakeInput = remoteBr;

            // road hazard zones
            track.Project(sim.pos, out float zs, out float zlat);
            int zi = track.ZoneAt(zs);
            sim.steerMul = 1f; sim.brakeMul = 1f; sim.vmaxBonus = 0f;
            if (zi >= 0 && Mathf.Abs(zlat) < track.data.width * 0.55f)
            {
                int zk = track.data.zones[zi].kind;
                if (zi != lastZone && zk != 3) { net.Send(MsgEvent.Of("zone:" + zk)); ZoneNote(zk); }
                if (zk == 0) { if (sim.speed > 8f) sim.speed = Mathf.MoveTowards(sim.speed, 8f, 12f * Time.deltaTime); }
                else if (zk == 1) { sim.steerMul = 0.45f; sim.brakeMul = 0.22f; }
                else if (zk == 2) { sim.vmaxBonus = 10f; sim.speed = Mathf.Min(sim.speed + 22f * Time.deltaTime, 36f); }
            }
            lastZone = zi;
            talkTimer += Time.deltaTime;
            if (talkTimer > 34f) { talkTimer = 0f; net.Send(MsgEvent.Of("talk:" + talkN)); SetStatus(Story.TalkLine(talkN)); talkN++; }
            for (int zj = 0; zj < (track.data.zones != null ? track.data.zones.Length : 0); zj++)
            {
                if (track.data.zones[zj].kind != 3) continue;
                float ls = track.ZoneStart(zj);
                if (lastS < ls && zs >= ls && Mathf.Abs(zlat) < track.data.width * 0.6f)
                {
                    if (Mathf.Abs(sim.speed) > 5f) { sim.Crash(8f); net.Send(MsgEvent.Of("zone:4")); ZoneNote(4); audio_.Crash(8f); }
                    else { net.Send(MsgEvent.Of("zone:5")); ZoneNote(5); }
                }
            }
            lastS = zs;
            PzTick();
            if (navHUD != null && raceTime > 22f && raceTime > mudNext) { mudNext = raceTime + 48f + (levelIdx * 7) % 17; navHUD.Mud(5.5f); net.Send(MsgEvent.Of("zone:10")); ZoneNote(10); }
            if (track.data.movers != null)
            {
                if (warned == null || warned.Length != track.data.movers.Length) warned = new bool[track.data.movers.Length];
                for (int wi = 0; wi < warned.Length; wi++)
                {
                    var wm = track.data.movers[wi];
                    if (wm.kind < 5 || warned[wi]) continue;
                    float wd = wm.s * track.Length - zs;
                    if (wd > 0f && wd < 36f) { warned[wi] = true; net.Send(MsgEvent.Of("zone:" + (wm.kind + 1))); ZoneNote(wm.kind + 1); }
                }
            }

            // input broadcast (pedals side sends; master just uses)
            bool wrecked = sim.Step(th, br, steer, Time.deltaTime);

            // off-road: heavy slowdown
            if (track.IsOffRoad(sim.pos) && Mathf.Abs(sim.speed) > 8f)
                sim.speed = Mathf.MoveTowards(sim.speed, 8f * Mathf.Sign(sim.speed), 20f * Time.deltaTime);

            // obstacles
            if (invuln <= 0)
            {
                int hit = track.HitObstacle(sim.pos);
                int mh = hit >= 0 ? -1 : track.HitMover(sim.pos, raceTime);
                if (hit >= 0 || mh >= 0)
                {
                    int ty = hit >= 0 ? track.ObstacleType(hit) : -1;
                    float hard = Mathf.Abs(sim.speed);
                    if (ty == Props.Pothole)
                    {
                        sim.speed *= 0.6f; sim.damage = Mathf.Min(99, sim.damage + 3);
                        invuln = 0.6f; audio_.Crash(hard * 0.5f); net.Send(MsgEvent.Of("crash")); SetStatus("حفرة!!");
                    }
                    else
                    {
                        sim.Crash(hard * (ty == Props.Cone ? 0.7f : 1.6f));
                        invuln = 1.2f;
                        audio_.Crash(hard);
                        net.Send(MsgEvent.Of("crash"));
                        SetStatus(mh >= 0 ? "ده كان قريب!!" : Story.CrashLine(crashN++));
                    }
                }
            }

            // checkpoints / finish
            track.Project(sim.pos, out float s, out _);
            if (nextCheckpoint < track.CheckpointCount)
            {
                float cs = track.CheckpointS(track.data.checkpointIdx[nextCheckpoint]);
                if (s >= cs)
                {
                    bool last = nextCheckpoint == track.CheckpointCount - 1;
                    nextCheckpoint++;
                    if (last)
                    {
                        phase = Phase.Finished;
                        finishTime = raceTime;
                        audio_.Win();
                        SetStatus("وصلنا!!");
                        net.Send(MsgEvent.Of("finish"));
                        ShowNext();
                    }
                    else
                    {
                        net.Send(MsgEvent.Of("swap"));
                        SwapRoles();
                    }
                    UpdateCpHud();
                }
            }

            car.Apply(sim.pos, sim.heading, steer, sim.speed, Time.deltaTime);

            stateTimer -= Time.deltaTime;
            if (stateTimer <= 0)
            {
                stateTimer = 1f / 15f;
                net.Send(new MsgState { t = "state", x = sim.pos.x, z = sim.pos.z, h = sim.heading, v = sim.speed, dmg = sim.damage, cp = nextCheckpoint, tm = raceTime });
            }
        }

        void ClientTick()
        {
            inputTimer -= Time.deltaTime;
            if (inputTimer <= 0 && net != null && net.Connected)
            {
                inputTimer = 1f / 20f;
                net.Send(MsgInput.Of(driverHUD != null ? driverHUD.Throttle : 0, driverHUD != null ? driverHUD.Brake : 0, driverHUD != null ? driverHUD.Gear : 1));
            }
            if (lastRemote != null && car != null)
            {
                var p = new Vector3(lastRemote.x, 0.1f, lastRemote.z);
                sim.pos = Vector3.Lerp(sim.pos, p, 0.5f);
                sim.heading = Mathf.LerpAngle(sim.heading, lastRemote.h, 0.5f);
                sim.speed = lastRemote.v;
                sim.damage = lastRemote.dmg;
                raceTime = lastRemote.tm;
                car.Apply(sim.pos, sim.heading, 0, sim.speed, Time.deltaTime);
            }
        }

        GameObject skyDome;
        void LateUpdate() { if (skyDome != null && cam != null) skyDome.transform.position = cam.transform.position; }

        bool camSnap = true;
        void UpdateHudAndCamera()
        {
            if (navHUD != null)
            {
                // chase camera
                Vector3 cfwd = Quaternion.Euler(0, sim.heading, 0) * Vector3.forward;
                bool tallCar = vehicleIdx >= 0 && vehicleIdx < CarVisual.Vehicles.Length && (CarVisual.Vehicles[vehicleIdx].name == "m_van" || CarVisual.Vehicles[vehicleIdx].name == "m_fire"); // box trucks hid the whole road: raise and pull back
                Vector3 back = sim.pos - cfwd * (tallCar ? 9.0f : 6.5f) + Vector3.up * (tallCar ? 5.2f : 2.8f); // gentler pitch: verticals stay upright (was leaning buildings)
                if (camSnap) { cam.transform.position = back; camSnap = false; } else cam.transform.position = Vector3.Lerp(cam.transform.position, back, 0.2f); // snap on first frame so the intro never starts inside the car
                cam.transform.LookAt(sim.pos + cfwd * (tallCar ? 9f : 3.5f) + Vector3.up * (tallCar ? 0.6f : 1.2f));
                navHUD.Tick();
                navHUD.SetSpeed(sim.speed);
                navHUD.SetDamage(sim.damage);
            }
            if (driverHUD != null)
            {
                if (pedalView != null)
                {
                    pedalView.Apply(driverHUD.Throttle, driverHUD.Brake, Time.deltaTime);
                    cam.transform.position = pedalView.camPos;
                    cam.transform.LookAt(pedalView.camLook);
                }
                car.gasInput = driverHUD.Throttle; car.brakeInput = driverHUD.Brake;
                driverHUD.SetSpeed(sim.speed);
                driverHUD.SetDamage(sim.damage);
            }
            audio_.SetSpeed(sim.speed, 27f);
        }

        void ShowNext()
        {
            if (autoRun) { AutoFinish(); return; }
            float tm = finishTime > 0 && Master ? finishTime : raceTime;
            int dmg = sim.damage;
            int stars = dmg <= 10 ? 3 : (dmg <= 35 ? 2 : 1);
            int total = TrackData.Levels().Length;
            bool last = levelIdx + 1 >= total;
            SetStatus("");
            System.Action next = null, retry = null;
            if (Master)
            {
                next = () => { levelIdx = last ? 0 : levelIdx + 1; net.Send(MsgEvent.Of("restart:" + levelIdx)); BeginCountdown(); };
                retry = () => { net.Send(MsgEvent.Of("restart:" + levelIdx)); BeginCountdown(); };
            }
            cards.ShowResult(levelIdx, total, stars, tm, dmg, Story.ResultLine(stars, levelIdx), last, next, retry);
        }

        void ZoneNote(int k)
        {
            string[] msg = { "رمل!! العربية هتتقل", "تلج!! الفرامل مش هتمسك", "تربو!! امسكوا نفسكم", "", "قف!! مفيش فرامل... قولتلكم قف", "قفتوا صح!! كمّلوا", "مطرقة!! استنوا لحد ما تعدي", "مروحة!! عدوا من بين الريش", "كسارة!! استنوا لحد ما تطلع", "عارضة بتلف!! عدوا لما تبقى مع الطريق", "طين نزل على الإزاز!! السواق: خمّن الطريق" };
            SetStatus(msg[k]);
            CancelInvoke(nameof(ClearStatus));
            Invoke(nameof(ClearStatus), 1.8f);
        }

        void ClearStatus() { SetStatus(""); }

        void SetStatus(string s)
        {
            if (driverHUD != null) driverHUD.SetStatus(s);
            if (navHUD != null) navHUD.SetStatus(s);
        }

        void UpdateCpHud()
        {
            if (driverHUD != null) driverHUD.SetCheckpoint(nextCheckpoint, track != null ? track.CheckpointCount : 0);
            if (navHUD != null) navHUD.SetCheckpoint(nextCheckpoint, track != null ? track.CheckpointCount : 0);
        }

        bool tourMode() { var f = Resources.Load<TextAsset>("demo_focus"); return f != null && f.text.Trim().StartsWith("tour"); }
        bool focusIsWorld() { var f = Resources.Load<TextAsset>("demo_focus"); return f != null && f.text.Trim() == "world"; }

        // ---- CI demo/screenshot mode: autopilot a few seconds, capture frames ----
        System.Collections.IEnumerator UiRun()
        {
            lobby.Show();
            while (Time.time < 26f) yield return null;
            lobby.OpenJoin(true);
            while (Time.time < 30f) yield return null;
            lobby.OpenJoin(false); isHost = true; lobby.ShowRoom("4821", true);
            while (Time.time < 34f) yield return null;
            lobby.SetRoom("wheel", null, true);
            while (Time.time < 36f) yield return null;
            lobby.SetRoom("wheel", "pedals", true);
            while (Time.time < 37f) yield return null;
            lobby.ShowRoom("4821", false); lobby.SetRoom("pedals", "wheel", true);
            while (Time.time < 38f) yield return null;
            lobby.OpenCredits(true);
            while (Time.time < 46f) yield return null;
            lobby.OpenCredits(false); lobby.Hide();
            var c3 = Story.Get(2);
            cards.ShowChapter(2, 12, c3.place, c3.title, c3.story, c3.tip);
            while (Time.time < 56f) yield return null;
            cards.ShowResult(2, 12, 2, 84.3f, 22, Story.ResultLine(2, 2), false, () => { }, () => { });
            while (Time.time < 66f) yield return null;
            cards.ShowResult(11, 12, 3, 120.5f, 4, Story.ResultLine(3, 11), true, () => { }, () => { });
            while (true) yield return null;
        }

        System.Collections.IEnumerator DemoRun()
        {
            Debug.Log("[BD-DEMO] start");
            { var uf = Resources.Load<TextAsset>("demo_focus"); if (uf != null && uf.text.Trim() == "ui") { yield return UiRun(); yield break; } }
            { var rf = Resources.Load<TextAsset>("demo_focus"); if (rf != null && rf.text.Trim().StartsWith("fullrun")) { autoRun = true; { var tx = rf.text.Trim().Substring(7).TrimEnd('q'); int st; if (int.TryParse(tx, out st)) startIdxAR = st; } Time.captureDeltaTime = 1f / 15f; yield return null; EnsureNet(); myRole = "wheel"; peerRole = "pedals"; levelIdx = startIdxAR; Debug.Log("[BD-RUN] start"); BeginCountdown(); yield break; } }
            { var nf = Resources.Load<TextAsset>("demo_focus"); if (nf != null && nf.text.Trim() == "nettest") { netTest = true; yield return null; EnsureNet(); NL("creating room"); net.Send(new MsgCreate()); yield break; } }
            Shader.SetGlobalFloat("_BDClipY", 1e9f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.35f, 0.5f, 0.75f);
            yield return null;
            Debug.Log("[BD-DEMO] frame2 ok, frameCount=" + Time.frameCount);
            yield return null;
            Debug.Log("[BD-DEMO] frame3 ok, frameCount=" + Time.frameCount);
            BuildWorld(0);
            lobby.Hide();
            myRole = "wheel";
            navHUD = new NavigatorHUD(canvas);
            Debug.Log("[BD-DEMO] world built");
            float t = 0; int shot = 0;
            float realStart = Time.realtimeSinceStartup;
            while (t < 14f)
            {
                if (Time.realtimeSinceStartup - realStart > 60f) { Debug.LogError("[BD-DEMO] frames not advancing, quitting"); Application.Quit(2); yield break; }
                float dt = Time.deltaTime; t += dt;
                if (Time.frameCount % 60 == 0) Debug.Log("[BD-DEMO] tick f=" + Time.frameCount + " t=" + t);
                track.Project(sim.pos, out float s, out float lat);
                float steer = Mathf.Clamp(-lat * 0.15f, -1, 1);
                float th = Mathf.Abs(sim.speed) < 12f ? 1f : 0.2f;
                sim.Step(th, 0, steer, dt);
                car.Apply(sim.pos, sim.heading, steer, sim.speed, dt);
                Vector3 cfwd = Quaternion.Euler(0, sim.heading, 0) * Vector3.forward;
                Vector3 back = sim.pos - cfwd * 9.5f + Vector3.up * 3.6f; // gentler pitch for captures too
                cam.transform.position = back;
                cam.transform.LookAt(sim.pos + cfwd * 4f + Vector3.up * 1.7f);
                navHUD.SetSpeed(sim.speed);
#if !UNITY_ANDROID
                if (t > 3 && shot == 0) { Debug.Log("[BD-DEMO] shot1"); ScreenCapture.CaptureScreenshot("/tmp/bd_shot1.png"); shot++; }
                if (t > 8 && shot == 1) { Debug.Log("[BD-DEMO] shot2"); ScreenCapture.CaptureScreenshot("/tmp/bd_shot2.png"); shot++; }
                if (t > 12.5f && shot == 2) { Debug.Log("[BD-DEMO] shot3"); ScreenCapture.CaptureScreenshot("/tmp/bd_shot3.png"); shot++; }
#else
                if (t > 3 && shot == 0) { Debug.Log("[BD-DEMO] shot1"); shot++; }
                if (t > 8 && shot == 1) { Debug.Log("[BD-DEMO] shot2"); shot++; }
                if (t > 12.5f && shot == 2) { Debug.Log("[BD-DEMO] shot3"); shot++; }
#endif
                yield return null;
            }
            yield return new WaitForSeconds(0.5f);
#if !UNITY_ANDROID
            Application.Quit();
#endif
            // keep driving and cycle chapters so screenshots show every environment
            int ch = 1;
            float chTimer = 0;
            while (true)
            {
                chTimer += Time.deltaTime;
                if (chTimer > (focusIsWorld() ? 11f : 20f) && ch < TrackData.Levels().Length && !tourMode())
                {
                    Debug.Log("[BD-DEMO] chapter " + ch);
                    BuildWorld(ch);
                    ch++; chTimer = 0;
                }
                track.Project(sim.pos, out float s2, out float lat2);
                float steer2 = Mathf.Clamp(-lat2 * 0.15f, -1, 1);
                float tt = Time.time;
                vehTimer += Time.deltaTime;
                var fa = Resources.Load<TextAsset>("demo_focus");
                string focus = fa != null ? fa.text.Trim() : "";
                int target = -1;
                if (focus.StartsWith("veh")) int.TryParse(focus.Substring(3), out target);
                else if (focus.StartsWith("cab")) int.TryParse(focus.Substring(3), out target);
                else if (focus.StartsWith("open")) int.TryParse(focus.Substring(4), out target);
                else if (focus.StartsWith("grip")) int.TryParse(focus.Substring(4), out target);
                else if (focus.StartsWith("char") || focus.StartsWith("studio")) target = 0;
                if (target >= 0 && target != vehicleIdx) vehTimer = 99f;
                if (vehTimer > 3f)
                {
                    vehTimer = 0; vehicleIdx = target >= 0 ? target : (vehicleIdx + 1) % CarVisual.Vehicles.Length;
                    Object.Destroy(car.root);
                    car = new CarVisual(bodyMat, darkMat, vehicleIdx);
                    Debug.Log("[BD-DEMO] vehicle " + CarVisual.Vehicles[vehicleIdx].name);
                }
                if (navHUD != null) { navHUD.SetSpeed(sim.speed); navHUD.Tick(); }
                float showSteer = Mathf.Clamp(steer2 + Mathf.Sin(tt * 1.2f) * 0.5f, -1, 1);
                float gasIn = Mathf.Sin(tt * 0.8f) > -0.3f ? 1f : 0f;
                float brakeIn = Mathf.Sin(tt * 0.8f) > 0.6f ? 1f : 0f;
                car.gasInput = gasIn; car.brakeInput = brakeIn;
                sim.Step(0.7f, 0, steer2, Time.deltaTime);
                car.Apply(sim.pos, sim.heading, showSteer, sim.speed, Time.deltaTime);
                Quaternion hq = Quaternion.Euler(0, sim.heading, 0);
                int camMode = ((int)(tt / 5f)) % 4;
                bool pedalPhase = (camMode == 3 && focus == "") || focus == "pedal";
                if (pedalPhase && driverHUD == null)
                {
                    if (navHUD != null) { navHUD.Destroy(); navHUD = null; }
                    if (pedalView == null) pedalView = new PedalView();
                    driverHUD = new DriverHUD(canvas);
                }
                else if (!pedalPhase && driverHUD != null)
                {
                    driverHUD.Destroy(); driverHUD = null;
                    navHUD = new NavigatorHUD(canvas);
                }
                if (focus != "" && navHUD != null) { navHUD.Destroy(); navHUD = null; }
                if (driverHUD != null)
                {
                    if (focus == "pedal") { int dg = ((int)(tt / 4f)) % 3 - 1; if (driverHUD.Gear != dg) driverHUD.SetGear(dg); }
                    pedalView.Apply(gasIn, brakeIn, Time.deltaTime);
                    cam.transform.position = pedalView.camPos;
                    cam.transform.LookAt(pedalView.camLook);
                    driverHUD.SetSpeed(sim.speed);
                }
                else if (focus.StartsWith("grip") && car.SteerT != null)
                {
                    Vector3 W = car.SteerT.position;
                    Vector3[] gof = { new Vector3(0, 0.1f, -0.7f), new Vector3(-0.75f, 0.12f, -0.15f), new Vector3(0, 0.75f, -0.35f), new Vector3(0.75f, 0.12f, -0.15f), new Vector3(-0.3f, 0.35f, -0.55f) };
                    int gi = ((int)(tt / 3f)) % gof.Length;
                    cam.transform.position = W + hq * gof[gi];
                    cam.transform.LookAt(W);
                    cam.fieldOfView = 40f;
                    cam.nearClipPlane = 0.05f;
                }
                else if (focus.StartsWith("zoo"))
                {
                    Vector3 zt; Vector3 zb = track.AtStation(30f, out zt);
                    Vector3 zr = new Vector3(zt.z, 0, -zt.x);
                    if (zoo == null)
                    {
                        zoo = new GameObject[5];
                        for (int zi = 0; zi < 5; zi++)
                        {
                            zoo[zi] = Props.MakeAnimal(zi);
                            zoo[zi].transform.position = zb + zr * (zi * 14f - 28f);
                            zoo[zi].transform.rotation = Quaternion.LookRotation(zr, Vector3.up);
                        }
                    }
                    int zk = ((int)(tt / 3f)) % 10; int za = zk % 5; bool front = zk >= 5; { int zf; if (focus.Length > 3 && int.TryParse(focus.Substring(3), out zf)) { za = zf; front = false; } }
                    Vector3 zp = zb + zr * (za * 14f - 28f);
                    cam.transform.position = zp + (front ? zr * 5f + Vector3.up * 1.6f : zt * 5f + Vector3.up * 1.6f);
                    cam.transform.LookAt(zp + Vector3.up * ((za == 0 || za == 4) ? 1.5f : 0.9f));
                    cam.fieldOfView = 50f;
                }
                else if (focus == "stopsign")
                {
                    if (levelIdx != 1) { BuildWorld(1); }
                    if (propRow == null)
                    {
                        propRow = new GameObject("SignRow").transform;
                        for (int q = 0; q < 2; q++)
                        {
                            var sg = Props.MakeModelFolder("Props/", "stopsign");
                            if (sg != null) { sg.transform.SetParent(propRow, false); sg.transform.position = new Vector3(2000f + (q == 0 ? -3f : 3f), 0f, 2000f); sg.transform.rotation = Quaternion.Euler(0, q == 0 ? 0f : 180f, 0); sg.transform.localScale = Vector3.one * 0.011f; }
                        }
                        var gp = GameObject.CreatePrimitive(PrimitiveType.Plane); gp.transform.position = new Vector3(2000f, -0.02f, 2000f); gp.transform.localScale = new Vector3(4, 1, 4);
                        var gm = new Material(Shader.Find("BlindDriver/FlatLit")); gm.color = new Color(0.5f, 0.5f, 0.5f); gp.GetComponent<Renderer>().sharedMaterial = gm;
                    }
                    cam.transform.position = new Vector3(2000f, 1.8f, 1994f);
                    cam.transform.LookAt(new Vector3(2000f, 1.8f, 2000f)); cam.fieldOfView = 50f;
                }
                else if (focus == "props")
                {
                    if (levelIdx != 1) { BuildWorld(1); }
                    string[] pn = { "concrete_road_barrier", "old_tyre", "namaqualand_boulder_03", "namaqualand_boulder_05", "sand_rocks_small_01", "quiver_tree_01", "quiver_tree_02", "palmA", "cactus1", "namaqualand_boulder_05", "wooden_crate_01", "barrel_03", "metal_jerrycan", "wild_rooibos_bush", "dead_quiver_trunk", "namaqualand_boulder_03" };
                    if (propRow == null)
                    {
                        propRow = new GameObject("PropRow").transform;
                        for (int q = 0; q < pn.Length; q++)
                        {
                            var holder = new GameObject(pn[q]); holder.transform.SetParent(propRow, false);
                            holder.transform.position = new Vector3(2000f + q * 12f, 0, 2000f);
                            foreach (var pt in Props.PropParts(pn[q])) { var g2 = new GameObject("p"); g2.transform.SetParent(holder.transform, false); g2.AddComponent<MeshFilter>().sharedMesh = pt.mesh; g2.AddComponent<MeshRenderer>().sharedMaterial = pt.mat; }
                            var bb = new Bounds(); bool fb = true; foreach (var mf in holder.GetComponentsInChildren<MeshFilter>()) { if (fb) { bb = mf.sharedMesh.bounds; fb = false; } else bb.Encapsulate(mf.sharedMesh.bounds); }
                            holder.transform.position += new Vector3(0, -bb.min.y, 0);
                            propSize[q] = Mathf.Max(bb.size.x, bb.size.y, bb.size.z); propMidY[q] = bb.size.y * 0.5f;
                        }
                        var gp = GameObject.CreatePrimitive(PrimitiveType.Plane); gp.transform.position = new Vector3(2000f + 90f, -0.02f, 2000f); gp.transform.localScale = new Vector3(40, 1, 6);
                        var gm = new Material(Shader.Find("BlindDriver/FlatLit")); gm.mainTexture = Resources.Load<Texture2D>("Tex/Ground054"); gm.mainTextureScale = new Vector2(60, 9); gm.color = new Color(2.5f, 2.15f, 1.75f); gp.GetComponent<Renderer>().sharedMaterial = gm;
                    }
                    int pi2 = ((int)(Time.time / 3f)) % pn.Length;
                    Vector3 pc = new Vector3(2000f + pi2 * 12f, propMidY[pi2], 2000f);
                    float ang = Time.time * 0.5f; float dist2 = Mathf.Max(1.2f, propSize[pi2] * 1.7f);
                    cam.transform.position = pc + new Vector3(Mathf.Sin(ang), 0.25f, -Mathf.Cos(ang)) * dist2;
                    cam.transform.LookAt(pc); cam.fieldOfView = 45f;
                }
                else if (focus.StartsWith("tour"))
                {
                    int tn = 0; int.TryParse(focus.Substring(4), out tn);
                    if (levelIdx != tn) { BuildWorld(tn); }
                    float tt2 = Time.time;
                    track.UpdateMovers(tt2);
                    var mvs = track.data.movers; int nm = mvs != null ? mvs.Length : 0;
                    int no = Mathf.Min(track.data.obstacles.Length, 6);
                    int nz = track.data.zones != null ? track.data.zones.Length : 0;
                    int idxs = ((int)(tt2 / 2.5f)) % (nm + no + nz);
                    Vector3 tp, ttan;
                    if (idxs < nm) { tp = track.MoverPos(idxs, tt2, out float yw, out bool sol); track.AtStation(mvs[idxs].s * track.Length, out ttan); }
                    else if (idxs >= nm + no) { int zq = idxs - nm - no; tp = track.AtStation(track.ZoneStart(zq) + track.data.zones[zq].len * 0.5f, out ttan); }
                    else { var o = track.data.obstacles[(idxs - nm) * Mathf.Max(1, track.data.obstacles.Length / 6) % track.data.obstacles.Length]; tp = new Vector3(o.x, 0, o.y); track.AtStation(0, out ttan); track.Project(tp, out float ss, out float ll); track.AtStation(ss, out ttan); }
                    Vector3 rr = new Vector3(ttan.z, 0, -ttan.x);
                    cam.transform.position = tp - ttan * 9f + rr * 3.5f + Vector3.up * 2.6f;
                    cam.transform.LookAt(tp + Vector3.up * 0.8f);
                    cam.fieldOfView = 50f;
                }
                else if (focus.StartsWith("fork"))
                {
                    int fn = 0; int.TryParse(focus.Substring(4), out fn);
                    if (levelIdx != fn) { BuildWorld(fn); }
                    track.UpdateMovers(Time.time);
                    if (track.ForkCount > 0)
                    {
                        int fq = ((int)(Time.time / 6f)) % track.ForkCount; int fm = ((int)(Time.time / 3f)) % 2;
                        float fs = fm == 0 ? track.ForkStartS(fq) : (track.ForkStartS(fq) + track.ForkEndS(fq)) * 0.5f;
                        Vector3 fp = track.AtStation(fs, out Vector3 ft);
                        Vector3 fr = new Vector3(ft.z, 0, -ft.x);
                        cam.transform.position = fp - ft * 12f + Vector3.up * 14f;
                        cam.transform.LookAt(fp + ft * 14f);
                        cam.fieldOfView = 65f;
                    }
                }
                else if (focus.StartsWith("open"))
                {
                    Shader.SetGlobalFloat("_BDClipY", car.ClipWorldY());
                    Vector3 M = (car.FigT(true).position + car.FigT(false).position) * 0.5f + new Vector3(0, 0.15f, 0);
                    Vector3[] oof = { new Vector3(-3.0f, 0.2f, 0f), new Vector3(3.0f, 0.2f, 0f), new Vector3(0, 0.5f, 3.2f), new Vector3(0, 3.6f, 0.2f), new Vector3(0, 0.9f, -3.0f), new Vector3(-2.2f, 1.6f, -1.8f) };
                    int oi = ((int)(tt / 3f)) % (oof.Length + 3);
                    if (oi < oof.Length) { cam.transform.position = M + hq * oof[oi]; cam.transform.LookAt(M); cam.fieldOfView = 36f; }
                    else if (car.SteerT != null)
                    {
                        Vector3 W2 = car.SteerT.position;
                        Vector3[] gg = { new Vector3(0, 0.8f, -0.5f), new Vector3(-0.8f, 0.3f, -0.2f), new Vector3(0.7f, 0.4f, -0.5f) };
                        cam.transform.position = W2 + hq * gg[oi - oof.Length]; cam.transform.LookAt(W2); cam.fieldOfView = 40f; cam.nearClipPlane = 0.05f;
                    }
                }
                else if (focus.StartsWith("cab"))
                {
                    Vector3 M = (car.FigT(true).position + car.FigT(false).position) * 0.5f + new Vector3(0, 0.3f, 0);
                    Vector3[] cof = { new Vector3(0, 0.9f, 2.6f), new Vector3(-2.4f, 0.5f, 0.3f), new Vector3(2.0f, 1.3f, 2.2f), new Vector3(0, 3.0f, 0.4f), new Vector3(2.4f, 0.5f, 0.3f) };
                    int ci = ((int)(tt / 4f)) % cof.Length;
                    cam.transform.position = M + hq * cof[ci];
                    cam.transform.LookAt(M);
                    cam.fieldOfView = 42f;
                }
                else if (focus.StartsWith("studio"))
                {
                    bool left = focus != "studioR";
                    int wantStyle = 3;
                    if (wantStyle != CarVisual.FigStyle) { CarVisual.FigStyle = wantStyle; vehTimer = 99f; Object.Destroy(car.root); car = new CarVisual(bodyMat, darkMat, vehicleIdx); vehTimer = 0; }
                    if (!car.studio) car.StudioOnly(left);
                    Vector3 P = car.FigT(left).position; float fsc = car.FigT(left).lossyScale.y;
                    int st = ((int)(tt / 3f)) % 7;
                    Vector3[] offs = { new Vector3(0, 0.55f, 3.2f), new Vector3(0, 0.55f, -3.2f), new Vector3(-3.2f, 0.55f, 0), new Vector3(3.2f, 0.55f, 0), new Vector3(0.05f, 3.6f, 0.5f), new Vector3(2.3f, 0.8f, 2.3f), new Vector3(0, 0.95f, 1.2f) };
                    Vector3 lookAt = st == 6 ? new Vector3(0, 0.92f, 0) : new Vector3(0, 0.32f, 0);
                    cam.transform.position = P + hq * (offs[st] * fsc);
                    cam.transform.LookAt(P + hq * (lookAt * fsc));
                    if (studioBack == null)
                    {
                        studioBack = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        Object.Destroy(studioBack.GetComponent<Collider>());
                        var bm = new Material(Shader.Find("BlindDriver/FlatLit")); bm.color = new Color(0.8f, 0.82f, 0.86f);
                        studioBack.GetComponent<Renderer>().sharedMaterial = bm;
                        studioBack.transform.localScale = new Vector3(40, 40, 1);
                    }
                    cam.fieldOfView = 35f;
                    if (studioFloor == null)
                    {
                        studioFloor = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        Object.Destroy(studioFloor.GetComponent<Collider>());
                        var fm = new Material(Shader.Find("BlindDriver/FlatLit")); fm.color = new Color(0.62f, 0.64f, 0.68f);
                        studioFloor.GetComponent<Renderer>().sharedMaterial = fm;
                        studioFloor.transform.localScale = new Vector3(40, 40, 1);
                        studioFloor.transform.rotation = Quaternion.Euler(90, 0, 0);
                    }
                    studioFloor.transform.position = P + new Vector3(0, -0.45f * fsc, 0);
                    Vector3 dirb = (P - cam.transform.position).normalized;
                    studioBack.transform.position = P + dirb * 4.5f * fsc;
                    studioBack.transform.rotation = Quaternion.LookRotation(dirb);
                }
                else if (focus.StartsWith("char"))
                {
                    float m = focus == "charR" ? 1f : -1f; // which seat
                    int cshot = ((int)(tt / 4f)) % 4;
                    Vector3 cp, lk;
                    if (cshot == 0) { cp = new Vector3(m * 0.62f, 1.78f, 1.7f); lk = new Vector3(m * 0.62f, 1.62f, -0.26f); }
                    else if (cshot == 1) { cp = new Vector3(m * 2.3f, 1.9f, 0.9f); lk = new Vector3(m * 0.62f, 1.4f, -0.2f); }
                    else if (cshot == 2) { cp = new Vector3(m * 1.2f, 2.0f, -1.9f); lk = new Vector3(m * 0.62f, 1.2f, 0.3f); }
                    else { cp = new Vector3(0f, 1.9f, 2.4f); lk = new Vector3(0f, 1.4f, -0.2f); }
                    cam.transform.position = sim.pos + hq * cp;
                    cam.transform.LookAt(sim.pos + hq * lk);
                }
                else if (camMode == 0)
                {
                    cam.transform.position = sim.pos - hq * Vector3.forward * 9f + Vector3.up * 5f;
                    cam.transform.LookAt(sim.pos + Vector3.up * 1.5f);
                }
                else if (camMode == 1)
                {
                    cam.transform.position = sim.pos + hq * new Vector3(0.5f, 2.3f, -2.3f);
                    cam.transform.LookAt(sim.pos + hq * new Vector3(0f, 0.9f, 0.3f));
                }
                else
                {
                    cam.transform.position = sim.pos + hq * new Vector3(3.6f, 1.7f, 4.6f);
                    cam.transform.LookAt(sim.pos + hq * new Vector3(0f, 0.9f, 0f));
                }
                yield return null;
            }
        }
    }
}
