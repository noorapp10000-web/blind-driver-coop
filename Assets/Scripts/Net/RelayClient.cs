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
                ws.OnOpen += () => { Connected = true; Flush(); OnOpen?.Invoke(); };
                ws.OnMessage += (bytes) =>
                {
                    var s = Encoding.UTF8.GetString(bytes);
                    OnJson?.Invoke(s);
                };
                ws.OnError += (e) => OnErrorEvt?.Invoke(e);
                ws.OnClose += (c) => { Connected = false; OnClosed?.Invoke(); };
                await ws.Connect();
            }
            catch (Exception e) { OnErrorEvt?.Invoke(e.Message); }
        }

        public void Tick()
        {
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
            Connected = false;
            if (ws != null) { try { await ws.Close(); } catch {} ws = null; }
        }
    }
}
