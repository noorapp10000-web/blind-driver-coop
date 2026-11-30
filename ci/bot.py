import asyncio, json, sys, time
import websockets
URL = "wss://relay-production-4900ba11.up.railway.app"
code = sys.argv[1]
T0 = time.time()
def log(*a): print("%6.1f" % (time.time() - T0), *a, flush=True)

async def main():
    ws = await websockets.connect(URL)
    await ws.send(json.dumps({"t": "join", "code": code}))
    sid = None
    role = None
    last = {"x": 0, "z": 0, "h": 0, "v": 0, "cp": 0, "tm": 0, "dmg": 0}
    started = False
    swapped_at = None
    inputs_after = []
    state_rx = 0
    t_role_send = None
    phase = "A"
    rejoined = False
    inputs_after_rejoin = 0
    disc_done = False
    held_th_sent_after_swap = 0
    tm = 0.0
    last_send = 0
    last_state = 0
    t_start = time.time()

    async def rx():
        nonlocal sid, role, started, swapped_at, state_rx, last, rejoined, inputs_after_rejoin, tm
        while True:
            try:
                raw = await ws.recv()
            except Exception as e:
                log("rx closed", repr(e)[:60]); return
            m = json.loads(raw)
            t = m.get("t")
            if t == "joined": sid = m["sid"]; log("joined sid ok")
            elif t == "state":
                state_rx += 1
                last = m
                tm = max(tm, m.get("tm", 0))
            elif t == "input":
                if swapped_at is not None:
                    if len(inputs_after) < 400: inputs_after.append((round(time.time() - swapped_at, 2), m["th"], m["br"]))
                    if rejoined: inputs_after_rejoin += 1
            elif t == "event":
                log("event", m.get("kind"))
                k = m.get("kind", "")
                if k.startswith("start:"): started = True
                if k == "swap" and swapped_at is None:
                    swapped_at = time.time(); role = "wheel"; log("SWAP received, bot is now wheel (master)")
            elif t == "rejoined": rejoined = True; log("rejoined ok")
            else: log("rx", t, json.dumps(m)[:100])

    rtask = asyncio.create_task(rx())
    await asyncio.sleep(6)
    log("A: after 6s with no role picked, race started =", started, "(expect False)")
    await ws.send(json.dumps({"t": "role", "role": "pedals"})); role = "pedals"
    log("bot picked pedals")
    await asyncio.sleep(2)
    log("B: race started after both picked =", started, "(expect True)")
    while time.time() - t_start < 230:
        now = time.time()
        try:
            if role == "pedals" and now - last_send > 0.05:
                last_send = now
                await ws.send(json.dumps({"t": "input", "th": 1.0, "br": 0.0, "g": 1}))
            if role == "wheel" and now - last_state > 1 / 15 and not (disc_done and not rejoined):
                last_state = now; tm += 1 / 15
                await ws.send(json.dumps({"t": "state", "x": last["x"], "z": last["z"], "h": last["h"], "v": last["v"], "dmg": 0, "cp": last["cp"] + 1, "tm": tm}))
        except Exception as e:
            log("send err", repr(e)[:60])
        if swapped_at and not disc_done and now - swapped_at > 12:
            disc_done = True
            first = inputs_after[:10]
            log("C: first inputs from app after swap (age,th,br):", first)
            log("C: max throttle seen from app in first 10s after swap:", max([i[1] for i in inputs_after if i[0] < 10] or [0]), "(expect 0)")
            log("D: dropping connection now (abrupt)")
            await ws.close()
            await asyncio.sleep(7)
            ws = await websockets.connect(URL)
            rtask.cancel()
            rtask = asyncio.create_task(rx())
            await ws.send(json.dumps({"t": "rejoin", "code": code, "sid": sid}))
            await asyncio.sleep(1)
            log("D: rejoin ok =", rejoined)
        if rejoined and now - swapped_at > 40:
            break
        await asyncio.sleep(0.02)
    log("E: inputs received from app after rejoin:", inputs_after_rejoin, "(expect >0 once game resumes)")
    log("E: swap happened:", swapped_at is not None)
    log("DONE")

asyncio.run(main())
