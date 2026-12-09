// HUD del casco: compone en pantalla la textura donde se dibuja el HUD (HUDCasco) como si fuera un holograma
// proyectado en el visor del astronauta:
//  - Pecera suave (distorsión de barril): el centro igual, los bordes un poco curvados hacia dentro.
//  - Aberración cromática muy leve en los bordes.
//  - Hacia los bordes se difumina (desenfoque) y baja su opacidad, para que no moleste.
//  - Líneas de escaneo, una banda de luz que baja y pequeños cortes de señal (_Glitch / _Parpadeo).
// La textura llega con alfa premultiplicado (así la deja uGUI), por eso se mezcla con One OneMinusSrcAlpha.
// Está en Resources para que se incluya en la build. El tiempo es _HoloTiempo (sin escalar), el de los hologramas.
Shader "PiedrasIncr/HUDCasco"
{
    Properties
    {
        [PerRendererData] _MainTex ("Textura del HUD", 2D) = "black" {}
        _Color ("Tinte", Color) = (1, 1, 1, 1)
        _Curvatura ("Pecera", Range(0, 0.3)) = 0.06
        _Aberracion ("Aberración cromática", Range(0, 0.02)) = 0.0015
        _InicioBorde ("Inicio del difuminado (0 centro, 1 borde)", Range(0, 1.5)) = 0.72
        _AlfaBorde ("Opacidad en el borde", Range(0, 1)) = 0.45
        _Desenfoque ("Desenfoque en el borde (px)", Range(0, 6)) = 0
        _Lineas ("Fuerza de las líneas", Range(0, 0.5)) = 0.12
        _SeparacionLineas ("Separación de las líneas (px)", Float) = 3
        _Banda ("Banda de luz", Range(0, 1)) = 0.2
        _Parpadeo ("Parpadeo", Range(0, 1)) = 0
        _Glitch ("Corte de señal", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" }

        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Lighting Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Color;
            float _Curvatura;
            float _Aberracion;
            float _InicioBorde;
            float _AlfaBorde;
            float _Desenfoque;
            float _Lineas;
            float _SeparacionLineas;
            float _Banda;
            float _Parpadeo;
            float _Glitch;
            float _HoloTiempo;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float Azar(float n)
            {
                return frac(sin(n * 12.9898) * 43758.5453);
            }

            // Muestra con un pequeño desenfoque (5 tomas). Fuera de la textura, transparente.
            float4 Muestra(float2 uv, float radio)
            {
                float2 d = _MainTex_TexelSize.xy * radio;
                float4 c = tex2D(_MainTex, uv) * 0.4;
                c += tex2D(_MainTex, uv + float2( d.x,  d.y)) * 0.15;
                c += tex2D(_MainTex, uv + float2(-d.x,  d.y)) * 0.15;
                c += tex2D(_MainTex, uv + float2( d.x, -d.y)) * 0.15;
                c += tex2D(_MainTex, uv + float2(-d.x, -d.y)) * 0.15;
                float2 dentro = step(abs(uv - 0.5), 0.5);
                return c * dentro.x * dentro.y;
            }

            float4 frag (v2f i) : SV_Target
            {
                float t = _HoloTiempo;
                float2 uv = i.uv;

                // Corte de señal: algunas franjas horizontales se desplazan un instante.
                float franja = floor(uv.y * 36.0);
                float instante = floor(t * 24.0);
                uv.x += (Azar(franja + instante) - 0.5) * 0.03 * _Glitch * step(0.6, Azar(franja * 1.7 + instante));

                // Pecera: cada punto lee un poco más hacia fuera cuanto más lejos del centro.
                float2 p = uv * 2.0 - 1.0;
                float r2 = dot(p, p);
                float r = sqrt(r2);
                // Hacia el borde: menos opacidad (y desenfoque solo si _Desenfoque > 0; por defecto 0 para que
                // las letras se lean nítidas). La aberración cromática solo aparece ya en la zona del borde.
                float borde = smoothstep(_InicioBorde, 1.35, r);
                float aberracion = _Aberracion * borde;
                float2 uvG = p * (1.0 + _Curvatura * r2) * 0.5 + 0.5;
                float2 uvR = p * (1.0 + (_Curvatura + aberracion) * r2) * 0.5 + 0.5;
                float2 uvB = p * (1.0 + max(0.0, _Curvatura - aberracion) * r2) * 0.5 + 0.5;
                float radio = _Desenfoque * borde;

                float4 c = Muestra(uvG, radio);
                c.r = Muestra(uvR, radio).r;
                c.b = Muestra(uvB, radio).b;

                // Líneas de escaneo (en píxeles de pantalla) y una banda de luz que baja despacio.
                float y = i.uv.y * _MainTex_TexelSize.w;
                float lineas = 1.0 - _Lineas * (0.5 + 0.5 * sin((y / max(1.0, _SeparacionLineas) + t * 2.0) * 3.14159265));
                float banda = pow(frac(i.uv.y * 0.7 + t * 0.07), 14.0) * _Banda;

                float f = lineas * lerp(1.0, _AlfaBorde, borde) * (1.0 - _Parpadeo);
                c.rgb = (c.rgb + banda * c.a * 0.6) * f;
                c.a *= f;

                return float4(c.rgb * i.color.rgb, c.a) * i.color.a;
            }
            ENDCG
        }
    }
    Fallback Off
}
