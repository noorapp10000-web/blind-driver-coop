Shader "BlindDriver/FlatLit"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Tex", 2D) = "white" {}
        _ClipY ("ClipY", Float) = 10000
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 100
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldNormal : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float wy : TEXCOORD2;
            };

            fixed4 _Color;
            sampler2D _MainTex;
            float _ClipY;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.uv = v.uv;
                o.wy = mul(unity_ObjectToWorld, v.vertex).y;
                return o;
            }

            fixed4 frag (v2f i, fixed facing : VFACE) : SV_Target
            {
                clip(_ClipY - i.wy);
                float3 n = normalize(i.worldNormal);
                if (!facing) n = -n;
                float3 lightDir = normalize(_WorldSpaceLightPos0.xyz);
                float ndl = saturate(dot(n, lightDir));
                fixed3 ambient = unity_AmbientSky.rgb;
                fixed3 lit = _LightColor0.rgb * ndl + ambient;
                fixed4 tc = tex2D(_MainTex, i.uv);
                return fixed4(_Color.rgb * tc.rgb * lit, _Color.a);
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
