using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GrassSystem;

public class Grass : MonoBehaviour
{
    // 声明ComputeShader
    [SerializeField]
    private ComputeShader computeShader;
    // 声明随机值
    [SerializeField, Range(0, 2)]
    public float jitterStrength = 0.5f;
    // 声明材质 
    [SerializeField]
    private Material material;
    // 声明渲染用摄像机
    public Camera cam;
    // 声明草的间距和数量
    public float grassSpacing = 0.1f;
    public int   resolution   = 100;
    // 声明地形
    public Terrain terrain;
    // 声明剔除参数
    [Header("Culling")]
    public float distanceCullStartDistance;          // 距离剔除：开始距离
    public float distanceCullEndDistance;            // 距离剔除：结束距离
    [Range(0f, 1f)]
    public float distanceCullMinimumGrassAmount;     // 距离剔除：最远处保留的草比例
    public float frustumCullNearOffset;              // 视锥剔除：近平面偏移
    public float frustumCullEdgeOffset;              // 视锥剔除：边缘偏移

    // 声明草丛参数
    [Header("Clumping")]
    public int clumpTextureHeight = 512;             // 簇纹理高
    public int clumpTextureWidth = 512;              // 簇纹理宽
    public Material clumpingVoronoiMaterial;         // Voronoi材质
    public float clumpScale = 1f;                    // 簇缩放
    public List<ClumpParameters> clumpParameters;    // 草簇参数列表

    // 声明风参数
    [Header("Wind")]
    [SerializeField]
    private Texture2D localWindTex;          // 局部风噪声图(5.1导入)
    [SerializeField, Range(0.0f, 1.0f)]
    private float localWindStrength = 0.5f;  // 风力强度
    [SerializeField] 
    private float localWindScale = 0.01f;    // 风噪声缩放(决定风块多大)
    [SerializeField] 
    private float localWindSpeed = 0.1f;     // 风速(噪声流动速度)
    [SerializeField, Range(0.0f, 1.0f)]
    private float localWindRotateAmount = 0.3f; // 风对朝向的旋转影响

    // 关联ID
    private static readonly int
        grassBladesBufferID = Shader.PropertyToID("_GrassBlades"),
        resolutionID = Shader.PropertyToID("_Resolution"),
        grassSpacingID = Shader.PropertyToID("_GrassSpacing"),
        jitterStrengthID = Shader.PropertyToID("_JitterStrength"),
    // 地形ID
        heightMapID = Shader.PropertyToID("_HeightMap"),
        detailMapID = Shader.PropertyToID("_DetailMap"),
        terrainPositionID = Shader.PropertyToID("_TerrainPosition"),
        heightMapScaleID = Shader.PropertyToID("_HeightMapScale"),
        heightMapMultiplierID = Shader.PropertyToID("_HeightMapMultiplier"),
    // 剔除ID
        distanceCullStartDistID = Shader.PropertyToID("_DistanceCullStartDist"),
        distanceCullEndDistID = Shader.PropertyToID("_DistanceCullEndDist"),
        distanceCullMinimumGrassAmountlID = Shader.PropertyToID("_DistanceCullMinimumGrassAmount"),
        worldSpaceCameraPositionID = Shader.PropertyToID("_WSpaceCameraPos"),
        vpMatrixID = Shader.PropertyToID("_VP_MATRIX"),
        frustumCullNearOffsetID = Shader.PropertyToID("_FrustumCullNearOffset"),
        frustumCullEdgeOffsetID = Shader.PropertyToID("_FrustumCullEdgeOffset"),
    // 草丛
        clumpParametersID = Shader.PropertyToID("_ClumpParameters"),
        numClumpParametersID = Shader.PropertyToID("_NumClumpParameters"),
        clumpTexID = Shader.PropertyToID("ClumpTex"),
        clumpScaleID = Shader.PropertyToID("_ClumpScale"),
    // 风
        LocalWindTexID = Shader.PropertyToID("_LocalWindTex"),
        LocalWindScaleID = Shader.PropertyToID("_LocalWindScale"),
        LocalWindSpeedID = Shader.PropertyToID("_LocalWindSpeed"),
        LocalWindStrengthID = Shader.PropertyToID("_LocalWindStrength"),
        LocalWindRotateAmountID = Shader.PropertyToID("_LocalWindRotateAmount"),
        TimeID = Shader.PropertyToID("_Time");

    // 声明缓冲区
    private ComputeBuffer grassBladesBuffer;
    private ComputeBuffer meshTrianglesBuffer;
    private ComputeBuffer meshColorsBuffer;
    private ComputeBuffer meshUvsBuffer;
    private ComputeBuffer argsBuffer;
    private const int ARGS_STRIDE = sizeof(int) * 5;
    private Mesh clonedMesh;
    private Bounds bounds;
    // 草丛
    private ComputeBuffer clumpParametersBuffer;      // 草簇参数 GPU buffer
    private ClumpParameters[] clumpParametersArray;   // List数组中转
    private Texture2D clumpTexture;                   // 簇分布纹理


    void Awake()
    { 
        Initialize();                   // 调用初始化方法
        bounds = new Bounds(Vector3.zero, Vector3.one * 10000f);    // 设置包围盒
    }
    void Start() 
    {

    }

    void Update() 
    {
        UpdateGpuParameters();         // 调用更新GPU参数方法
    }

    void LateUpdate()
    {
        RenderGrass();
    }

    void OnDestroy()
    {
        DisposeBuffers();              // 调用释放缓冲区资源方法
        DestroyClumpTexture();         // 调用销毁簇方法
    }

    // 初始化方法
    private void Initialize()
    {
        InitializeComputeBuffers();    // 调用初始化缓冲区方法
        SetupMeshBuffers();            // 调用设置网格缓冲区方法
        CreateClumpTexture();          // 调用创建簇纹理方法
    }

    // 创建并初始化计算缓冲区
    private void InitializeComputeBuffers()
    {
        grassBladesBuffer = new ComputeBuffer(
            resolution * resolution,
            sizeof(float) * 14,
            ComputeBufferType.Append);
        grassBladesBuffer.SetCounterValue(0);

        argsBuffer = new ComputeBuffer(1, ARGS_STRIDE, ComputeBufferType.IndirectArguments);    //建立argsBuffer 用于存储绘制参数

        clumpParametersBuffer = new ComputeBuffer(clumpParameters.Count, sizeof(float) * 10);
        UpdateClumpParametersBuffer();
    }

    // 拆解草叶 设置存储初始值
    private void SetupMeshBuffers()
    {
        clonedMesh = GrassMesh.CreateHighLODMesh();                               // 创建草叶网格
        clonedMesh.name = "Grass Instance Mesh";

        CreateComputeBuffersForMesh();                                            // 拆分Buffer

        argsBuffer.SetData(new int[] { meshTrianglesBuffer.count, 0, 0, 0, 0});   // 初始化argsBuffer数据
    }

    // 把mesh拆分为buffer 并绑定材质
    private void CreateComputeBuffersForMesh()
    {
        // 获取网格数据
        int[] triangles = clonedMesh.triangles;
        Color[] colors  = clonedMesh.colors;
        Vector2[] uvs   = clonedMesh.uv;

        // 创建计算缓冲区并设置数据
        meshTrianglesBuffer = new ComputeBuffer(triangles.Length, sizeof(int));
        meshTrianglesBuffer.SetData(triangles);

        meshColorsBuffer = new ComputeBuffer(colors.Length, sizeof(float) * 4);
        meshColorsBuffer.SetData(colors);

        meshUvsBuffer = new ComputeBuffer(uvs.Length, sizeof(float) * 2);
        meshUvsBuffer.SetData(uvs);

        // 把这些buffer绑定到材质上 在渲染时使用
        material.SetBuffer("Triangles", meshTrianglesBuffer);
        material.SetBuffer("Colors", meshColorsBuffer);
        material.SetBuffer("Uvs", meshUvsBuffer);
        material.SetBuffer(grassBladesBufferID, grassBladesBuffer);
    }

    // 逐帧更新GPU参数方法
    private void UpdateGpuParameters()
    {
        grassBladesBuffer.SetCounterValue(0);                           // 重置计数器

        SetupComputeShader();                                           // 传递参数给计算着色器

        int threadGroupsX = Mathf.CeilToInt(resolution / 8f);
        int threadGroupsZ = Mathf.CeilToInt(resolution / 8f);

        computeShader.Dispatch(0, threadGroupsX, threadGroupsZ, 1);     // 启动
    }

    // 设置计算着色器参数
    private void SetupComputeShader()
    {
        // 传递草地相关参数
        computeShader.SetInt(resolutionID, resolution);
        computeShader.SetBuffer(0, grassBladesBufferID, grassBladesBuffer);
        computeShader.SetFloat(grassSpacingID, grassSpacing);
        computeShader.SetFloat(jitterStrengthID, jitterStrength);

        // 传递地形相关参数
        if (terrain != null)
        {
            computeShader.SetVector(terrainPositionID, terrain.transform.position);
            computeShader.SetTexture(0, heightMapID, terrain.terrainData.heightmapTexture);
            if (terrain.terrainData.alphamapTextures.Length > 0)
            {
                computeShader.SetTexture(0, detailMapID, terrain.terrainData.alphamapTextures[0]);
            }
            computeShader.SetFloat(heightMapScaleID, terrain.terrainData.size.x);
            computeShader.SetFloat(heightMapMultiplierID, terrain.terrainData.size.y);
        }

        // 传递视锥剔除参数
        computeShader.SetFloat(distanceCullStartDistID, distanceCullStartDistance);
        computeShader.SetFloat(distanceCullEndDistID, distanceCullEndDistance);
        computeShader.SetFloat(distanceCullMinimumGrassAmountlID, distanceCullMinimumGrassAmount);
        computeShader.SetFloat(frustumCullNearOffsetID, frustumCullNearOffset);
        computeShader.SetFloat(frustumCullEdgeOffsetID, frustumCullEdgeOffset);

        computeShader.SetVector(worldSpaceCameraPositionID, cam.transform.position);

        Matrix4x4 projectionMatrix = GL.GetGPUProjectionMatrix(cam.projectionMatrix, false);
        Matrix4x4 viewProjectionMatrix = projectionMatrix * cam.worldToCameraMatrix;
        computeShader.SetMatrix(vpMatrixID, viewProjectionMatrix);

        // 传递草丛参数
        UpdateClumpParametersBuffer();
        computeShader.SetBuffer(0, clumpParametersID, clumpParametersBuffer);
        computeShader.SetFloat(numClumpParametersID, clumpParameters.Count);
        computeShader.SetTexture(0, clumpTexID, clumpTexture);
        computeShader.SetFloat(clumpScaleID, clumpScale);

        // 传递风参数
        computeShader.SetTexture(0, LocalWindTexID, localWindTex);
        computeShader.SetFloat(LocalWindScaleID, localWindScale);
        computeShader.SetFloat(LocalWindSpeedID, localWindSpeed);
        computeShader.SetFloat(LocalWindStrengthID, localWindStrength);
        computeShader.SetFloat(LocalWindRotateAmountID, localWindRotateAmount);
        computeShader.SetFloat(TimeID, Time.time);                                     // 时间
    }

    // 渲染草地方法
    private void RenderGrass()
    {
        ComputeBuffer.CopyCount(grassBladesBuffer, argsBuffer, sizeof(int));    // 把 grassBladesBuffer 的计数器（草数量）复制到 argsBuffer 偏移 4 字节处

        // 使用 Graphics.DrawProceduralIndirect 绘制草地
        Graphics.DrawProceduralIndirect(material, bounds, MeshTopology.Triangles, argsBuffer,
            0, null, null, UnityEngine.Rendering.ShadowCastingMode.Off, true, gameObject.layer); // 分别为 材质 包围盒 三角形拓扑 数量缓冲区 偏移量 摄像机 材质属性 阴影投射模式 是否接收阴影 图层
    }

    // 创建簇纹理方法
    private void CreateClumpTexture()
    {
        clumpingVoronoiMaterial.SetFloat("_NumClumpTypes", clumpParameters.Count);
        RenderTexture clumpVoronoiRenderTexture = RenderTexture.GetTemporary(clumpTextureWidth, clumpTextureHeight, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
        Graphics.Blit(null, clumpVoronoiRenderTexture, clumpingVoronoiMaterial, 0);                 // 生成 Voronoi 图

        RenderTexture.active = clumpVoronoiRenderTexture;
        clumpTexture = new Texture2D(clumpTextureWidth, clumpTextureHeight, TextureFormat.RGBAHalf, false, true);
        clumpTexture.filterMode = FilterMode.Point;
        clumpTexture.ReadPixels(new Rect(0, 0, clumpTextureWidth, clumpTextureHeight), 0, 0, true); // 读回 CPU
        clumpTexture.Apply();
        RenderTexture.active = null;

        RenderTexture.ReleaseTemporary(clumpVoronoiRenderTexture);
    }

    // 参数转换方法
    private void UpdateClumpParametersBuffer()
    {
        if (clumpParameters.Count > 0)
        {
            if (clumpParametersArray == null || clumpParametersArray.Length != clumpParameters.Count)
            {
                clumpParametersArray = new ClumpParameters[clumpParameters.Count];
            }
            // 将 List<ClumpParameters> 转换为 ClumpParameters[] 并更新 GPU buffer
            clumpParameters.CopyTo(clumpParametersArray);
            clumpParametersBuffer.SetData(clumpParametersArray);
        }
    }

    // 调用释放缓冲区资源方法（传入参数）
    private void DisposeBuffers()
    {
        DisposeBuffer(grassBladesBuffer);
        DisposeBuffer(meshTrianglesBuffer);
        DisposeBuffer(meshColorsBuffer);
        DisposeBuffer(meshUvsBuffer);
        DisposeBuffer(argsBuffer);
        DisposeBuffer(clumpParametersBuffer);
    }

    // 释放缓冲区资源方法
    private void DisposeBuffer(ComputeBuffer buffer)
    {
        if (buffer != null)
        {
            buffer.Dispose();
            buffer = null;
        }
    }

    // 销毁簇纹理方法
    private void DestroyClumpTexture()
    {
        if (clumpTexture != null)
        {
            Destroy(clumpTexture);
            clumpTexture = null;
        }
    }
}
