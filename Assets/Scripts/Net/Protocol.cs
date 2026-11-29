using System;

namespace BlindDriver.Net
{
    // JSON messages over the relay. t = type.
    [Serializable] public class MsgBase { public string t; }
    [Serializable] public class MsgCreate : MsgBase { public MsgCreate(){ t="create"; } }
    [Serializable] public class MsgJoin : MsgBase { public string code; public static MsgJoin Of(string c){ return new MsgJoin{ t="join", code=c }; } }
    [Serializable] public class MsgRoom : MsgBase { public string code; public string sid; public bool peer; }
    [Serializable] public class MsgRejoin : MsgBase { public string code; public string sid; }          // server -> creator
    [Serializable] public class MsgPeer : MsgBase { public int count; }            // server -> both: peer_joined / peer_left
    [Serializable] public class MsgErr : MsgBase { public string msg; }            // server error

    [Serializable] public class MsgRole : MsgBase { public string role;            // "pedals" | "wheel"
        public static MsgRole Of(string r){ return new MsgRole{ t="role", role=r }; } }

    [Serializable] public class MsgInput : MsgBase { public float th; public float br; public int g; // throttle, brake 0..1, gear -1/0/1
        public static MsgInput Of(float th, float br, int g = 1){ return new MsgInput{ t="input", th=th, br=br, g=g }; } }

    [Serializable] public class MsgState : MsgBase {                               // wheel -> pedals, 15 Hz
        public float x, z, h, v; public int dmg; public int cp; public float tm;
    }

    [Serializable] public class MsgEvent : MsgBase { public string kind;           // crash, fall, checkpoint, finish, start, restart
        public static MsgEvent Of(string k){ return new MsgEvent{ t="event", kind=k }; } }

    public static class Proto
    {
        public static string Type(string json)
        {
            var b = UnityEngine.JsonUtility.FromJson<MsgBase>(json);
            return b == null ? null : b.t;
        }
    }
}
