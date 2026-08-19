Shader "Addition/Grass/Grass_scripts/BezierBlade"
{
    Properties
    {
        [Header(Shape)]
        _Height      ("Height"      , Float)                     = 1    // 草叶长度
        _Tilt        ("Tilt"        , Range(0.0, 1.0))           = 0.9  // 草叶倾斜度
        _BladeWidth  ("BladeWidth"  , Float)                     = 0.1  // 草叶底部宽度
        _TaperAmount ("Taper Amount", Float)                     = 0    // 草叶从底部到顶部的收缩量
        _CurvedNormalAmount("Curved Normal Amount", Range(0, 5)) = 1    // 法线偏移量
        _p1Offset    ("p1Offset"    , Float)                     = 1
        _p2Offset    ("p2Offset"    , Float)                     = 1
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
            Name "GrassBlade"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
         
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"      // 引入URP光照库
            #include "Grass_bezier.hlsl"                                                              // 引入Bezier曲线计算的HLSL文件

            // 声明参数
            CBUFFER_START(UnityPerMaterial)
            float _Height;
            float _Tilt;
            float _BladeWidth;
            float _TaperAmount;
            float _CurvedNormalAmount;
            float _p1Offset;
            float _p2Offset;
            CBUFFER_END

            // 顶点输入
            struct VertexInput
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv0        : TEXCOORD0;
            };

            // 顶点输出
            struct VertexOutput
            {
                float4 positionCS : SV_POSITION;
                float3 normal     : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            // 计算Bezier曲线的控制点函数
            float3 GetP0()
            {
                return float3(0,0,0);                                                   // 草根位置，原点
            }
            
            float3 GetP3(float height, float tilt)                                      // 草尖位置 x为长度*倾斜度 y为直角三角形公式开根
            {
                float p3y = tilt * height;
                float p3x = sqrt(height * height - p3y * p3y);
                return float3(-p3x, p3y, 0);
            }

            void GetP1P2(float3 p0, float3 p3, out float3 p1, out float3 p2)            // 根据p1p3三分点，叉乘获取垂直方向，移动量就是_p1Offset和_p2Offset
            {
                p1 = lerp(p0, p3, 0.33);
                p2 = lerp(p0, p3, 0.66);

                float3 bladeDir = normalize(p3 - p0);
                float3 bezCtrlOffsetDir = normalize(cross(bladeDir, float3(0,0,1)));

                p1 += bezCtrlOffsetDir * _p1Offset;
                p2 += bezCtrlOffsetDir * _p2Offset;
            }


            // 顶点着色器
            VertexOutput vert (VertexInput v)
            {
                VertexOutput o;
                // 计算Bezier曲线的控制点
                float3 p0 = GetP0();
                float3 p3 = GetP3(_Height, _Tilt);
                float3 p1 = float3(0,0,0);
                float3 p2 = float3(0,0,0);
                GetP1P2(p0, p3, p1, p2);

                // 计算草叶形状
                float t = v.color.r;                                        // r通道从草根到草尖   0-1的插值
                float3 centerPos = CubicBezier(p0, p1, p2, p3, t);

                float width = _BladeWidth * (1 - _TaperAmount * t);
                float side = v.color.g * 2 - 1;                             // g通道从草叶的左到右 0到1的插值
                float3 vertexPos = centerPos + float3(0, 0, side * width);  // 获取两侧顶点位置

                // 法线计算
                float3 tangent = CubicBezierTangent(p0, p1, p2, p3, t);
                float3 normal = normalize(cross(tangent, float3(0,0,1)));
                // 法线偏移量
                float3 curvedNormal = normal;
                curvedNormal.z += side * _CurvedNormalAmount;
                curvedNormal = normalize(curvedNormal);

                // 计算世界空间位置
                o.positionWS = TransformObjectToWorld(vertexPos);
                o.positionCS = TransformObjectToHClip(vertexPos);
                o.normal     = TransformObjectToWorldNormal(curvedNormal);

                return o;
            }

            // 片元着色器
            half4 frag (VertexOutput i) : SV_Target
            {
                // 向量准备
                Light mainLight = GetMainLight();
                float3 nDir = normalize(i.normal);
                float3 lDir = normalize(mainLight.direction);
                float3 vDir = normalize(GetCameraPositionWS() - i.positionWS);
                float3 hDir = normalize(lDir + vDir);

                // 点积模型
                float nDotl = saturate(dot(nDir, lDir));
                float nDoth = saturate(dot(nDir, hDir));

                // 光照计算
                half3 diffuse = nDotl * mainLight.color * half3(0.0, 1.0, 0.0);
                half3 specular = pow(nDoth, 128) * mainLight.color;
                half3 ambient = SampleSH(nDir) * 0.1;

                // 光照组合
                half3 FinalRGB = diffuse + specular + ambient;
                return half4(FinalRGB, 1.0);
            }
            ENDHLSL
        }
    }
}
