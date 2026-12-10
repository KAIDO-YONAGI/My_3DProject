Shader "My_3DProject/EnemyTrackingArrow"
{
    Properties { _BaseColor ("颜色", Color) = (1, 0.025, 0.04, 1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Overlay" "RenderType"="Opaque" }
        Pass
        {
            Name "TrackingArrow"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZTest Always
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half shade = 0.62h + 0.38h * abs(dot(normalize(input.normalWS), normalize(float3(0.3, 0.5, 1))));
                return half4(_BaseColor.rgb * shade, 1);
            }
            ENDHLSL
        }
    }
}
