// A unit's bar over its head (HealthUISystem, ResourceUISystem): the simpler version of the players' "ink slab" bars
// (UnitBarHUD), as there can be many. A slab with slightly rounded corners and a thick dark outline, a dark inside, a
// flat fill with a lighter band along its top, and on health bars the thick health marks (BarMarks) without the small
// ones, the hatching or numbers. Drawn on a quad whose scale is the bar's size in meters, so the outline stays the same
// thickness on any bar. The colour comes from the unit's kind (a resource bar's from its type), so one material serves
// every bar.
// SRP Batcher compatible, supports DOTS instancing (Entities Graphics).
Shader "PerfectLoot/UnitBar"
{
    Properties
    {
        _EnemyColor ("Enemy", Color) = (0.91, 0.25, 0.24, 1)
        _CompanionColor ("Companion", Color) = (0.18, 0.83, 0.75, 1)
        _ResourceColor ("Resource (None)", Color) = (0.17, 0.48, 0.84, 1)
        _ManaColor ("Mana", Color) = (0.12, 0.64, 0.93, 1)
        _RageColor ("Rage", Color) = (0.78, 0.2, 0.17, 1)
        _FocusColor ("Focus", Color) = (0.91, 0.7, 0.11, 1)
        _EnergyColor ("Energy", Color) = (0.59, 0.85, 0.11, 1)
        _ArcaneColor ("Arcane", Color) = (0.73, 0.21, 0.68, 1)
        _BackColor ("Empty", Color) = (0.17, 0.14, 0.25, 0.9)
        _BarrierColor ("Barrier", Color) = (0.91, 0.93, 0.97, 0.75)
        _OutlineColor ("Outline", Color) = (0.07, 0.05, 0.11, 1)
        _OutlineWidth ("Outline Width (m)", Range(0, 0.15)) = 0.045
        _CornerRadius ("Corner Radius (m)", Range(0, 0.2)) = 0.05
        _MarkWidth ("Mark Width (m)", Range(0, 0.1)) = 0.025
        _Highlight ("Top Band Brightness", Range(0, 1)) = 0.3
        // x: how full, 0 to 1. y: kind, 0 hidden, 1 enemy, 2 companion, 3 resource. z: health bars the barrier as a
        // share of max health, resource bars the ResourceType. w: health bars the thick mark step as a share of max health.
        _UnitBar ("Unit Bar", Vector) = (1, 1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }

        Pass
        {
            Name "UnitBar"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ DOTS_INSTANCING_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _EnemyColor;
                half4 _CompanionColor;
                half4 _ResourceColor;
                half4 _ManaColor;
                half4 _RageColor;
                half4 _FocusColor;
                half4 _EnergyColor;
                half4 _ArcaneColor;
                half4 _BackColor;
                half4 _BarrierColor;
                half4 _OutlineColor;
                float _OutlineWidth;
                float _CornerRadius;
                float _MarkWidth;
                float _Highlight;
                float4 _UnitBar;
            CBUFFER_END

            #ifdef UNITY_DOTS_INSTANCING_ENABLED
                UNITY_DOTS_INSTANCING_START(MaterialPropertyMetadata)
                    UNITY_DOTS_INSTANCED_PROP(float4, _UnitBar)
                UNITY_DOTS_INSTANCING_END(MaterialPropertyMetadata)
                #define _UnitBar UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _UnitBar)
            #endif

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 position : TEXCOORD0;    // Meters from the bar's centre
                float2 halfSize : TEXCOORD1;    // Half the bar's width and height in meters
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert (Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                float4x4 m = GetObjectToWorldMatrix();
                output.halfSize = 0.5 * float2(length(m._m00_m10_m20), length(m._m01_m11_m21));
                output.position = (input.uv - 0.5) * 2.0 * output.halfSize;
                return output;
            }

            // A resource bar's colour by ResourceType (None, Mana, Rage, Focus, Energy, Arcane)
            half3 ResourceColor(int type)
            {
                return type == 1 ? _ManaColor.rgb : type == 2 ? _RageColor.rgb : type == 3 ? _FocusColor.rgb
                     : type == 4 ? _EnergyColor.rgb : type == 5 ? _ArcaneColor.rgb : _ResourceColor.rgb;
            }

            half4 frag (Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float4 bar = _UnitBar;
                int kind = (int)round(bar.y);
                clip(kind - 0.5);
                bool resource = kind == 3;
                half3 fillColor = kind == 1 ? _EnemyColor.rgb : kind == 2 ? _CompanionColor.rgb : ResourceColor((int)round(bar.z));

                // A slab: a box with slightly rounded corners. edge < 0 inside, in meters.
                float2 p = input.position;
                float2 halfSize = input.halfSize;
                float radius = min(_CornerRadius, halfSize.y);
                float edge = length(max(abs(p) - (halfSize - radius), 0.0)) - radius;
                float aa = max(fwidth(edge), 1e-5);
                float shape = 1.0 - smoothstep(-aa, aa, edge);
                clip(shape - 0.001);

                // The inside: filled from the left up to how full, the empty rest dark, a lighter band along the top
                float left = -halfSize.x + _OutlineWidth;
                float right = halfSize.x - _OutlineWidth;
                float pixel = max(fwidth(p.x), 1e-5);
                float fillEdge = lerp(left, right, saturate(bar.x)) - p.x;
                float filled = saturate(fillEdge / pixel + 0.5) * step(0.001, bar.x);
                float band = smoothstep(0.0, aa * 2.0, p.y - (halfSize.y - _OutlineWidth) * 0.45);
                half3 fill = lerp(fillColor, lerp(fillColor, 1.0, _Highlight), band);
                half4 inside = lerp(_BackColor, half4(fill, 1.0), filled);

                if (!resource)
                {
                    // A Barrier (z, a share of max health) lies over it from the left
                    float barrierEdge = lerp(left, right, saturate(bar.z)) - p.x;
                    float shielded = saturate(barrierEdge / pixel + 0.5) * step(0.001, bar.z);
                    inside = lerp(inside, half4(_BarrierColor.rgb, 1.0), shielded * _BarrierColor.a);

                    // Thick health marks every w of the bar, in the outline colour
                    float markStep = bar.w;
                    if (markStep > 0.0 && markStep < 1.0)
                    {
                        float t = (p.x - left) / max(right - left, 1e-5);
                        float toMark = abs(frac(t / markStep + 0.5) - 0.5) * markStep * (right - left);
                        // Not at the ends: those are the outline
                        float mark = (1.0 - saturate((toMark - _MarkWidth * 0.5) / pixel)) * step(markStep * 0.5, t) * step(t, 0.995);
                        inside = lerp(inside, half4(_OutlineColor.rgb, 1.0), mark);
                    }
                }

                float outline = smoothstep(-aa, aa, edge + _OutlineWidth);
                half4 color = lerp(inside, _OutlineColor, outline);
                return half4(color.rgb, color.a * shape);
            }
            ENDHLSL
        }
    }
}
