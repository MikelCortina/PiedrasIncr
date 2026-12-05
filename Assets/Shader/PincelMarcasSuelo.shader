// Pincel del mapa de marcas del suelo (lo usa MapaMarcasSuelo, no se pone en materiales).
// Pass 0 "Sello": pinta un trazo con forma de cápsula (segmento A-B con radio) en los canales
//   indicados por el color del vértice. Mezcla dst + a*(1-dst): se acerca a 1 sin pasarse.
// Pass 1 "Recuperacion": multiplica todo el mapa por un factor (<1) para que las marcas se borren solas.
Shader "Hidden/PiedrasIncr/PincelMarcasSuelo"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "Sello"
            Blend OneMinusDstColor One

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float3 punto : TEXCOORD0;    // xy = posición del vértice en metros (XZ del mundo), z = intensidad
                float3 inicio : TEXCOORD1;   // xy = A en metros, z = radio
                float3 fin : TEXCOORD2;      // xy = B en metros, z = dureza del borde (0 suave, 1 duro)
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float3 punto : TEXCOORD0;
                float3 inicio : TEXCOORD1;
                float3 fin : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.punto = v.punto;
                o.inicio = v.inicio;
                o.fin = v.fin;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 p = i.punto.xy;
                float2 a = i.inicio.xy;
                float2 b = i.fin.xy;
                float2 ab = b - a;
                float t = saturate(dot(p - a, ab) / max(dot(ab, ab), 1e-6));
                float d = length(p - (a + ab * t)) / max(i.inicio.z, 1e-4);
                float dureza = saturate(i.fin.z) * 0.95;
                float caida = 1.0 - smoothstep(dureza, 1.0, d);
                return i.color * (i.punto.z * caida);
            }
            ENDCG
        }

        Pass
        {
            Name "Recuperacion"
            Blend Zero SrcColor

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _FactorRecuperacion;

            float4 vert(float4 vertex : POSITION) : SV_POSITION
            {
                return UnityObjectToClipPos(vertex);
            }

            float4 frag() : SV_Target
            {
                return _FactorRecuperacion;
            }
            ENDCG
        }
    }
}
