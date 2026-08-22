Shader "Addition/Grass/Grass_scripts_appearance/BezierBlade_PBR"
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
        _TopColor           ("Top Color"   , Color)                     = (.25, .5, .5, 1)
        _BottomColor        ("Bottom Color", Color)                     = (.25, .5, .5, 1)
        _BaseColTex         ("BaseColTex  ", 2D)                        = "white" {}         // 草叶颜色贴图
        _SmoothTex          ("_SmoothTex"  , 2D)                        = "white" {}         // 草叶光滑度贴图

        [Header(Wind Animation)]
        _WaveAmplitude      ("Wave Amplitude", Float) = 1                            // 摆动幅度
        _WaveSpeed          ("Wave Speed", Float) = 1                                // 摆动速度
        _SinOffsetRange     ("Phase Variation", Range(0, 10)) = 0.3                  // 相位差异
        _PushTipForward     ("Push Tip Forward", Range(0, 2)) = 0                    // 草尖前压量

        [Header(Distance Color)]
        _DistanceColor        ("Distance Color", Color)       = (0.45, 0.55, 0.35, 1)
        _DistanceColorStart   ("Distance Color Start", Float) = 25
        _DistanceColorEnd     ("Distance Color End", Float)   = 70
        _DistanceColorStrength("Distance Color Strength", Range(0, 1)) = 0.6

        [Header(Interaction)]
        _InteractionStrength  ("Interaction Strength", Range(0, 2)) = 1.0            // 互动强度系数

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
            Name "GrassBlade_PBR"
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
            float4 _TopColor;
            float4 _BottomColor;
            // 草叶
            float _WaveAmplitude;
            float _WaveSpeed;
            float _SinOffsetRange;
            float _PushTipForward;
            // 远景
            float4 _DistanceColor;
            float _DistanceColorStart;
            float _DistanceColorEnd;
            float _DistanceColorStrength;
            // 互动
            float _InteractionStrength;
            CBUFFER_END

            // 贴图采样
            TEXTURE2D(_BaseColTex);
            SAMPLER(sampler_BaseColTex);
            TEXTURE2D(_SmoothTex);
            SAMPLER(sampler_SmoothTex);

            // 互动系统全局参数
            TEXTURE2D(_GrassInteractionRT);                  // 互动轨迹纹理
            SAMPLER(sampler_GrassInteractionRT);             // 采样器
            float2 _GrassWorldCenter;                        // 草场中心
            float2 _GrassWorldSize;                          // 草场尺寸
            struct GrassInteractorData
            {
                float4 positionRadius;
                float4 parameters;
            };
            StructuredBuffer<GrassInteractorData> _GrassInteractors;    // 即时 Interactor 数据
            int _GrassInteractorCount;                                  // 即时 Interactor 数量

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

            // 互动参数获取函数
            float3 GetGrassInteractionBend(float3 worldPos)
            {
                // 采样历史互动轨迹（先判 UV 范围，越界不采样）
                float4 trail = float4(0, 0, 0, 0);
                float2 interactionUV = (worldPos.xz - _GrassWorldCenter) / max(_GrassWorldSize, float2(0.0001, 0.0001)) + 0.5;

                if (all(interactionUV >= 0) && all(interactionUV <= 1))
                {
                    trail = SAMPLE_TEXTURE2D_LOD(_GrassInteractionRT, sampler_GrassInteractionRT, interactionUV, 0);
                }

                // 解码 RT：R/G 是方向（存为 -1~1），B 是强度，A 是倒伏程度
                float2 trailDirection = trail.rg * 2 - 1;     // 解码回 -1~1
                float2 trailBend = trailDirection * trail.b;  // 方向 × 强度
                float trailFlatten = trail.a;                 // 倒伏程度

                // 计算当前互动物体的实时排斥（只用 XZ 平面）
                float2 immediateBend = float2(0, 0);
                for (int i = 0; i < _GrassInteractorCount; i++)
                {
                    float3 interactorPosition = _GrassInteractors[i].positionRadius.xyz;
                    float radius = max(_GrassInteractors[i].positionRadius.w, 0.0001);
                    float strength = _GrassInteractors[i].parameters.x;
                    float bendAmount = _GrassInteractors[i].parameters.y;

                    float2 delta = worldPos.xz - interactorPosition.xz;
                    float distanceToInteractor = length(delta);

                    if (distanceToInteractor < radius)
                    {
                        float2 awayDirection = delta / max(distanceToInteractor, 0.0001);
                        float falloff = 1 - distanceToInteractor / radius;
                        immediateBend += awayDirection * falloff * strength * bendAmount;
                    }
                }

                // ③ 合并即时互动和历史轨迹，限制总强度
                float2 totalBend = immediateBend + trailBend;
                float totalBendLength = length(totalBend);
                if (totalBendLength > 1)
                {
                    totalBend /= totalBendLength;
                }

                // 返回：XZ 是水平弯曲方向，Y 是倒伏程度（向下）
                return float3(totalBend.x, saturate(trailFlatten), totalBend.y);
            }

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
                float originalDistanceToRoot = length(worldPos - blade.position);                              // 记录互动前顶点到草根的长度

                // 互动位移计算
                float3 interactionBend = GetGrassInteractionBend(blade.position);
                float bendWeight = t * t;                                                                    // 根部为 0，尖端最大
                worldPos.xz += interactionBend.xz * blade.height * bendWeight * _InteractionStrength;        // 水平方向弯曲
                worldPos.y -= interactionBend.y * blade.height * bendWeight * 0.3 * _InteractionStrength;    // 倒伏向下压
                float3 interactionOffset = worldPos - blade.position;
                float interactionDistanceToRoot = length(interactionOffset);
                if (interactionDistanceToRoot > originalDistanceToRoot) worldPos = blade.position + interactionOffset / max(interactionDistanceToRoot, 0.0001) * originalDistanceToRoot; // 限制互动后长度不超过原长度


                // 空间转换与传递
                o.positionWS  = worldPos;
                o.positionCS  = TransformWorldToHClip(worldPos);
                o.normal = normalize(normal);
                o.curvenormal = normalize(curvenormal);
                o.uv0		  = uv0;
                o.t           = t;

                return o;
            }

            // 片元着色器
            half4 frag (VertexOutput i, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                // 灯光信息
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));

                // 采样贴图
                half3 baseCol = SAMPLE_TEXTURE2D(_BaseColTex, sampler_BaseColTex, i.uv0).rgb;
                half smoothness = (1 - SAMPLE_TEXTURE2D(_SmoothTex, sampler_SmoothTex, i.uv0).r) * 0.2;                             // 取光滑度贴图红通道，1 - r 反转，* 0.2 压低,草几乎不反光。
                
                // glossy 遮罩
                float cameraDistance = distance(GetCameraPositionWS(), i.positionWS);
                half glossyMask =1.0 - smoothstep( 20, 60, cameraDistance);
                smoothness *= glossyMask;


                // 向量准备
                float3 nDir = isFrontFace ? normalize(i.curvenormal) : -reflect(-normalize(i.curvenormal), normalize(i.normal));    // 计算法线
                float3 vDir = normalize(GetCameraPositionWS() - i.positionWS);
                float  nDotl = saturate(dot(nDir, mainLight.direction));

                // 计算颜色
                half3 grassCol = lerp(_BottomColor, _TopColor, i.t) * baseCol;

                // 获取环境光
                half3 GI = SampleSH(nDir);

                // PBR计算
                BRDFData brdfData;
                half alpha = 1.0;
                InitializeBRDFData(grassCol, 0.0, half3(1,1,1), smoothness, alpha, brdfData);
                float3 directBRDF = DirectBRDF(brdfData, nDir, mainLight.direction, vDir) * mainLight.color;
                // 远景混合
                float distanceColorMask = smoothstep(_DistanceColorStart,max(_DistanceColorEnd, _DistanceColorStart + 0.01),cameraDistance);
                distanceColorMask *= _DistanceColorStrength;

                // 光照组合
                half3 FinalRGB = GI * brdfData.diffuse + directBRDF * (mainLight.shadowAttenuation * mainLight.distanceAttenuation) * ((nDotl + 1) / 2) ;
                FinalRGB = lerp(FinalRGB, _DistanceColor.rgb, distanceColorMask);

                return half4(FinalRGB, 1.0);
                //return half4(mainLight.direction * 0.5 + 0.5, 1.0);
            }
            ENDHLSL
        }
    }
}
