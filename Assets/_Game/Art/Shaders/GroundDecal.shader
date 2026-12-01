// A decal drawn as a mesh draped over the ground (GroundDecalMeshes builds it under each DecalProjector): used on the
// tiers that run without URP's decal feature, whose screen-space decals need a depth pre-pass of the whole scene
// (about 3 ms a frame on the Galaxy A30s). The texture is the decal material's Base_Map; its alpha times the
// projector's fade factor blends it over the ground, lit like the ground (sun and sky light on an upward surface).
Shader "Game/GroundDecal"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _Fade ("Fade (the projector's fade factor)", Range(0, 1)) = 1
        _UVScaleBias ("UV scale (xy) and bias (zw)", Vector) = (1, 1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "GroundDecal"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _UVScaleBias;
                float _Fade;
            CBUFFER_END

            struct Attributes
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;      // all varyings float: half varyings arrived as garbage on scattered pixels
                float3 light : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            Varyings vert (Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                float3 wpos = TransformObjectToWorld(v.vertex.xyz);
                float3 n = TransformObjectToWorldNormal(v.normal);
                o.pos = TransformWorldToHClip(wpos);
                o.uv = v.uv * _UVScaleBias.xy + _UVScaleBias.zw;
                Light sun = GetMainLight();
                o.light = sun.color * saturate(dot(n, sun.direction)) + SampleSH(n);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 col = MixFog(tex.rgb * i.light, i.fog);
                return half4(col, tex.a * _Fade);
            }
            ENDHLSL
        }
    }
}
