Shader "Addition/Grass/Scripts/Voronoi"
{
    Properties
    {
        _NumClumpTypes ("Clump Types", Range(1, 40))    = 40
        _NumClumps     ("Clump Count", Range(1, 100))   = 2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType"     = "Opaque"
            "Queue"          = "Geometry"
        }

        Pass
        {
            Name "Voronoi"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM

            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // 声明参数
            CBUFFER_START(UnityPerMaterial)
            float _NumClumpTypes;
            float _NumClumps;
            CBUFFER_END

            struct VertexInput
            {
                float4 positionOS : POSITION;
                float2 uv0        : TEXCOORD0;
            };

            struct VertexOutput
            {
                float4 positionCS : SV_POSITION;
                float2 uv0        : TEXCOORD0;
            };

            // 哈希函数
            float2 Hash22(float2 p)
            {
                float3 a = frac(float3(p.x, p.y, p.x) * float3(123.34, 234.34, 345.65));
                a += dot(a, a + 34.45);
                return frac(float2(a.x * a.y, a.y * a.z));
            }

            // 顶点Shader
            VertexOutput vert (VertexInput v)
            {
                VertexOutput o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv0 = v.uv0; 
                return o;
            }

            // 片元Shader
            half4 frag (VertexOutput i) : SV_Target
            {
                float minDist = 100000.0;                     // 记录最近距离
                float id = 0.0;                               // 记录最近种子的类型id
                float2 clumpCentre = float2(0,0);             // 记录最近种子位置

                int clumpLimit = min(100, (int)_NumClumps);   // 限制遍历种子数

                for (int j = 1; j < clumpLimit; j++) 
                {
                    float2 jj = float2((float)j, (float)j);   // 用 j 作种子索引
                    float2 p = Hash22(jj);                    // 生成第 j 个种子的随机位置 p
                    float d = distance(p, i.uv0);             // 当前像素到种子 p 的距离

                    if (d < minDist) {                        // 如果比之前都近，更新最近种子
                        minDist = d;
                        id = fmod((float)j, _NumClumpTypes);  // 这个像素归属的类型 = j % 类型数
                        clumpCentre = p;                      // 记录种子位置
                    }
                }

                float3 FianlRGB = float3(id, clumpCentre.x, clumpCentre.y);
                return float4(FianlRGB, 1.0);
            }
            ENDHLSL
        }
    }
}