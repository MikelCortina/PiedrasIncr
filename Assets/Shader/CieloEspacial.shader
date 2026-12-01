// Cielo toon mínimo (URP), a juego con la estética FlatKit del juego: pocas estrellas planas
// (puntos de borde limpio y algún destello de cuatro puntas) que titilan suave.
// Solo suma luz: el degradado del skybox de la escena se sigue viendo detrás (y su iluminación no cambia).
// Se dibuja en una esfera que sigue a la cámara (CieloVivo), pegado al plano lejano.
Shader "PiedrasIncr/CieloEspacial"
{
    Properties
    {
        [HDR] _ColorEstrella ("Color", Color) = (1.15, 1.15, 1.1, 1)
        _CantidadEstrellas ("Cantidad", Range(0, 1)) = 0.3
        _TamanoEstrella ("Tamaño", Range(0.5, 3)) = 1
        _Destellos ("Parte con forma de destello", Range(0, 1)) = 0.2
        _VelocidadTitileo ("Velocidad del titileo", Range(0, 3)) = 1
        _AlturaMinima ("Altura mínima (grados sobre el horizonte)", Range(-30, 30)) = 0
        _Giro ("Giro del cielo (grados por minuto)", Float) = 0.6
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" "PreviewType"="Sphere" }

        Pass
        {
            Name "Cielo"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            // Aditivo: las estrellas suman sobre el skybox.
            Blend One One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ColorEstrella;
                float _CantidadEstrellas, _TamanoEstrella, _Destellos, _VelocidadTitileo, _AlturaMinima, _Giro;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                // Pegado al plano lejano: todo lo de la escena queda por delante.
                #if UNITY_REVERSED_Z
                    o.positionCS.z = o.positionCS.w * 1e-6;
                #else
                    o.positionCS.z = o.positionCS.w * (1.0 - 1e-6);
                #endif
                o.dir = TransformObjectToWorldDir(v.positionOS.xyz, false);
                return o;
            }

            float Hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float3 Rotar(float3 v, float3 eje, float angulo)
            {
                float s = sin(angulo), c = cos(angulo);
                return v * c + cross(eje, v) * s + eje * dot(eje, v) * (1.0 - c);
            }

            // Pocas estrellas: puntos de borde limpio y, algunas, destellos de cuatro puntas (estilo dibujo).
            // Se calculan las dos formas sin ramas: las derivadas de pantalla (fwidth) no admiten ifs.
            float Estrellas(float3 d, float px)
            {
                const float escala = 60.0;
                float3 p = d * escala;
                float3 baseCelda = floor(p);
                float3 desplaz = step(0.5, frac(p)) - 1.0;
                float pxCelda = px * escala;
                float total = 0;

                [unroll] for (int i = 0; i < 2; i++)
                [unroll] for (int j = 0; j < 2; j++)
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float3 celda = baseCelda + desplaz + float3(i, j, k);
                    // Con 'Cantidad' a 1 sale una estrella en 1 de cada 5 celdas: pocas y repartidas.
                    float hay = step(Hash13(celda + 7.31), _CantidadEstrellas * 0.2);
                    float3 r = Hash33(celda);
                    float3 dirEstrella = normalize(celda + 0.2 + r * 0.6);
                    float3 delta = d - dirEstrella;

                    // Titileo suave: la estrella crece y encoge un poco, sin apagarse del todo.
                    float titileo = 0.75 + 0.25 * sin(_Time.y * _VelocidadTitileo * (0.8 + r.y * 1.6) + r.z * 6.2831);
                    float destello = step(r.x, _Destellos);

                    // Destello de cuatro puntas: |x|^0.5 + |y|^0.5 < tamaño.
                    float3 arriba = abs(dirEstrella.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0);
                    float3 tx = normalize(cross(arriba, dirEstrella));
                    float3 ty = cross(dirEstrella, tx);
                    float2 o = abs(float2(dot(delta, tx), dot(delta, ty))) * escala;
                    float tamDestello = max(0.16 * _TamanoEstrella * (0.7 + 0.3 * r.y) * titileo, pxCelda * 2.5);
                    float forma = sqrt(o.x) + sqrt(o.y);
                    float limite = sqrt(tamDestello);
                    float aaDestello = fwidth(forma) * 0.75 + 1e-4;
                    float valorDestello = 1.0 - smoothstep(limite - aaDestello, limite + aaDestello, forma);

                    // Punto redondo de borde limpio (suavizado a un píxel). Las muy pequeñas se ven más tenues.
                    float dist = length(delta) * escala;
                    float radio = max(0.035 * _TamanoEstrella * (0.6 + 0.4 * r.y) * titileo, pxCelda * 0.7);
                    float valorPunto = (1.0 - smoothstep(radio - pxCelda * 0.5, radio + pxCelda * 0.5, dist))
                                     * saturate(radio / max(pxCelda * 0.7, 1e-5));

                    float valor = lerp(valorPunto, valorDestello, destello);
                    total += valor * hay * (0.55 + 0.45 * r.z);
                }
                return saturate(total);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float px = max(length(fwidth(d)), 1e-5);

                // El cielo gira muy despacio sobre un eje algo inclinado.
                float3 eje = normalize(float3(0.25, 1.0, 0.15));
                float angulo = radians(_Giro) * _Time.y / 60.0;
                float3 dr = Rotar(d, eje, -angulo);

                // Se desvanecen cerca del horizonte.
                float alturaMin = sin(radians(_AlturaMinima));
                float horizonte = smoothstep(alturaMin - 0.05, alturaMin + 0.08, d.y);
                float3 estrellas = _ColorEstrella.rgb * Estrellas(dr, px) * horizonte;
                return half4(max(estrellas, 0.0), 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
