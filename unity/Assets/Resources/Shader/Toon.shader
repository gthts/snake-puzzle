// Comic-Licht mit zwei weichen Stufen und hellem Rand; Farbe aus den Eckpunkten mal _Color.
Shader "SnakePuzzle/Toon"
{
    Properties { _Color ("Farbe", Color) = (1,1,1,1) _Glow ("Eigenleuchten", Range(0,1)) = 0 _Grey ("Ausgegraut", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; float2 grain : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 view : TEXCOORD1; fixed4 color : COLOR; float h : TEXCOORD2; float3 local : TEXCOORD3; float grain : TEXCOORD4; };
            fixed4 _Color;
            float _Glow, _Grey;
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.view = _WorldSpaceCameraPos - world;
                o.h = world.y;
                o.color = v.color * _Color;
                o.local = v.vertex.xyz;
                o.grain = v.grain.x;
                return o;
            }
            // Wertrauschen -0.5..0.5; wird ausgeblendet, wo es feiner als ein Bildpunkt wäre (sonst flimmert es).
            float hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float noise(float3 p, float3 freq)
            {
                p *= freq;
                float3 c = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                float n = lerp(lerp(lerp(hash(c), hash(c + float3(1,0,0)), f.x), lerp(hash(c + float3(0,1,0)), hash(c + float3(1,1,0)), f.x), f.y),
                               lerp(lerp(hash(c + float3(0,0,1)), hash(c + float3(1,0,1)), f.x), lerp(hash(c + float3(0,1,1)), hash(c + float3(1,1,1)), f.x), f.y), f.z);
                return (n - 0.5) * saturate(1.6 - length(fwidth(p)));
            }

            // Helligkeit je Material: 1 = unverändert.
            float texture_of(float3 p, int kind)
            {
                if (kind == 1) return 1 + noise(p, float3(17, 17, 9)) * 0.20 + noise(p, 1.6) * 0.12;          // Rasen, Filz
                if (kind == 2) return 1 + noise(p, float3(3, 22, 22)) * 0.14 + noise(p, float3(22, 22, 3)) * 0.14; // Holz: Fasern
                if (kind == 3) return 1 + noise(p, 24) * 0.24 + noise(p, 4) * 0.08;                            // Sand
                if (kind == 4) return 1 + noise(p, 5) * 0.16 + noise(p, 17) * 0.12;                            // Stein
                if (kind == 5) return 1 + noise(p, float3(26, 10, 26)) * 0.17;                                 // Fell
                if (kind == 6) return 1 + sin(p.z * 9 + noise(p, 2.5) * 9 + _Time.y * 2) * 0.05;               // Wasser
                if (kind == 7) return 1 + noise(p, float3(1.5, 9, 14)) * 0.12;                                 // Eis
                return 1 + noise(p, 13) * 0.09;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.n);
                float light = dot(n, normalize(float3(-0.35, 0.85, -0.3)));
                float ramp = smoothstep(-0.15, 0.05, light) * 0.22 + smoothstep(0.45, 0.65, light) * 0.16;
                float3 base = i.color.rgb * texture_of(i.local, (int)round(i.grain));
                float3 col = base * (0.68 + ramp + 0.05 * n.y);
                float rim = pow(1 - saturate(dot(n, normalize(i.view))), 3);
                col += rim * 0.16;
                col = lerp(col, base * 1.15, _Glow);
                col = lerp(col, dot(col, float3(0.3, 0.55, 0.15)) * 0.85, _Grey);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
