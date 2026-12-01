Shader "BlindDriver/FlatLit"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Tex", 2D) = "white" {}
        _ZW ("ZWrite", Float) = 1
        _Emis ("Emission", Float) = 0
        _ClipOn ("ClipOn", Float) = 0
        _TexEm ("TexEmis", Float) = 0
        _Cut ("Cutout", Float) = 0
        _Cull ("Cull", Float) = 0
        _Det ("Detail", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 100

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull [_Cull]
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_ZW]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldNormal : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float3 wpos : TEXCOORD2;
                SHADOW_COORDS(3)
            };

            fixed4 _Color;
            sampler2D _MainTex;
            float _Emis;
            float4 _BDFogCol;
            float _BDFogD;
            float _ClipOn;
            float _Cut;
            float _Det;
            float _TexEm;
            float _BDClipY;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.uv = v.uv;
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag (v2f i, fixed facing : VFACE) : SV_Target
            {
                if (_ClipOn > 0.5 && _BDClipY > 0.01 && i.wpos.y > _BDClipY) discard;
                float3 n = normalize(i.worldNormal);
                if (facing < 0) n = -n;
                float3 L = normalize(_WorldSpaceLightPos0.xyz);
                float ndl = saturate(dot(n, L));
                float sh = SHADOW_ATTENUATION(i);
                float3 V = normalize(_WorldSpaceCameraPos - i.wpos);
                float rim = pow(1.0 - saturate(dot(n, V)), 3.0) * 0.12;
                float3 ambient = unity_AmbientSky.rgb * (0.85 + 0.3 * n.y);
                float3 lit = _LightColor0.rgb * ndl * sh + ambient + rim * unity_AmbientSky.rgb;
                fixed4 tc = tex2D(_MainTex, i.uv);
                if (_Cut > 0.5 && tc.a < 0.45) discard;
                if (_Det > 0.5)
                {
                    float3 W = float3(.3,.59,.11);
                    float l1 = dot(tex2D(_MainTex, i.uv * 0.083 + float2(.37,.11)).rgb, W);
                    float l2 = dot(tex2D(_MainTex, i.uv * 0.021 + float2(.7,.3)).rgb, W);
                    float l3 = dot(tex2D(_MainTex, i.uv * 5.3 + float2(.2,.9)).rgb, W);
                    float lum = dot(tc.rgb, W) + 0.001;
                    tc.rgb *= lerp(0.78, 1.22, saturate((l1 * 0.55 + l2 * 0.45) * 1.7));
                    tc.rgb *= lerp(0.88, 1.12, saturate(l3 * 1.6));
                }
                float3 col = _Color.rgb * tc.rgb * lit;
                col = lerp(col, _Color.rgb * lerp(float3(1,1,1), tc.rgb, _TexEm), saturate(_Emis));
                float fd = distance(_WorldSpaceCameraPos, i.wpos) * _BDFogD;
                col = lerp(col, _BDFogCol.rgb, saturate(1.0 - exp(-fd * fd)));
                return fixed4(col, _Color.a);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual Cull Off

            CGPROGRAM
            #pragma vertex vertS
            #pragma fragment fragS
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"

            sampler2D _MainTex; float _Cut;
            struct v2fS { V2F_SHADOW_CASTER; float2 uvs : TEXCOORD1; };

            v2fS vertS (appdata_base v)
            {
                v2fS o; o.uvs = v.texcoord.xy;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 fragS (v2fS i) : SV_Target
            {
                if (_Cut > 0.5 && tex2D(_MainTex, i.uvs).a < 0.45) discard;
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
