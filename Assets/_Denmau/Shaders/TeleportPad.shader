// Be teleport kieu vong sang tren mat dat thay cho khoi tru dac: nhin xuyen qua duoc, khong che lap canh.
// Luoi do TeleportPadLookMenu sinh: dia phang (uv.x = 0) + vien thap quanh mep (uv.x = 1, uv.y = 0..1 tu chan len dinh).
// Ban kinh tinh theo toa do object nen khong can texture; nhip tho + gon song chay bang _Time, khong can script.
Shader "DenMau/Environment/Teleport Pad"
{
    Properties
    {
        _Color ("Color", Color) = (0.35, 0.9, 1, 1)
        _Radius ("Radius (object space)", Float) = 0.5
        _RimAlpha ("Rim Alpha", Range(0, 1)) = 0.85
        _RimWidth ("Rim Width (0-1 of radius)", Range(0.02, 0.5)) = 0.14
        _FillAlpha ("Fill Alpha", Range(0, 1)) = 0.1
        _WallAlpha ("Wall Alpha", Range(0, 1)) = 0.35
        _RippleAlpha ("Ripple Alpha", Range(0, 1)) = 0.45
        _RipplePeriod ("Ripple Period (s)", Float) = 2.2
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0.3
        _PulsePeriod ("Pulse Period (s)", Float) = 2.2
        _Additive ("Additive Blend", Range(0, 1)) = 0.5
    }

    SubShader
    {
        // DisableBatching: ban kinh va pha nhip lay theo goc object, gop luoi vao world space se sai
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }

        Pass
        {
            Name "TeleportPad"
            Tags { "LightMode" = "UniversalForward" }
            // Premultiplied: _Additive tron giua phu mau (de thay tren nen sang) va cong sang (mem, kieu phat quang)
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Radius;
                half _RimAlpha;
                half _RimWidth;
                half _FillAlpha;
                half _WallAlpha;
                half _RippleAlpha;
                float _RipplePeriod;
                half _PulseAmount;
                float _PulsePeriod;
                half _Additive;
            CBUFFER_END

            // Be ngam gan nhau khong tho cung nhip: lech pha theo vi tri
            static const float PHASE_X = 0.37;
            static const float PHASE_Z = 0.61;
            static const float RIPPLE_WIDTH = 0.07;
            static const float RIPPLE_END = 0.92;
            static const float MIN_PERIOD = 0.1;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                // x = ban kinh (0 tam, 1 mep), y = do cao tren vien, z = pha rieng cua be, w = 1 neu la vien
                float4 data : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 pivot = TransformObjectToWorld(float3(0, 0, 0));
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.data = float4(length(input.positionOS.xz) / max(_Radius, 1e-4), input.uv.y, frac(pivot.x * PHASE_X + pivot.z * PHASE_Z), input.uv.x);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float r = input.data.x;
                float h = input.data.y;
                float phase = input.data.z;

                float breath = 0.5 + 0.5 * cos((_Time.y / max(_PulsePeriod, MIN_PERIOD) + phase) * TWO_PI);
                half pulse = 1.0 - _PulseAmount * breath;

                half alpha;
                if (input.data.w > 0.5)
                {
                    // Vien: dam o chan, tan dan len tren nhu hoi sang bay len
                    half fade = 1.0 - h;
                    alpha = _WallAlpha * fade * fade;
                }
                else
                {
                    half rimStart = 1.0 - _RimWidth;
                    half rim = smoothstep(rimStart - _RimWidth * 0.5, rimStart + _RimWidth * 0.5, r) * (1.0 - smoothstep(0.97, 1.0, r));
                    half fill = _FillAlpha * smoothstep(0.0, rimStart, r);

                    // Gon song loang tu tam ra mep roi mo dan: goi y "dung vao day" ma khong chop nhay
                    float ripplePos = frac(_Time.y / max(_RipplePeriod, MIN_PERIOD) + phase) * RIPPLE_END;
                    float d = (r - ripplePos) / RIPPLE_WIDTH;
                    half ripple = _RippleAlpha * exp(-d * d) * (1.0 - ripplePos / RIPPLE_END);

                    alpha = rim * _RimAlpha + fill + ripple;
                }

                alpha = saturate(alpha * pulse);
                return half4(_Color.rgb * alpha, alpha * (1.0 - _Additive));
            }
            ENDHLSL
        }
    }
}
