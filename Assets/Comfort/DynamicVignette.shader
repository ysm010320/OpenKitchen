// 화면 가장자리를 어둡게 덮는 비네팅입니다. (VR 멀미 완화용)
// 카메라 앞에 놓인 사각형이 클립 공간 전체(양쪽 눈의 화면 전체)를 덮도록 그려서,
// 사각형의 위치와 크기에 상관없이 항상 시야 가장자리에 같은 모양으로 나타납니다.
// _Aperture 보다 바깥쪽부터 어두워지고, 값이 클수록 비네팅이 약해집니다. (1.5 이상이면 보이지 않음)
Shader "Hidden/Comfort/DynamicVignette"
{
    Properties
    {
        _Aperture ("Aperture", Float) = 1.7
        _Feather ("Feather", Float) = 0.35
        _Color ("Color", Color) = (0, 0, 0, 1)
        // xy: 중심(0~1), z: 가로 보정(가로/세로 비율), w: 사용 안 함
        _Center ("Center", Vector) = (0.5, 0.5, 1, 0)
        // 0: 가장자리를 검은색으로 덮음 / 1: 가장자리를 투명하게 비워 패스스루(현실)가 보이게 함
        _PassthroughMode ("Passthrough Mode", Float) = 0
        // 색(RGB)과 알파(A)의 혼합 방식을 따로 지정합니다.
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend (RGB)", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (RGB)", Float) = 10
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlendA ("Src Blend (Alpha)", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlendA ("Dst Blend (Alpha)", Float) = 10
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Overlay"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "DynamicVignette"
            ZWrite Off
            ZTest Always
            Cull Off
            // 검은색 모드
            //   색: SrcAlpha / OneMinusSrcAlpha (검은색을 덮음)
            //   알파: One / OneMinusSrcAlpha → 기존 알파가 1이면 결과도 항상 1로 유지됩니다.
            //         알파가 1보다 낮아지면 헤드셋이 그 부분을 투명하게 보고 뒤의 패스스루(현실)를 비추기 때문입니다.
            // 패스스루 모드: Zero / SrcAlpha → 기존 화면 값에 (1 - 비네팅)을 곱해 가장자리를 색과 알파 모두 0으로 만듭니다.
            Blend [_SrcBlend] [_DstBlend], [_SrcBlendA] [_DstBlendA]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                float _Aperture;
                float _Feather;
                half4 _Color;
                float4 _Center;
                float _PassthroughMode;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                // 메시 위치를 쓰지 않고 uv 로 클립 공간 전체를 직접 덮습니다.
                output.positionCS = float4(input.uv * 2.0 - 1.0, 0.0, 1.0);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = (input.uv - _Center.xy) * 2.0;
                p.x *= _Center.z;
                float r = length(p);

                float edge = smoothstep(_Aperture, _Aperture + max(_Feather, 0.001), r);

                if (_PassthroughMode > 0.5)
                {
                    // 중심은 1(그대로), 가장자리는 0(비움)
                    return half4(0.0, 0.0, 0.0, 1.0 - edge);
                }

                return half4(_Color.rgb, edge * _Color.a);
            }
            ENDHLSL
        }
    }
}
