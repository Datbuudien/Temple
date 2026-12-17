// Ngon lua nen / dom do dau nhang tren ban tho: tu ve bang toan hoc, khong can texture, cong mau vao nhung gi phia sau.
// Luoi la 1 quad nam yen (uv -1..1), shader dung no thanh mat phang dung thang quay ve nguoi xem, tam = goc object (dau bac nen).
// Do sang chung doc tu _AltarFire (AltarFireController); moi ngon len lech nhau theo vi tri nhu co nguoi di thap tung cay.
Shader "DenMau/Environment/Altar Flame"
{
    Properties
    {
        _CoreColor ("Core Color", Color) = (1, 0.93, 0.7, 1)
        _EdgeColor ("Edge Color", Color) = (1, 0.38, 0.06, 1)
        _HaloColor ("Halo Color", Color) = (1, 0.42, 0.1, 1)
        _FlameWidth ("Flame Half Width (m)", Float) = 0.012
        _FlameHeight ("Flame Height (m)", Float) = 0.06
        _HaloRadius ("Halo Radius (m)", Float) = 0.12
        _HaloStrength ("Halo Strength", Range(0, 2)) = 0.4
        _Intensity ("Flame Intensity", Range(0, 3)) = 1.4
        _FlickerSpeed ("Flicker Speed", Float) = 9
        _Flicker ("Flicker Amount", Range(0, 1)) = 0.35
    }

    SubShader
    {
        // DisableBatching: can goc object that de dung quad va tinh pha cua tung ngon
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }

        Pass
        {
            Name "AltarFlame"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _EdgeColor;
                half4 _HaloColor;
                float _FlameWidth;
                float _FlameHeight;
                float _HaloRadius;
                half _HaloStrength;
                half _Intensity;
                float _FlickerSpeed;
                half _Flicker;
            CBUFFER_END

            // 0 = ban ngay, 1 = da thap het. Bien chung, AltarFireController dat
            float _AltarFire;

            // Phai khop voi hang so trong AltarFireController (den that cua cap nen len cung luc voi ngon lua)
            static const float PHASE_X = 1.37;
            static const float PHASE_Z = 2.11;
            static const float MAX_START = 0.7;
            static const float FADE_LENGTH = 0.3;
            // Keo quad ve phia nguoi xem de dau bac nen khong cat mat nua duoi quang sang
            static const float PULL = 0.03;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                // xy = toa do (m) so voi dau bac tren mat phang lua, z = muc sang cua ngon nay, w = pha lung lay rieng
                float4 local : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 pivot = TransformObjectToWorld(float3(0, 0, 0));
                float start = frac(pivot.x * PHASE_X + pivot.z * PHASE_Z) * MAX_START;
                float level = smoothstep(0.0, 1.0, saturate((_AltarFire - start) / FADE_LENGTH));

                // Quay quanh truc dung: ngon lua luon thang dung du nhin tu tren xuong
                float3 toCamera = GetCameraPositionWS() - pivot;
                float3 flat = float3(toCamera.x, 0, toCamera.z);
                float3 right = normalize(cross(float3(0, 1, 0), flat + float3(1e-4, 0, 0)));
                float centerY = _FlameHeight * 0.5;
                float2 local = input.uv * _HaloRadius + float2(0, centerY);

                float3 positionWS = pivot + right * local.x + float3(0, local.y, 0) + normalize(toCamera) * PULL;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.local = float4(local, level, frac(pivot.x * 12.9898 + pivot.z * 78.233) * TWO_PI); // TWO_PI co san trong URP Core
                return output;
            }

            // Nhieu re bang tong vai song sin lech tan so: du "song" ma khong can texture
            float Wobble(float t)
            {
                return sin(t) * 0.5 + sin(t * 2.31 + 1.7) * 0.3 + sin(t * 5.73 + 0.4) * 0.2;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float level = input.local.z;
                float t = _Time.y * _FlickerSpeed + input.local.w;
                float stretch = Wobble(t);
                float sway = Wobble(t * 0.73 + 2.1);

                float height = max(_FlameHeight * level * (1.0 + stretch * _Flicker * 0.5), 1e-4);
                float halfWidth = max(_FlameWidth * level, 1e-5);
                float2 q = input.local.xy;
                float along = q.y / height;
                // Chop lua lac manh, chan lua dung yen nhu lua that
                float x = q.x - sway * _Flicker * halfWidth * along * along;

                // Hinh giot nuoc: day tron, rong nhat o 1/4 duoi, nhon dan len dinh
                float profile = halfWidth * sqrt(saturate(along * 4.0)) * pow(saturate(1.0 - along), 0.7);
                float distanceToAxis = abs(x) / max(profile, 1e-5);
                float inside = step(0.0, along) * step(along, 1.0);
                float mask = saturate((1.0 - distanceToAxis) * 3.0) * inside;
                float core = saturate(1.0 - distanceToAxis * 1.6) * saturate(1.0 - along * 1.3);
                half3 flame = lerp(_EdgeColor.rgb, _CoreColor.rgb, core) * (mask * _Intensity);

                float r = length(q - float2(0, height * 0.4)) / _HaloRadius;
                float halo = pow(saturate(1.0 - r), 3.0) * _HaloStrength * level * (0.85 + 0.15 * stretch);
                return half4(flame + _HaloColor.rgb * halo, 1);
            }
            ENDHLSL
        }
    }
}
