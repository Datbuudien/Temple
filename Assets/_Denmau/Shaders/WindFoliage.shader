// Cay dung dua theo gio. Than va la dung chung 1 cong thuc nghieng theo chieu cao nen khong bi roi nhau;
// la rung them mot chut. Toan bo tinh o vertex -> khong ton CPU
Shader "DenMau/Environment/Wind Foliage"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha Clip (leaves)", Float) = 0
        _Cutoff ("Cutoff", Range(0, 1)) = 0.5
        _ShadowCutoff ("Shadow Cutoff (leaves)", Range(0, 1)) = 0.2
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _Translucency ("Light Through Leaves", Range(0, 1)) = 0
        // 2 o duoi chi dung khi cay chua co so rieng (chua chay menu Vary Tree Sway, hoac dang o Edit Mode sau khi mo lai scene)
        _GroundHeight ("Ground Height, world Y (m)", Float) = 0
        _TreeHeight ("Tree Height (m)", Float) = 12
        _Bend ("Top Sway, 8 m tree (m)", Range(0, 1.5)) = 0.25
        _BranchSway ("Branch Sway, 8 m tree (m)", Range(0, 0.3)) = 0.03
        _Flutter ("Leaf Flutter (m)", Range(0, 0.1)) = 0
        _FlutterSpeed ("Leaf Flutter Speed (x)", Range(0, 4)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" "DisableBatching" = "True" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "WindCommon.hlsl"

        // Nhip cua cay cao REFERENCE_TREE_HEIGHT (chu ky ~9 s nghieng, ~5 s canh): nhanh hon thi ca cay nhin nhu nhun nhay.
        // Cay khac nhan them he so theo chieu cao (GetTreeSway)
        static const float LEAN_SPEED = 0.69;
        static const float BRANCH_SPEED = 1.265;
        static const float REFERENCE_TREE_HEIGHT = 8.0;
        // Nhu con lac: cay to dao cham (cay 15 m ~0.73x), cay nho nhanh hon nhung chi toi 1.3x:
        // 1.8x lam cay canh trong chau (than go, ~2 m) lac nhanh nhu co, nguoi dung che ao
        static const float MIN_SPEED_SCALE = 0.6;
        static const float MAX_SPEED_SCALE = 1.3;
        // Bien do (m) ty le voi chieu cao: cay 2 m chi con 1/4 cay 8 m
        static const float MIN_SWAY_SCALE = 0.2;
        static const float MAX_SWAY_SCALE = 1.5;
        // Phai khop TreeSwayVariationMenu: bit 0-7 pha, 8-19 chieu cao, 20-31 goc cay Y (lech BASE_OFFSET), moi buoc 5 cm
        static const float SWAY_DATA_UNIT = 0.05;
        static const float SWAY_DATA_BASE_OFFSET = 2048.0;
        static const float SWAY_DATA_PHASE_STEPS = 256.0;
        static const float FLUTTER_SPEED = 8.855;
        // La rung theo tung khuc ~40 cm (truoc ~1.3 m): song dai chay doc canh / than nam chung vat lieu voi la
        // (canhla, THANLA...) lam canh uon nhu con ran. Khuc ngan + bien do nho thi chi con la lap lanh
        static const float3 FLUTTER_WAVE = float3(17.3, 13.1, 15.7);
        // Doc theo than / canh (truc Y) gan nhu cung pha: ca khuc than dich cung luc, khong uon chu S
        static const float3 BRANCH_WAVE = float3(1.3, 0.2, 1.1);
        // La chi rung tu 45% chieu cao cay tro len, du tu 75%: than go nam chung vat lieu voi la (THANLA cua cay 6) dung yen
        static const float FLUTTER_START = 0.45;
        static const float FLUTTER_FULL = 0.75;
        // Ngon cay chu yeu nghieng giu theo gio (phan co dinh), chi dao nhe quanh do
        static const float LEAN_STEADY = 0.7;
        static const float LEAN_WAVE = 0.3;
        // Xem ShadeDiffuse: tam la nang 15 cm khi tra bong, bong mat troi tren la con 75%
        static const float LEAF_SHADOW_LIFT = 0.15;
        static const half LEAF_SELF_SHADOW = 0.75;

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;
            half _ShadowCutoff;
            half _Translucency;
            float _GroundHeight;
            float _TreeHeight;
            float _Bend;
            float _BranchSway;
            float _Flutter;
            float _FlutterSpeed;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct TreeSway
        {
            float groundY;
            float height;
            float phase;
            float speedScale;
            float swayScale;
        };

        // So rieng cua tung cay do TreeSwayVariation dat vao Renderer Shader User Value: moi renderer (than, la, moi muc LOD)
        // cua cung 1 cay mang cung 1 so nen van lech y het nhau. 0 = chua dat -> dung thong so chung cua material
        TreeSway GetTreeSway()
        {
            TreeSway tree;
            uint packed = unity_RendererUserValue;
            if (packed == 0u)
            {
                tree.groundY = _GroundHeight;
                tree.height = _TreeHeight;
                tree.phase = 0.0;
                tree.speedScale = 1.0;
                tree.swayScale = 1.0;
                return tree;
            }

            tree.phase = float(packed & 0xFFu) * (TWO_PI / SWAY_DATA_PHASE_STEPS);
            tree.height = max(float((packed >> 8) & 0xFFFu), 1.0) * SWAY_DATA_UNIT;
            tree.groundY = (float((packed >> 20) & 0xFFFu) - SWAY_DATA_BASE_OFFSET) * SWAY_DATA_UNIT;
            tree.speedScale = clamp(sqrt(REFERENCE_TREE_HEIGHT / tree.height), MIN_SPEED_SCALE, MAX_SPEED_SCALE);
            tree.swayScale = clamp(tree.height / REFERENCE_TREE_HEIGHT, MIN_SWAY_SCALE, MAX_SWAY_SCALE);
            return tree;
        }

        // Chi dua vao vi tri the gioi + so rieng cua cay: than, la va cac ban LOD cua 1 cay la nhung mesh khac goc nhau,
        // diem trung nhau phai lech y het nhau thi cay moi khong bi tach roi
        float3 GetSwayingPositionWS(float3 positionOS)
        {
            float3 positionWS = TransformObjectToWorld(positionOS);
            TreeSway tree = GetTreeSway();
            float phase = dot(positionWS.xz, float2(0.07, 0.13)) + tree.phase;
            float gust = GetWindGust(positionWS);

            // Goc cay dung yen, ngon nghieng nhieu nhat
            float height = saturate((positionWS.y - tree.groundY) / tree.height);
            float bendShape = height * height * tree.swayScale;
            float leanWave = sin(_Time.y * LEAN_SPEED * tree.speedScale + phase);
            float lean = bendShape * _Bend * gust * (LEAN_STEADY + LEAN_WAVE * leanWave);
            // Canh lac ngang, vuong goc huong gio. Khong day len xuong: ban cu cong y cho ca tan cay nen nhin nhu ca cay nhun.
            // Pha doi theo tung khuc vai met de cac canh khong cung nhip voi than
            float branchWave = sin(_Time.y * BRANCH_SPEED * tree.speedScale + tree.phase + dot(positionWS, BRANCH_WAVE));
            float branch = bendShape * _BranchSway * gust * branchWave;
            float flutterMask = smoothstep(FLUTTER_START, FLUTTER_FULL, height);
            float flutter = _Flutter * flutterMask * gust * sin(_Time.y * FLUTTER_SPEED * _FlutterSpeed + dot(positionWS, FLUTTER_WAVE));
            float3 acrossWind = float3(-WIND_DIRECTION.z, 0, WIND_DIRECTION.x);

            positionWS += WIND_DIRECTION * (lean + flutter) + acrossWind * branch;
            positionWS.y += flutter * 0.6;
            return positionWS;
        }

        void ClipLeaves(float2 uv)
        {
        #if defined(_ALPHATEST_ON)
            clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a - _Cutoff);
        #endif
        }

        // Shadow map nhin la tu rat xa nen lay mip rat nho, alpha bi trung binh -> voi nguong thuong la mat het hoac
        // con lai vai o vuong roi rac (bong thanh cham lom dom). Nguong thap hon cho bong lien thanh tung tan la
        void ClipLeafShadow(float2 uv)
        {
        #if defined(_ALPHATEST_ON)
            clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a - _ShadowCutoff);
        #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            // Quest (XR mobile) dung nhanh tinh: URP bat _SHADOWS_SOFT_LOW chu khong bat _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = GetSwayingPositionWS(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
            #if defined(_ALPHATEST_ON)
                clip(albedo.a - _Cutoff);
            #endif
                half3 normalWS = normalize(input.normalWS) * (isFrontFace ? 1.0 : -1.0);
            #if defined(_ALPHATEST_ON)
                half3 color = ShadeDiffuse(albedo.rgb, input.positionWS, input.positionCS, normalWS, _Translucency,
                    LEAF_SHADOW_LIFT, LEAF_SELF_SHADOW);
            #else
                half3 color = ShadeDiffuse(albedo.rgb, input.positionWS, input.positionCS, normalWS, _Translucency, 0.0, 1.0);
            #endif
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            // Ca fragment cung can: bong den cot giu nguong cat cu, chi bong mat troi dung nguong thap
            #pragma multi_compile _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = GetSwayingPositionWS(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = GetShadowPositionCS(positionWS, normalWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                ClipLeaves(input.uv);
            #else
                ClipLeafShadow(input.uv);
            #endif
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformWorldToHClip(GetSwayingPositionWS(input.positionOS.xyz));
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                ClipLeaves(input.uv);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
