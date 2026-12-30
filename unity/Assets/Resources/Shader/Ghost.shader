// Ausgerissene Wand: einheitlich grau und durchscheinend, egal welche Farbe die Wand hatte.
// Schreibt Tiefe, damit sich die vielen Teile einer Wand nicht zu einem dunklen Klumpen addieren.
Shader "SnakePuzzle/Ghost"
{
    Properties { _Color ("Farbe", Color) = (0.56,0.56,0.6,0.42) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float up : TEXCOORD0; };
            fixed4 _Color;
            v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.up = UnityObjectToWorldNormal(v.normal).y; return o; }
            fixed4 frag(v2f i) : SV_Target { return fixed4(_Color.rgb * (0.85 + 0.2 * saturate(i.up)), _Color.a); }
            ENDCG
        }
    }
}
