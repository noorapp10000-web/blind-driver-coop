using System;
using System.Text;
using NativeWebSocket;
using UnityEngine;

namespace BlindDriver.Net
{
    // One WebSocket to the room relay. Connect, create/join, send/receive JSON.
    public class RelayClient
    {
        public string RoomCode { get; private set; }
        public bool Connected { get; private set; }
        public string Sid { get; private set; }
        public bool Reconnecting { get; private set; }
        public event Action OnDropped;      // connection lost, will retry
        public event Action OnRestored;     // socket back and rejoined
        public event Action OnRejoinFailed; // slot expired

        float lastRx, nextPing, nextRetry;
        bool userClosed;

        public event Action OnOpen;
        public event Action<string> OnJson;          // every inbound JSON message
        public event Action<string> OnErrorEvt;
        public event Action OnClosed;

        readonly string url;
        WebSocket ws;

        public RelayClient(string url) { this.url = url; }

        public async void Connect()
        {
            try
            {
                ws = new WebSocket(url);
                ws.OnOpen += () =>
                {
                    Connected = true; lastRx = Time.realtimeSinceStartup;
                    if (Reconnecting && !string.IsNullOrEmpty(RoomCode) && !string.IsNullOrEmpty(Sid))
                    { _ = ws.SendText(JsonUtility.ToJson(new MsgRejoin { t = "rejoin", code = RoomCode, sid = Sid })); }
                    else { Flush(); OnOpen?.Invoke(); }
                };
                ws.OnMessage += (bytes) =>
                {
                    var s = Encoding.UTF8.GetString(bytes);
                    lastRx = Time.realtimeSinceStartup;
                    var t = Proto.Type(s);
                    if (t == "pong") return;
                    if (t == "room" || t == "joined")
                    {
                        var r = JsonUtility.FromJson<MsgRoom>(s);
                        RoomCode = r.code; Sid = r.sid;
                        if (t == "joined") return;
                    }
                    if (t == "rejoined") { Reconnecting = false; Flush(); OnRestored?.Invoke(); return; }
                    if (t == "rejoin_failed") { Reconnecting = false; RoomCode = null; Sid = null; OnRejoinFailed?.Invoke(); return; }
                    OnJson?.Invoke(s);
                };
                ws.OnError += (e) => OnErrorEvt?.Invoke(e);
                ws.OnClose += (c) => { Connected = false; HandleClose(); };
                await ws.Connect();
            }
            catch (Exception e) { OnErrorEvt?.Invoke(e.Message); }
        }

        void HandleClose()
        {
            if (userClosed) return;
            if (!string.IsNullOrEmpty(Sid))
            {
                if (!Reconnecting) { Reconnecting = true; OnDropped?.Invoke(); }
                nextRetry = Time.realtimeSinceStartup + 2f;
            }
            else OnClosed?.Invoke();
        }

        public void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (Connected && ws != null)
            {
                if (now > nextPing) { nextPing = now + 4f; _ = ws.SendText("{\"t\":\"ping\"}"); }
                if (now - lastRx > 14f) { var w = ws; ws = null; Connected = false; try { _ = w.Close(); } catch { } HandleClose(); }
            }
            else if (Reconnecting && now > nextRetry)
            {
                nextRetry = now + 3f;
                Connect();
            }
#if !UNITY_WEBGL || UNITY_EDITOR
            ws?.DispatchMessageQueue();
#endif
            Flush();
        }

        readonly System.Collections.Generic.Queue<string> outbox = new System.Collections.Generic.Queue<string>();

        public void Send(MsgBase m)
        {
            var json = JsonUtility.ToJson(m);
            if (!Connected || ws == null) { outbox.Enqueue(json); return; }
            _ = ws.SendText(json);
        }

        void Flush()
        {
            while (Connected && ws != null && outbox.Count > 0)
                _ = ws.SendText(outbox.Dequeue());
        }

        public async void Close()
        {
            userClosed = true;
            Connected = false;
            if (ws != null) { try { await ws.Close(); } catch {} ws = null; }
        }
    }
}
