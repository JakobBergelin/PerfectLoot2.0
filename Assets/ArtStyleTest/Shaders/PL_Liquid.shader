// PerfectLoot liquid surface (URP 17 / Unity 6): water, swamp and lava pools of the biome tile sets.
// Comic look: flat color bands instead of realistic shading, stepped foam at the shore, stylized ripple lines.
// UV0.x is the distance to the shore in meters (written by BiomeTileGenerator), so the foam and the shallow band
// survive the level's mesh merging. Patterns use world position, so pools are seamless. UV1 is the water's flow in the
// mesh's space (LevelFlow, written by the level's chunk builder): water ripples drift along it, rivers toward lakes.
// Opaque, SRP Batcher compatible, DOTS instancing (Entities Graphics renders the level chunks).
Shader "PerfectLoot/Liquid"
{
    Properties
    {
        [KeywordEnum(Water, Lava)] _Mode ("Mode", Float) = 0
        _DeepColor ("Deep Color", Color) = (0.08,0.2,0.24,1)
        _ShallowColor ("Shallow Color", Color) = (0.12,0.32,0.34,1)
        _ShallowWidth ("Shallow Band (m)", Range(0,3)) = 0.9
        _FoamColor ("Foam / Shore Color", Color) = (0.55,0.85,0.8,1)
        _FoamWidth ("Foam Width (m)", Range(0,1)) = 0.18
        _RippleColor ("Ripple Line Color", Color) = (0.3,0.6,0.6,1)
        _RippleScale ("Ripple Scale", Range(0.05,2)) = 0.45
        _RippleWidth ("Ripple Line Width", Range(0,0.3)) = 0.06
        _FlowSpeed ("Flow Speed", Range(0,2)) = 0.25
        _Current ("River Current (m/s)", Range(0,3)) = 0.9
        _EdgeFoam ("Edge Foam Width (m)", Range(0,1)) = 0.28
        _FleckAmount ("River Foam Flecks", Range(0,1)) = 0.3
        _FleckScale ("Fleck Scale", Range(0.1,4)) = 1.6
        [HDR] _GlowColor ("Lava Glow (HDR)", Color) = (4,0.9,0.2,1)
        _CrustColor ("Lava Crust Color", Color) = (0.16,0.06,0.07,1)
        _CrustAmount ("Lava Crust Amount", Range(0,1)) = 0.45
        _PulseSpeed ("Lava Pulse Speed", Range(0,5)) = 0.8
        _Brightness ("Brightness", Range(0,3)) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "PL_Abyss.hlsl"
        #include "PL_Canopy.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        float _PL_WaterDepthFoam;   // 1 when the depth texture is drawn without the water (ForestAtmosphereFeature)
        // The elements on the water (WaterStateView): R frost (1 frozen), G poison, B lightning flash, A ice thawing
        TEXTURE2D(_PL_WaterState);
        SAMPLER(sampler_PL_WaterState);
        float4 _PL_WaterStateRect;  // xy: world xz of the grid's corner, zw: 1 / its size in meters; zero without a level
        // Rings dropped where swimmers are (WaterRippleSystem): xy world xz, z the time it was dropped, w strength
        #define PL_MAX_RIPPLES 32
        float4 _PL_Ripples[PL_MAX_RIPPLES];
        int _PL_RippleCount;

        CBUFFER_START(UnityPerMaterial)
            half4 _DeepColor;
            half4 _ShallowColor;
            half _ShallowWidth;
            half4 _FoamColor;
            half _FoamWidth;
            half4 _RippleColor;
            half _RippleScale;
            half _RippleWidth;
            half _FlowSpeed;
            half _Current;
            half _EdgeFoam;
            half _FleckAmount;
            half _FleckScale;
            half4 _GlowColor;
            half4 _CrustColor;
            half _CrustAmount;
            half _PulseSpeed;
            half _Brightness;
        CBUFFER_END

        float2 PLL_Hash2(float2 p)
        {
            p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
            return frac(sin(p) * 43758.5453);
        }

        float PLL_Noise(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = PLL_Hash2(i).x, b = PLL_Hash2(i + float2(1, 0)).x;
            float c = PLL_Hash2(i + float2(0, 1)).x, d = PLL_Hash2(i + float2(1, 1)).x;
            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

        // Distance to the nearest cell edge (F2 - F1) and the cell's random id, for lava crust plates
        float2 PLL_Cells(float2 p, float t)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            float f1 = 8.0, f2 = 8.0, id = 0.0;
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                float2 g = float2(x, y);
                float2 o = PLL_Hash2(i + g);
                o = 0.5 + 0.35 * sin(t + 6.2831 * o);
                float d = length(g + o - f);
                if (d < f1) { f2 = f1; f1 = d; id = PLL_Hash2(i + g + 7.0).x; }
                else if (d < f2) f2 = d;
            }
            return float2(f2 - f1, id);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _MODE_WATER _MODE_LAVA
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ DOTS_INSTANCING_ON

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float2 flow       : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
                float2 flow       : TEXCOORD3;     // World xz
                float4 screenPos  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert (Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.uv = input.uv;
                o.flow = mul((float3x3)UNITY_MATRIX_M, float3(input.flow.x, 0.0, input.flow.y)).xz;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                o.screenPos = ComputeScreenPos(pos.positionCS);
                return o;
            }

            half4 frag (Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float shore = input.uv.x;                       // meters from the shore
                float2 p = input.positionWS.xz;
                float t = _Time.y * _FlowSpeed;
                // The shore line wobbles a little so the foam isn't a perfect offset of the bank
                float wobble = (PLL_Noise(p * 1.7 + t * 0.6) - 0.5) * 0.12;
                half3 color;

            #if defined(_MODE_LAVA)
                float2 cells = PLL_Cells(p * 0.55 + float2(t * 0.15, t * 0.05), t * 0.6);
                float crustNoise = PLL_Noise(p * 0.35 - t * 0.1);
                // Crust plates float in the middle; the shore and the seams between plates glow
                float crust = step(1.0 - _CrustAmount, crustNoise * 0.6 + cells.y * 0.4) * step(0.12, cells.x);
                crust *= step(_FoamWidth * 2.5, shore + wobble);
                float pulse = 0.85 + 0.15 * sin(_Time.y * _PulseSpeed + crustNoise * 6.2831);
                half3 hot = _GlowColor.rgb * pulse;
                half3 warm = lerp(_DeepColor.rgb, hot, 0.55);
                // Three stepped bands: white-hot seams, hot lava, darker cooling lava
                float heat = saturate(1.0 - cells.x * 2.2) * 0.6 + PLL_Noise(p * 1.3 + t) * 0.4;
                color = heat > 0.66 ? hot * 1.15 : (heat > 0.4 ? hot * 0.8 : warm);
                color = lerp(color, _CrustColor.rgb, crust);
                // The bank edge burns brightest
                color = lerp(color, _GlowColor.rgb * 1.2, step(shore + wobble, _FoamWidth));
            #else
                // Stepped depth: shallow band at the shore, deep in the middle
                color = shore + wobble < _ShallowWidth ? _ShallowColor.rgb : _DeepColor.rgb;
                // Ripple lines: the zero-crossings of two drifting noise fields, as thin flat strokes. Where the water
                // flows they're carried along the current: two copies a half cycle apart, each reset when the other is
                // fully shown, so the pattern moves without stretching
                float cycle = 2.0;
                float phase0 = frac(_Time.y / cycle), phase1 = frac(_Time.y / cycle + 0.5);
                float2 carry = input.flow * _Current * cycle;
                float2 p0 = p - carry * phase0, p1 = p - carry * phase1;     // Still water: both the same, so nothing pulses
                float a0 = PLL_Noise(p0 * _RippleScale + float2(t, t * 0.4)) + PLL_Noise(p0 * _RippleScale * 1.7 - float2(t * 0.6, t * 0.9) + 13.1);
                float a1 = PLL_Noise(p1 * _RippleScale + float2(t, t * 0.4)) + PLL_Noise(p1 * _RippleScale * 1.7 - float2(t * 0.6, t * 0.9) + 13.1);
                float ripple = abs(lerp(a0, a1, abs(1.0 - 2.0 * phase0)) - 1.0);
                color = lerp(color, _RippleColor.rgb, step(ripple, _RippleWidth) * step(_FoamWidth * 2.0, shore));
                // Foam flecks riding the current (rivers only), carried like the ripples
                float f0 = PLL_Noise(p0 * _FleckScale + 31.7), f1 = PLL_Noise(p1 * _FleckScale + 31.7);
                float fleck = step(1.0 - _FleckAmount * 0.35, lerp(f0, f1, abs(1.0 - 2.0 * phase0)));
                fleck *= step(0.1, length(input.flow)) * step(_FoamWidth * 2.0, shore);
                color = lerp(color, _FoamColor.rgb, fleck);
                // A hard foam ring wherever something stands in the water (bridge posts, rocks, fish): the scene's depth
                // behind the surface (the depth prepass has no water) is close to the water's own
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float gap = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams) - input.screenPos.w;
                float lap = _EdgeFoam * (1.0 + 0.25 * sin(_Time.y * 2.0 + p.x * 1.3 + p.y));
                float standing = step(gap, lap);     // The riverbed is deeper than this, so only what stands in it
                color = lerp(color, _FoamColor.rgb, standing * _PL_WaterDepthFoam);
                // Swimmers' rings: each grows from the body and thins out over its life, foam while young, then a
                // ripple line. A moving swimmer leaves a trail of them.
                for (int r = 0; r < _PL_RippleCount; r++)
                {
                    float4 drop = _PL_Ripples[r];
                    float age = (_Time.y - drop.z) / 1.6;
                    if (age < 0.0 || age >= 1.0) continue;
                    float radius = 0.45 + age * 1.5;
                    float width = 0.07 * drop.w * (1.0 - age);
                    float stroke = step(abs(length(p - drop.xy) - radius), width);
                    color = lerp(color, age < 0.4 ? _FoamColor.rgb : _RippleColor.rgb, stroke);
                }
                // Foam hugging the bank, with a second thinner ring that breathes in and out
                float ring = _FoamWidth * (1.6 + 0.4 * sin(_Time.y * 1.3 + p.x * 0.7 + p.y * 0.5));
                float foam = step(shore + wobble, _FoamWidth) + step(abs(shore + wobble - ring), _FoamWidth * 0.22);
                color = lerp(color, _FoamColor.rgb, saturate(foam));
                // The elements on the water (WaterStateView). Texels are 1 m cells, filtered: the hard steps below,
                // with a little noise, turn them into ragged comic patches
                if (_PL_WaterStateRect.z > 0.0)
                {
                    half4 state = SAMPLE_TEXTURE2D_LOD(_PL_WaterState, sampler_PL_WaterState, (p - _PL_WaterStateRect.xy) * _PL_WaterStateRect.zw, 0);
                    float ragged = PLL_Noise(p * 2.3) * 0.3;
                    // Poison: murky green scum with bright bubbles welling up and popping; shrinks as it fades
                    float poison = step(0.35 + ragged, state.g);
                    half3 murk = PLL_Noise(p * 1.1 + float2(_Time.y * 0.05, 0.0)) > 0.55 ? half3(0.36, 0.52, 0.18) : half3(0.20, 0.33, 0.13);
                    float2 bubbleCell = floor(p * 2.2);
                    float2 bubbleSeed = PLL_Hash2(bubbleCell + 5.3);
                    float grow = frac(_Time.y * 0.5 + bubbleSeed.x);
                    float2 bubbleAt = frac(p * 2.2) - 0.5 - (bubbleSeed - 0.5) * 0.4;
                    float bubble = step(length(bubbleAt), 0.16 * grow) * step(0.6, bubbleSeed.y);
                    color = lerp(color, lerp(murk, half3(0.61, 1.0, 0.29), bubble), poison);
                    // Cold: frost patches spread over the water with the chill, then it freezes into cracked ice
                    float film = step(PLL_Noise(p * 1.6), state.r * 1.3) * step(state.r, 0.8);
                    color = lerp(color, half3(0.62, 0.83, 0.87), film * 0.65);
                    float ice = step(0.75 + ragged * 0.3, state.r);
                    float2 plates = PLL_Cells(p * 0.9, 0.0);
                    half3 iceColor = plates.y > 0.55 ? half3(0.80, 0.94, 0.96) : half3(0.66, 0.86, 0.90);
                    iceColor = lerp(iceColor, half3(0.92, 0.98, 1.0), step(abs(frac((p.x + p.y) * 0.35) - 0.5), 0.04));
                    // Cracks between the plates, widening to dark water as it thaws
                    float crack = step(plates.x, 0.05 + state.a * 0.16);
                    iceColor = lerp(iceColor, lerp(half3(0.14, 0.25, 0.30), _DeepColor.rgb, state.a), crack);
                    color = lerp(color, iceColor, ice);
                    // Lightning: jagged bright lines flicker across the whole body for a moment
                    float bolt = abs(PLL_Noise(p * 0.8 + _Time.y * 9.0) + PLL_Noise(p * 1.9 - _Time.y * 7.0) - 1.0);
                    color = lerp(color, half3(0.9, 0.97, 1.0), step(bolt, 0.09 * state.b));
                    color += state.b * 0.25 * half3(0.6, 0.8, 1.0);
                }
                // Leaf and cloud shadows darken the water
                color *= (1.0h - 0.5h * PL_LeafShade(input.positionWS) * _PL_CanopyParams.x) * PL_CloudLight(input.positionWS);
            #endif

                color *= _Brightness;
                color = MixFog(color, input.fogFactor);
                color = PL_ApplyAbyss(color, input.positionWS.y);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ DOTS_INSTANCING_ON

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings vert (Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }
            half4 frag (Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
