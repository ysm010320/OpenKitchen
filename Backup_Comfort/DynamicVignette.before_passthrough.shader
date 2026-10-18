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
            Blend SrcAlpha OneMinusSrcAlpha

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

                float alpha = smoothstep(_Aperture, _Aperture + max(_Feather, 0.001), r);
                return half4(_Color.rgb, alpha * _Color.a);
            }
            ENDHLSL
        }
    }
}
