// Capa que se dibuja justo encima de las mallas del suelo y tiñe el color que ya tienen
// (multiplicación x2: 0.5 = sin cambio). Así respeta la luz, las sombras y el estilo FlatKit
// del material original sin tocarlo.
// Lee el mapa global _MarcasSueloTex (R = caminos, G = surcos) que mantiene MapaMarcasSuelo.
Shader "PiedrasIncr/CapaMarcasSuelo"
{
    Properties
    {
        [Header(Caminos)]
        _ColorCamino ("Color del camino (multiplica el suelo, alpha = fuerza)", Color) = (0.72, 0.6, 0.47, 1)
        _UmbralCamino ("Desgaste para empezar / completar el camino", Vector) = (0.12, 0.55, 0, 0)

        [Header(Surcos)]
        _ColorSurco ("Color del surco (multiplica el suelo, alpha = fuerza)", Color) = (0.6, 0.52, 0.45, 1)
        _UmbralSurco ("Marca para empezar / completar el surco", Vector) = (0.08, 0.4, 0, 0)

        [Header(Bordes irregulares)]
        _EscalaRuido ("Escala del ruido (repeticiones por metro)", Float) = 0.9
        _CantidadRuido ("Cantidad de ruido en los bordes", Range(0, 1)) = 0.35

        [Header(Agujeros)]
        // Igual que el suelo: no pinta donde la boca de un agujero (Hole.shader) marcó el stencil con 1.
        [IntRange] _StencilAgujero ("Valor de stencil de los agujeros", Range(0, 255)) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComparacion ("Comparacion de stencil", Float) = 6
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-400"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "CapaMarcas"
            Tags { "LightMode" = "UniversalForward" }

            Blend DstColor SrcColor
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Back

            Stencil
            {
                Ref [_StencilAgujero]
                Comp [_StencilComparacion]
            }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MarcasSueloTex);
            SAMPLER(sampler_MarcasSueloTex);
            float4 _MarcasSueloArea; // xy = esquina mínima (XZ), zw = 1 / tamaño

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorCamino;
                float4 _UmbralCamino;
                half4 _ColorSurco;
                float4 _UmbralSurco;
                float _EscalaRuido;
                float _CantidadRuido;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fogFactor : TEXCOORD1;
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float RuidoValor(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash(i);
                float b = Hash(i + float2(1, 0));
                float c = Hash(i + float2(0, 1));
                float d = Hash(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs entrada = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = entrada.positionCS;
                o.positionWS = entrada.positionWS;
                o.fogFactor = ComputeFogFactor(entrada.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = (i.positionWS.xz - _MarcasSueloArea.xy) * _MarcasSueloArea.zw;
                if (any(uv < 0.0) || any(uv > 1.0))
                    return half4(0.5, 0.5, 0.5, 1);

                float2 marcas = SAMPLE_TEXTURE2D(_MarcasSueloTex, sampler_MarcasSueloTex, uv).rg;

                float2 pr = i.positionWS.xz * _EscalaRuido;
                float ruido = RuidoValor(pr) * 0.65 + RuidoValor(pr * 3.7 + 17.0) * 0.35;
                float desvio = (ruido - 0.5) * _CantidadRuido;

                float camino = smoothstep(_UmbralCamino.x, _UmbralCamino.y, marcas.r + desvio);
                float surco = smoothstep(_UmbralSurco.x, _UmbralSurco.y, marcas.g + desvio * 0.5);

                float3 multiplicador = lerp(1.0, (float3)_ColorCamino.rgb, camino * _ColorCamino.a);
                multiplicador *= lerp(1.0, (float3)_ColorSurco.rgb, surco * _ColorSurco.a);

                // Con niebla, el tinte se desvanece igual que el suelo.
                multiplicador = MixFogColor(multiplicador, float3(1.0, 1.0, 1.0), i.fogFactor);

                return half4(multiplicador * 0.5, 1);
            }
            ENDHLSL
        }
    }
}
