# HANDOFF (written Nov 30 2026 ~2:10pm EET)

## Who and what
Seif Kamel (Egypt, writes Egyptian Arabic, no PC). 2-player co-op Android driving game in Unity 6 (6000.0.62f1). Player A "wheel" steers and sees the road; player B "pedals" has only gas/brake/gear. They talk on a WhatsApp call. Repo: https://github.com/noorapp10000-web/blind-driver-coop (main). Relay (Node, Railway): wss://relay-production-4900ba11.up.railway.app, code in server/relay.js.
Reports go to the parent agent (agent-01M87WJ0P4W6969B69NJ42D6SX), who writes to Seif in Egyptian Arabic. Give %, exact clock times, honest flaws, one screenshot per message (character/car shots clean, no UI; UI-fix shots show UI). Describe only what pixels show; the parent checks images against text. Never send an APK before seeing it run on Android (emulator). Missed promised times upset Seif: conservative ETAs.
Deadline now: FINAL complete version by 1:15pm Tue Dec 1 2026 (EET). Seif wants: top quality everything, real varied hard obstacles (timed hazards: giant fan, hammer, crushers, ramps, rotating bars), branching roads (two paths, pair chooses), co-op puzzles, fewer longer checkpoints (role swap at checkpoints is his favorite mechanic), denser fantasy world, funny talk moments, polished UI, story arc (wedding cake delivered across 12 places). Roblox research ideas (Rally Together, Rally Panic, Kart Duo, We Drive, Chained Cars): windshield mud, door flying open, navigator screen disturbed, troll buttons, No-brakes/low-gravity/ghost modes, chained/tow chapter.

## Build and test (GitHub Actions; no PC)
- Token: vault file /home/sandbox/.vault/github-token-github-com-8ec375/password (never print/send). Sketchfab token: .../sketchfab-api-token-8b1d5d/password.
- Phone APK: workflow "Build APK" (build.yml) runs on every push to main; artifact `BlindDriver-apk` (arm64, ~32 MB). Seif installs that.
- Emulator tests use an x86_64 build (BuildScript.BuildAndroidX86, defines BD_DEMO_AUTOSTART) in workflows emutest.yml (workflow id 434792522), runtest.yml (full 12-chapter autopilot, ~50 min), nettest.yml (room start/swap/rejoin with ci/bot.py, ~15 min).
- Focus is selected by file Assets/Resources/demo_focus.txt on a branch d_<focus>. ci/disp.sh "msg" focus1 focus2 ... commits+pushes main, makes branches, dispatches emulator test. For the net test the branch d_nettest MUST contain demo_focus.txt = "nettest" (a bare branch from main runs the wrong demo!). Full run: demo_focus "fullrun" on branch d_fullrun, workflow runtest.yml.
- ci/dl4.sh outname runid downloads the artifact to /downloads/outname and builds mont.png (numbered 4x4 montage). View with `tools read`. Run list: GET /repos/.../actions/runs.
- Random il2cpp segfault build failures: just re-dispatch. A compile error costs a ~15 min cycle: re-read edits.
- Emulator is software-rendered (~8 fps); report triangles/renderers/memory and say phone fps not measured.

## Code map
Assets/Scripts: Game/GameManager.cs (state machine, lobby handlers, demo/test coroutines DemoRun/UiRun), Game/CarVisual.cs (cars, Sketchfab model loader from Resources/Cars/<name>/model.bytes, characters, cockpit), Game/Props.cs, Track/world generation, UI/LobbyUI.cs (menu, in-game join numpad, shared room screen with role cards, host-only Start), UI/UIFactory.cs, UI/CardUI.cs, UI/NavigatorHUD.cs, Net/RelayClient.cs, Util/ArabicShaper.cs (needs a font with FE70-FEFC presentation forms; now IBM Plex Sans Arabic Bold in Resources/Fonts). Shader BlindDriver/FlatLit (Resources/Shaders).
Chapters 1-3 hand-built (scaled 1.7x), 4-12 generated.

## Verified so far (emulator)
Full autopilot run of all 12 chapters FINISHED (run 46401613609): times 38 to 81 s per chapter. Perf: max 287k tris, 523 renderers, game mem 74 MB, PSS ~202 MB. Net test passed at 11:20 (before the room-flow redesign; must be re-run, see below).

## Known issues / status at handoff
1. INVISIBLE CARS on Seif's real phone (his photo: characters float, only car shadow). Root cause found: shader global _BDClipY was only set in demo paths, unset in normal play so model-car materials (_ClipOn=1) discarded everything above y=0. Fix committed (GameManager.Start sets it to 1e9; shader ignores it when <=0.01). NEEDS verification: emulator tests that use the normal start path and show the car from the player view; then confirm with Seif's phone. Planned extra: solid fallback body that cannot vanish.
2. New UI (font, join numpad, shared room, bigger text) was built 1:34pm; UI emulator run passed visually (join pad, room, credits, cards). Room-flow net test must be re-run with demo_focus=nettest (the 1:55pm runs used the wrong branch). Expected: host app creates room, bot joins, both pick roles, host presses Start (in test it auto starts under netTest flag).
3. Wheel not visible in cop car; talk prompt overlaps checkpoint post briefly; demo camera enters trucks (demo only); phone fps not measured; audio only verified to run.
4. Kenney files were in git history early; history rewrite not done (low priority; Seif accepts license risk).

## Assets and licenses (credits in-game LobbyUI credits panel and CREDITS.md)
Sketchfab CC-BY 4.0: characters (Modular Humanoid Male by joaobaltieri; Human Fall Flat Player 1 by YourBoy), cars (Canyon '75, Lightbody '85, Fairheaven '80, LCT 3000 '95 by Daniel Zhabotinsky; Miata by Lexyc16; Ural 4320 by Ford mondeo; Chevrolet C10 by ROH3D), animals (camel kdev66, cow Josue Boisvert, sheep creosine, goat sambasivarao, horse abhayexe). Textures ambientCG CC0. Font IBM Plex Sans Arabic OFL. Kenney dropped. Seif accepts license risk; Sketchfab and CC0 packs approved.

## Plan (clock times EET, Nov 30 to Dec 1)
- ~3:00pm APK 1 (font, room flow, cars fix verified by pixels) to Seif via parent.
- 3:00-7:30pm timed obstacle system + longer chapters with fewer checkpoints; APK 2 ~8pm.
- 8pm-midnight branching roads + co-op puzzles; tested ~12:30am.
- 12:30-6am denser fantasy world, UI polish, funny lines, extra modes if time.
- 6-10am full 12-chapter run + perf; 10-12:30 final fixes; 12:45pm hand final APK to the parent (deadline 1:15pm). Priority if short: cars+UI, timed obstacles, branching, puzzles, extras.
Final report must include perf test (triangles, renderers, memory; caveat emulator fps) and full run result; credits in game and CREDITS.md.
Recurring: hourly short report to the parent (wake schedule wakeschedule-01M8MQQP5GENE19N4W3NJANVDP belongs to the old agent; the replacement should make its own).

## Update 2:40pm Nov 30
- main = APK 1 (commit 972ad1c, run 46417882358). Emulator-verified, phone not.
- batchA branch (not merged): hazards (hammer/fan/crusher/spin), longer chapters, fewer checkpoints, mud event, closer cam, AND forks (TrackData.Fork, Track alts, AtStationL, AddLaneObstacles, BuildAltRoads, BuildForkSigns). Fork compiled (d_tour4 run 46418562766 fatal=0) but NOT visually verified: need a dedicated view of a fork start (chapters >=3).
- Next: verify fork/hazard close-ups, solid fallback car body, ramps, puzzles, denser world; desert quality-bar chapter by Tue Dec 1 11:00am; final Sat Dec 5 1:15pm.
- Dispatch: /tmp/dispA.sh "msg" focus (batchA), dl4.sh outname runid.

## Update 3:25pm Nov 30 (final from first agent)
- APK 1 released: https://github.com/noorapp10000-web/blind-driver-coop/releases/download/v0.2.0/BlindDriver-v0.2.0.apk (commit 972ad1c, main). Waiting for Seif's real-phone result on car visibility.
- No CI runs in flight. Last done: d_tour6 46425132234 (ch7 city, fatal=0, /downloads/tour6A), d_tour4 46418562766 (ch4), d_ui 46417884488.
- Verified in pixels on batchA: hazards render; fork SIGNS (blue/orange arrows) render in ch7.
- UNVERIFIED: the road visibly splitting into two lanes; lane hazards (fan/spin bar on alt lane, hammer/crusher on main); hazard collisions; mud event; closer cam; forks' effect on checkpoints/autopilot (autopilot follows main lane only: check full run still passes).
- Next: add a fork-top-down demo camera focus (e.g. in GameManager demo section) to see a fork start; close-ups of each hazard; fullrun on batchA to check forks don't break progress; solid fallback car body; ramps/puzzles; desert quality-bar chapter by Tue Dec 1 11:00am; final Sat Dec 5 1:15pm.
- Hourly wake wakeschedule-01M8MQQP5GENE19N4W3NJANVDP belongs to old agent; parent decides.
