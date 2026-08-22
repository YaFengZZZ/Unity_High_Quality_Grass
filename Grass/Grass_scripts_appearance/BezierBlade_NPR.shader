Shader "Addition/Grass/Grass_scripts_appearance/BezierBlade_NBR"
{
    Properties
    {
        [Header(Shape)]
        _Height              ("Height"      , Float)                     = 1       // 草叶长度
        _Tilt                ("Tilt"        , Range(0.0, 1.0))           = 0.8     // 草叶倾斜度
        _BladeWidth          ("BladeWidth"  , Float)                     = 0.08    // 草叶底部宽度
        _TaperAmount         ("Taper Amount", Float)                     = 0.65    // 草叶从底部到顶部的收缩量
        _CurvedNormalAmount  ("Curved Normal Amount", Range(0, 5))       = 1       // 法线偏移量
        _p1Offset            ("p1Offset"    , Float)                     = 0.2
        _p2Offset            ("p2Offset"    , Float)                     = 0.3

        [Header(Shading)]
        _TopColor           ("顶部颜色"   , Color)           = (.25, .5, .5, 1)
        _BottomColor        ("底部颜色", Color)              = (.25, .5, .5, 1)
        _MidCol             ("中间色", Color)                = (0.8, 0.6, 0.6, 1)
        _DarkCol            ("阴影颜色", Color)              = (0.4, 0.3, 0.4, 1)
        _Step1              ("分界1", Range(0, 1))           = 0.6
        _Step2              ("分界2", Range(0, 1))           = 0.3
        _Feather            ("阴影硬度", Range(0.001, 0.5))  = 0.02
        _SpecularPow        ("高光次幂", Range(1, 256))      = 32
        _SpecFeather        ("高光硬度", Range(0.001, 1.0))  = 0.01
        _SpecularInt        ("高光强度", Range(0, 1))        = 0.5

        [Header(Wind Animation)]
        _WaveAmplitude      ("Wave Amplitude", Float) = 1                            // 摆动幅度
        _WaveSpeed          ("Wave Speed", Float) = 1                                // 摆动速度
        _SinOffsetRange     ("Phase Variation", Range(0, 10)) = 0.3                  // 相位差异
        _PushTipForward     ("Push Tip Forward", Range(0, 2)) = 0                    // 草尖前压量

        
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
            Name "GrassBlade_NPR"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off

            // 不参与深度描边
            Stencil
            {
                Ref 64
                ReadMask 64
                WriteMask 64
                Comp Always
                Pass Replace
                Fail Keep
                ZFail Keep
            }
         
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag

            // 灯光宏定义
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile _ _FORWARD_PLUS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"      // 引入URP光照库
            #include "Grass_bezier.hlsl"                                                              // 引入Bezier曲线计算的HLSL文件

            // 声明参数
            CBUFFER_START(UnityPerMaterial)
            // Shape
            float _Height;
            float _Tilt;
            float _BladeWidth;
            float _TaperAmount;
            float _CurvedNormalAmount;
            float _p1Offset;
            float _p2Offset;
            // Shading
            half3 _TopColor;
            half3 _BottomColor;
            half3 _MidCol;
            half3 _DarkCol;
            half _Step1;
            half _Step2;
            half _Feather;
            half _SpecularPow;
            half _SpecularInt;
            half _SpecFeather;
            // 草叶
            float _WaveAmplitude;
            float _WaveSpeed;
            float _SinOffsetRange;
            float _PushTipForward;
            CBUFFER_END

            // 定义草叶结构体
            struct GrassBlade
            {
                float3 position;
                float rotAngle;
                float hash;
                float height;
                float width;
                float tilt;
                float bend;
                float3 surfaceNorm;
                float windForce;
                float sideBend;
            };

            // Buffer引入
            StructuredBuffer<GrassBlade> _GrassBlades;  // 位置
            StructuredBuffer<int> Triangles;            // 三角形索引
            StructuredBuffer<float4> Colors;            // 顶点色
            StructuredBuffer<float2> Uvs;               // UV坐标

            // 顶点输入
            struct VertexInput
            {
                uint vertexID : SV_VertexID;
                uint instanceID : SV_InstanceID;
            };

            // 顶点输出
            struct VertexOutput
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normal      : TEXCOORD1;
                float3 curvenormal : TEXCOORD2;
                float2 uv0         : TEXCOORD3;
                float  t           : TEXCOORD4;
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

            void GetP1P2P3(float3 p0, inout float3 p3, float bend, float hash, float windForce, float phase, out float3 p1, out float3 p2)
            {
                p1 = lerp(p0, p3, 0.33);
                p2 = lerp(p0, p3, 0.66);

                float3 bladeDir = normalize(p3 - p0);
                float3 bezCtrlOffsetDir = normalize(cross(bladeDir, float3(0,0,1)));

                p1 += bezCtrlOffsetDir * bend * _p1Offset;
                p2 += bezCtrlOffsetDir * bend * _p2Offset;

                // p2(草中间)随时间波动, 幅度受 windForce 控制
                float p2WindEffect = sin(phase + 0.66 * 2 * 3.14159 * _SinOffsetRange) * windForce;
                p2WindEffect *= 0.66 * _WaveAmplitude;

                // p3(草尖)随时间波动 + 前压
                float p3WindEffect = sin(phase + 1.0 * 2  * 3.14159 * _SinOffsetRange) * windForce + _PushTipForward * (1.5 - bend);
                p3WindEffect *= _WaveAmplitude;

                p2 += bezCtrlOffsetDir * p2WindEffect;
                p3 += bezCtrlOffsetDir * p3WindEffect;
            }

            // 罗德里格斯旋转公式
            // 绕任意轴旋转的3x3矩阵(Rodrigues公式)
            float3x3 RotAxis3x3(float angle, float3 axis)
            {
                axis = normalize(axis);

                float s, c;
                sincos(angle, s, c);

                float t = 1.0 - c;

                float x = axis.x;
                float y = axis.y;
                float z = axis.z;

                float xy = x * y;
                float xz = x * z;
                float yz = y * z;
                float xs = x * s;
                float ys = y * s;
                float zs = z * s;

                float m00 = t * x * x + c;
                float m01 = t * xy - zs;
                float m02 = t * xz + ys;

                float m10 = t * xy + zs;
                float m11 = t * y * y + c;
                float m12 = t * yz - xs;

                float m20 = t * xz - ys;
                float m21 = t * yz + xs;
                float m22 = t * z * z + c;

                return float3x3(
                    m00, m01, m02,
                    m10, m11, m12,
                    m20, m21, m22
                );
            }

            // 顶点着色器
            VertexOutput vert (VertexInput v)
            {
                VertexOutput o;

                // 读取这株草的所有数据(14字段)
                GrassBlade blade = _GrassBlades[v.instanceID];
                float bend   = blade.bend;
                float height = blade.height;
                float tilt   = blade.tilt;
                float hash = blade.hash;
                float windForce = blade.windForce;

                // 使用ID查询组装顶点数据
                int positionIndex = Triangles[v.vertexID];        // 顶点号
                float4 vertColor  = Colors[positionIndex];        // 顶点的 t 和 side
                float2 uv0        = Uvs[positionIndex];           // UV
                float t = vertColor.r;                            // 高度

                // 计算Bezier曲线的控制点
                float3 p0 = GetP0();
                // 计算整体相位
                float phase = _Time.y * _WaveSpeed +  dot(blade.position.xz, float2(1.0, 0.7)) * 0.15 + hash * 0.2;
                // 每株草控制点
                float3 p1 = float3(0, 0, 0);
                float3 p2 = float3(0, 0, 0);
                float3 p3 = GetP3(height, tilt);
                GetP1P2P3(p0, p3, bend, hash, windForce, phase, p1, p2);   // 新参数

               
                // 计算草叶形状
                float3 centerPos = CubicBezier(p0, p1, p2, p3, t);

                float width = blade.width * (1 - _TaperAmount * t);
                float side = vertColor.g * 2 - 1;                           // g通道从草叶的左到右 0到1的插值



                // 法线计算
                float3 tangent = CubicBezierTangent(p0, p1, p2, p3, t);
                float3 normal = normalize(cross(tangent, float3(0,0,1)));
                // 法线偏移量
                float3 curvenormal = normal;
                curvenormal.z += side * _CurvedNormalAmount;
                curvenormal = normalize(curvenormal);

                // 旋转
                float angle = blade.rotAngle;
                float sideBend = blade.sideBend;

                float3x3 rotMat  = RotAxis3x3(-angle, float3(0, 1, 0));        // 绕Y旋转到朝向
                float3x3 sideRot = RotAxis3x3(sideBend, normalize(tangent));   // 绕切线侧弯

                float3 vertexPos = centerPos + float3(0, 0, side * width);     // 获取两侧顶点位置
                vertexPos -= centerPos;
                normal    = mul(sideRot, normal);
                curvenormal = mul(sideRot, curvenormal);
                vertexPos  = mul(sideRot, vertexPos);    // 先侧弯

                vertexPos  = vertexPos + centerPos;      // 还原

                normal    = mul(rotMat, normal);
                curvenormal = mul(rotMat, curvenormal);
                vertexPos  = mul(rotMat, vertexPos);     // 2.再绕Y旋转

                // 顶点世界位置 = 草的位置 + 叶片局部形状
                float3 worldPos = blade.position + vertexPos;

                // 空间转换与传递
                o.positionWS  = worldPos;
                o.positionCS  = TransformWorldToHClip(worldPos);
                o.normal = normalize(normal);
                o.curvenormal = normalize(curvenormal);
                o.uv0         = uv0;
                o.t           = t;

                return o;
            }

            // 片元着色器
            half4 frag (VertexOutput i, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                // 灯光信息
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));

                // 向量准备
                float3 nDir = isFrontFace ? normalize(i.curvenormal) : -reflect(-normalize(i.curvenormal), normalize(i.normal));    // 计算法线
                float3 vDirWS = normalize(GetCameraPositionWS() - i.positionWS);                                                    // 视线方向
                float3 lDirWS = normalize(mainLight.direction);                                                                     // 主光源方向
                float3 rDir = reflect(-lDirWS, nDir);                                                                               // 光反射方向

                // 准备中间量
                float nDotL = dot(nDir, lDirWS);
                float vDotr = max(dot(vDirWS, rDir), 0.0);
                float vdotn = max(dot(nDir, vDirWS), 0.0);

                // 光照计算
                float halfLambert = (nDotL * 0.5) + 0.5;                                                                           // 半兰伯特
                float directlight = halfLambert * mainLight.shadowAttenuation * mainLight.distanceAttenuation;                     // 直接光照
                half maskLight = smoothstep(_Step1 - _Feather, _Step1 + _Feather, directlight);                                    // 亮部遮罩
                half maskMid = smoothstep(_Step2 - _Feather, _Step2 + _Feather, directlight);                                      // 过渡遮罩
                maskLight *= mainLight.shadowAttenuation;                                                                          // 亮部受阴影调制
                maskMid *= mainLight.shadowAttenuation;                                                                            // 过渡受阴影调制
                half3 rampColor = _DarkCol;                                                                                        // 暗部颜色
                rampColor = lerp(rampColor, _MidCol, maskMid);                                                                     // 过渡颜色
                rampColor = lerp(rampColor, lerp(_BottomColor, _TopColor, i.t), maskLight);                                        // 亮部颜色
                rampColor *= mainLight.color;                                                                                      // 主光颜色

                // 高光计算
                half specRamp = pow(vDotr, _SpecularPow);
                half specMask = smoothstep(0.0, _SpecFeather, specRamp);                                                           // 高光硬度
                half3 specularlight = specMask * mainLight.color * _SpecularInt;

                // 光照组合
                half3 FinalRGB = (rampColor + specularlight);
                return half4(FinalRGB, 1.0);
            }
            ENDHLSL
        }
    }
}
