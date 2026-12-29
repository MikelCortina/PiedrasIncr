// Capa blanca del "toca aquí" (ResaltadoParpadeante): se dibuja encima del objeto, sin luces, algo más fuerte en el
// borde para que se lea la silueta. El parpadeo es el alfa de _Color. Está en Resources para que entre en la build.
Shader "PiedrasIncr/ResaltadoBlanco"
{
    Properties
    {
        _Color ("Color y opacidad", Color) = (1, 1, 1, 0.6)
        _Borde ("Refuerzo del borde", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Color;
            float _Borde;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 vista : TEXCOORD1;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.vista = _WorldSpaceCameraPos - mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float borde = 1.0 - saturate(abs(dot(normalize(i.normal), normalize(i.vista))));
                float a = _Color.a * lerp(1.0, 0.45 + borde, _Borde);
                return fixed4(_Color.rgb, saturate(a));
            }
            ENDCG
        }
    }
    Fallback Off
}
