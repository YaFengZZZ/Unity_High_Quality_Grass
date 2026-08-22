using GrassSystem;
using System.Collections;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

public partial class Grass : MonoBehaviour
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
    // 声明Tile参数
    [Header("Tile")]
    [Min(2), Tooltip("每个Tile每条边生成的草叶采样数量")]
    public int tileResolution = 32;                         // 每个Tile的草分辨率(每边多少株)
    [Min(1), Tooltip("每个地形在单轴方向划分的Tile数量")]
    public int tileCount = 10;                              // 每边切成几个Tile
    [Min(1), Tooltip("相机周围使用High LOD标准Tile的内圈层数")]
    public int standardTileRadius = 2;                      // 标准区域半边数量，每轴总数为该值的2倍
    [Min(0), Tooltip("标准Tile外围使用2x2合并Tile的外圈层数")]
    public int mergedTileRingCount = 2;                     // 外圈2x2合并Tile的圈数
    private float grassSpacing = 0.1f;                      // 间距
    // 声明tile
    private List<Tile> visibleTiles = new List<Tile>();     // 视锥内可见的Tile
    private List<Tile> tilesToRender = new List<Tile>();    // 相机附近的Tile
    private float tileSizeX = 0;                            // 每块的X方向世界尺寸
    private float tileSizeZ = 0;                            // 每块的Z方向世界尺寸
    // 声明地形
    public Terrain terrain;
    private List<Terrain> terrains = new List<Terrain>();   // 场景中的所有地形
    // 声明剔除参数
    [Header("Culling")]
    public float distanceCullStartDisLOD0;                   // LOD0(近处)开始剔除距离
    public float distanceCullEndDisLOD0;                     // LOD0(近处)结束剔除距离
    public float distanceCullStartDisLOD1;                   // LOD1(远处)开始剔除距离
    public float distanceCullEndDisLOD1;                     // LOD1(远处)结束剔除距离
    public float frustumCullNearOffset;                      // 视锥剔除：近平面偏移
    public float frustumCullEdgeOffset;                      // 视锥剔除：边缘偏移
    // 声明草丛参数
    [Header("Clumping")]
    public int clumpTextureHeight = 512;                     // 簇纹理高
    public int clumpTextureWidth = 512;                      // 簇纹理宽
    public Material clumpingVoronoiMaterial;                 // Voronoi材质
    public float clumpScale = 1.0f;                          // 簇缩放
    public List<ClumpParameters> clumpParameters;            // 草簇参数列表

    // 声明风参数
    [Header("Wind")]
    [SerializeField]
    private Texture2D localWindTex;                         // 局部风噪声图(5.1导入)
    [SerializeField, Range(0.0f, 1.0f)]
    private float localWindStrength = 0.5f;                 // 风力强度
    [SerializeField]
    private float localWindScale = 0.01f;                   // 风噪声缩放(决定风块多大)
    [SerializeField]
    private float localWindSpeed = 0.1f;                    // 风速(噪声流动速度)
    [SerializeField, Range(0.0f, 1.0f)]
    private float localWindRotateAmount = 0.3f;             // 风对朝向的旋转影响

    // 关联ID
    private static readonly int
        grassBladesBufferID = Shader.PropertyToID("_GrassBlades"),
        resolutionXID = Shader.PropertyToID("_ResolutionX"),
        resolutionYID = Shader.PropertyToID("_ResolutionY"),
        grassSpacingID = Shader.PropertyToID("_GrassSpacing"),
        baseGrassSpacingID = Shader.PropertyToID("_BaseGrassSpacing"),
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
        distanceCullHardEndDistID = Shader.PropertyToID("_DistanceCullHardEndDist"),
        lodLevelID = Shader.PropertyToID("_LODLevel"),
        lowLODGridPhaseID = Shader.PropertyToID("_LowLODGridPhase"),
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
        TimeID = Shader.PropertyToID("_Time"),
    // Tile
        tilePositionID = Shader.PropertyToID("_TilePosition");

    // 草叶实例数据Buffer
    private ComputeBuffer grassBladesBuffer;

    // High LOD草叶网格Buffer
    private ComputeBuffer highMeshTrianglesBuffer;
    private ComputeBuffer highMeshColorsBuffer;
    private ComputeBuffer highMeshUvsBuffer;

    // Low LOD草叶网格Buffer
    private ComputeBuffer lowMeshTrianglesBuffer;
    private ComputeBuffer lowMeshColorsBuffer;
    private ComputeBuffer lowMeshUvsBuffer;

    // 合并Tile的Low LOD草叶实例数据Buffer
    private ComputeBuffer lowLODGrassBladesBuffer;

    // 合并Tile的Low LOD绘制参数Buffer
    private ComputeBuffer lowLODArgsBuffer;

    // 草叶网格
    private Mesh highLODMesh;
    private Mesh lowLODMesh;

    // 两种LOD各自的材质属性
    private MaterialPropertyBlock highLODPropertyBlock;
    private MaterialPropertyBlock lowLODPropertyBlock;

    private ComputeBuffer argsBuffer;
    private const int ARGS_STRIDE = sizeof(int) * 5;

    // 包围盒
    private Bounds bounds;
    // 草丛
    private ComputeBuffer clumpParametersBuffer;      // 草簇参数 GPU buffer
    private ClumpParameters[] clumpParametersArray;   // List数组中转
    private Texture2D clumpTexture;                   // 簇分布纹理


    void Awake()
    {
        Initialize();                                               // 调用初始化方法
        bounds = new Bounds(Vector3.zero, Vector3.one * 10000f);    // 设置包围盒
    }
    void Start()
    {

    }

    void Update()
    {
        UpdateGrassTiles();
        UpdateGpuParameters();         // 调用更新GPU参数方法
    }

    void LateUpdate()
    {
        RenderGrass();
    }

    void OnDestroy()
    {
        DisposeBuffers();              // 调用释放缓冲区资源方法
        DestroyClumpTexture();         // 调用销毁簇纹理方法
    }

    // 初始化方法
    private void Initialize()
    {
        CollectTerrains();             // 调用收集场景所有启用地形的方法
        CalculateGrassSpacing();       // 调用草间距计算方法
        InitializeComputeBuffers();    // 调用初始化缓冲区方法
        SetupMeshBuffers();            // 调用设置网格缓冲区方法
        CreateClumpTexture();          // 调用创建簇纹理方法
    }

    // 创建并初始化计算缓冲区
    private void InitializeComputeBuffers()
    {
        int terrainCount = Mathf.Max(terrains.Count, 1);
        int standardTileSideCount = standardTileRadius * 2;
        int searchTileSideCount = standardTileSideCount + mergedTileRingCount * 4;
        int highLODMaxTileCount = standardTileSideCount * standardTileSideCount * terrainCount;
        int lowLODMaxTileCount = ((searchTileSideCount * searchTileSideCount - standardTileSideCount * standardTileSideCount) / 4) * terrainCount;
        int highLODGrassBufferCapacity = Mathf.Max(tileResolution * tileResolution * highLODMaxTileCount, 1);
        int lowLODGrassBufferCapacity = Mathf.Max(tileResolution * tileResolution * lowLODMaxTileCount, 1);

        // 标准Tile的High LOD草叶实例Buffer
        grassBladesBuffer = new ComputeBuffer(highLODGrassBufferCapacity, sizeof(float) * 14, ComputeBufferType.Append);
        grassBladesBuffer.SetCounterValue(0);

        // 合并Tile的Low LOD草叶实例Buffer
        lowLODGrassBladesBuffer = new ComputeBuffer(lowLODGrassBufferCapacity, sizeof(float) * 14, ComputeBufferType.Append);
        lowLODGrassBladesBuffer.SetCounterValue(0);

        // 两套间接绘制参数Buffer
        argsBuffer = new ComputeBuffer(1, ARGS_STRIDE, ComputeBufferType.IndirectArguments);
        lowLODArgsBuffer = new ComputeBuffer(1, ARGS_STRIDE, ComputeBufferType.IndirectArguments);
        clumpParametersBuffer = new ComputeBuffer(clumpParameters.Count, sizeof(float) * 10);

        UpdateClumpParametersBuffer();
    }

    // 创建High LOD和Low LOD草叶网格并初始化网格数据Buffer
    private void SetupMeshBuffers()
    {
        // 创建两种LOD草叶网格
        highLODMesh = GrassMesh.CreateHighLODMesh();
        highLODMesh.name = "Grass High LOD Mesh";

        lowLODMesh = GrassMesh.CreateLowLODMesh();
        lowLODMesh.name = "Grass Low LOD Mesh";

        // 分别创建两套网格数据Buffer
        CreateComputeBuffersForMesh(highLODMesh, out highMeshTrianglesBuffer, out highMeshColorsBuffer, out highMeshUvsBuffer);

        CreateComputeBuffersForMesh(lowLODMesh, out lowMeshTrianglesBuffer, out lowMeshColorsBuffer, out lowMeshUvsBuffer);

        // High LOD绘制使用的Buffer
        highLODPropertyBlock = new MaterialPropertyBlock();
        highLODPropertyBlock.SetBuffer("Triangles", highMeshTrianglesBuffer);
        highLODPropertyBlock.SetBuffer("Colors", highMeshColorsBuffer);
        highLODPropertyBlock.SetBuffer("Uvs", highMeshUvsBuffer);
        highLODPropertyBlock.SetBuffer(grassBladesBufferID, grassBladesBuffer);

        // Low LOD绘制使用的Buffer
        lowLODPropertyBlock = new MaterialPropertyBlock();
        lowLODPropertyBlock.SetBuffer("Triangles", lowMeshTrianglesBuffer);
        lowLODPropertyBlock.SetBuffer("Colors", lowMeshColorsBuffer);
        lowLODPropertyBlock.SetBuffer("Uvs", lowMeshUvsBuffer);
        lowLODPropertyBlock.SetBuffer(grassBladesBufferID, lowLODGrassBladesBuffer);

        // High LOD绘制参数
        argsBuffer.SetData(new int[] { highMeshTrianglesBuffer.count, 0, 0, 0, 0 });

        // Low LOD绘制参数
        lowLODArgsBuffer.SetData(new int[] { lowMeshTrianglesBuffer.count, 0, 0, 0, 0 });
    }

    // 把mesh拆分为buffer 并绑定材质
    // 把指定Mesh拆分为Triangles、Colors和Uvs三个GPU Buffer
    private void CreateComputeBuffersForMesh(Mesh mesh, out ComputeBuffer trianglesBuffer, out ComputeBuffer colorsBuffer, out ComputeBuffer uvsBuffer)
    {
        // 获取网格数据
        int[] triangles = mesh.triangles;
        Color[] colors = mesh.colors;
        Vector2[] uvs = mesh.uv;

        // 创建三角形索引Buffer
        trianglesBuffer = new ComputeBuffer(triangles.Length, sizeof(int));
        trianglesBuffer.SetData(triangles);

        // 创建顶点颜色Buffer
        colorsBuffer = new ComputeBuffer(colors.Length, sizeof(float) * 4);
        colorsBuffer.SetData(colors);

        // 创建UV Buffer
        uvsBuffer = new ComputeBuffer(uvs.Length, sizeof(float) * 2);
        uvsBuffer.SetData(uvs);
    }

    // 收集场景中所有启用的地形
    private void CollectTerrains()
    {
        terrains.Clear();

        // 场景中所有启用的地形
        Terrain[] allTerrains = FindObjectsOfType<Terrain>();
        foreach (Terrain t in allTerrains)
        {
            if (t.enabled)
            {
                terrains.Add(t);
            }
        }

        if (terrains.Count == 0)
        {
            Debug.LogWarning("Terrain count = 0"); // Debug
        }
    }

    // 根据第一个地形计算每株草的基础间距
    private void CalculateGrassSpacing()
    {
        if (terrains.Count > 0)
        {
            // 第一个地形宽度 / (每边Tile数 * 每个Tile的间隔数) = 每株草的基础间距
            grassSpacing = terrains[0].terrainData.size.x / (tileCount * (tileResolution - 1));
        }
    }

    // Tile系统
    private void UpdateGrassTiles()
    {
        tilesToRender.Clear();

        // 遍历地形
        foreach (Terrain terrain in terrains)
        {
            if (terrain != null)
            {
                UpdateSurroundingTilesForTerrain(terrain);
            }
        }

        UpdateVisibleTiles();   // 视锥剔除
    }

    // 选出相机周围的Tile
    private void UpdateSurroundingTilesForTerrain(Terrain terrain)
    {
        Vector3 terrainSize = terrain.terrainData.size;
        tileSizeX = terrainSize.x / tileCount;
        tileSizeZ = terrainSize.z / tileCount;

        Vector3 cameraPositionInTerrainSpace = cam.transform.position - terrain.transform.position;
        int cameraTileXIndex = Mathf.FloorToInt(cameraPositionInTerrainSpace.x / tileSizeX);
        int cameraTileZIndex = Mathf.FloorToInt(cameraPositionInTerrainSpace.z / tileSizeZ);

        // 将LOD区域锚定到固定的2x2 Tile网格，避免相机每跨一个Tile就重排所有合并Tile
        int lodAnchorXIndex = Mathf.FloorToInt(cameraTileXIndex / 2f) * 2;
        int lodAnchorZIndex = Mathf.FloorToInt(cameraTileZIndex / 2f) * 2;

        int standardMinX = lodAnchorXIndex - standardTileRadius + 1;
        int standardMaxX = lodAnchorXIndex + standardTileRadius;
        int standardMinZ = lodAnchorZIndex - standardTileRadius + 1;
        int standardMaxZ = lodAnchorZIndex + standardTileRadius;

        int mergedPadding = mergedTileRingCount * 2;

        int searchMinX = standardMinX - mergedPadding;
        int searchMaxX = standardMaxX + mergedPadding;
        int searchMinZ = standardMinZ - mergedPadding;
        int searchMaxZ = standardMaxZ + mergedPadding;

        // 仅在相机周围的Tile搜索范围与当前地形相交时生成候选块
        if (searchMaxX >= 0 && searchMinX < tileCount && searchMaxZ >= 0 && searchMinZ < tileCount)
        {
            HashSet<Vector2Int> mergedTileGridPositions = new HashSet<Vector2Int>();

            // 遍历标准Tile区域及外围合并Tile区域
            for (int xIndex = searchMinX; xIndex <= searchMaxX; xIndex++)
            {
                for (int zIndex = searchMinZ; zIndex <= searchMaxZ; zIndex++)
                {
                    Vector2Int currentGridPosition = new Vector2Int(xIndex, zIndex);

                    // 标准块
                    if (IsStandardTile(xIndex, lodAnchorXIndex) && IsStandardTile(zIndex, lodAnchorZIndex) && IsTileWithinTerrainBounds(xIndex, zIndex))
                    {
                        AddStandardTile(terrain, currentGridPosition);
                    }
                    else
                    {
                        // 非标准块
                        (Vector2Int mergedTileStartPosition, bool isMerged) = CalculateMergedTileStartPosition(xIndex, zIndex, lodAnchorXIndex, lodAnchorZIndex);
                        if (isMerged)
                        {
                            mergedTileGridPositions.Add(mergedTileStartPosition);
                        }
                    }
                }
            }

            AddMergedTiles(terrain, mergedTileGridPositions);   // 批量添加合并块
        }
    }

    // 判断是否位于相机附近的标准Tile范围
    private bool IsStandardTile(int tileIndex, int lodAnchorIndex)
    {
        return tileIndex >= lodAnchorIndex - standardTileRadius + 1 && tileIndex <= lodAnchorIndex + standardTileRadius;
    }

    // 计算合并块的起点位置(回字外圈, 以2x2为单位分组)
    private (Vector2Int, bool) CalculateMergedTileStartPosition(int xIndex, int zIndex, int lodAnchorXIndex, int lodAnchorZIndex)
    {
        // 中间区域由标准Tile负责
        if (IsStandardTile(xIndex, lodAnchorXIndex) && IsStandardTile(zIndex, lodAnchorZIndex))
        {
            return (Vector2Int.zero, false);
        }

        int mergedPadding = mergedTileRingCount * 2;

        int startXIndex = lodAnchorXIndex - standardTileRadius + 1 - mergedPadding;
        int startZIndex = lodAnchorZIndex - standardTileRadius + 1 - mergedPadding;

        int groupXIndex = (xIndex - startXIndex) / 2;
        int groupZIndex = (zIndex - startZIndex) / 2;

        Vector2Int mergedStartPos = new Vector2Int(startXIndex + groupXIndex * 2, startZIndex + groupZIndex * 2);

        return (mergedStartPos, true);
    }

    // 判断是否在地形范围内
    private bool IsTileWithinTerrainBounds(int xIndex, int zIndex)
    {
        return xIndex >= 0 && xIndex < tileCount && zIndex >= 0 && zIndex < tileCount;
    }

    // 添加标准块
    private void AddStandardTile(Terrain terrain, Vector2Int gridPosition)
    {
        Bounds tileBounds = CalculateTileBounds(terrain, gridPosition.x, gridPosition.y);
        tilesToRender.Add(new Tile(terrain, tileBounds, gridPosition, 1f, 1, 1));   // 标准间距倍率=1，分辨率除数=1
    }

    // 添加合并块
    private void AddMergedTiles(Terrain terrain, HashSet<Vector2Int> mergedTileGridPositions)
    {
        foreach (Vector2Int gridPosition in mergedTileGridPositions)
        {
            // 过滤超出地形边界过多的合并块
            if (gridPosition.x <= -2 || gridPosition.x >= tileCount || gridPosition.y <= -2 || gridPosition.y >= tileCount) continue;

            int xResolutionDivisor = 1;
            int zResolutionDivisor = 1;
            int posX = gridPosition.x;
            int posY = gridPosition.y;

            // 将跨出地形的2x2合并块裁成单轴1格，并相应减半该轴分辨率
            if (gridPosition.x == -1) { xResolutionDivisor = 2; posX = 0; }
            if (gridPosition.x == tileCount - 1) { xResolutionDivisor = 2; }
            if (gridPosition.y == -1) { zResolutionDivisor = 2; posY = 0; }
            if (gridPosition.y == tileCount - 1) { zResolutionDivisor = 2; }

            // 合并块
            Bounds mergedBounds = CalculateTileBounds(terrain, posX, posY, 2f / xResolutionDivisor, 2f / zResolutionDivisor);
            tilesToRender.Add(new Tile(terrain, mergedBounds, new Vector2Int(posX, posY), 2f, xResolutionDivisor, zResolutionDivisor));
        }
    }

    // 对视锥外的Tile做剔除
    private void UpdateVisibleTiles()
    {
        visibleTiles.Clear();   // 清空可见列表

        // 算出相机视锥的平面
        Plane[] frustumPlanes = GeometryUtility.CalculateFrustumPlanes(cam);

        foreach (Tile tile in tilesToRender)
        {
            // 如果这块Tile的包围盒在视锥内, 加入可见列表
            if (GeometryUtility.TestPlanesAABB(frustumPlanes, tile.bounds))
            {
                visibleTiles.Add(tile);
            }
        }
    }

    // 把Tile使用数据传递给ComputeShader
    private void SetupComputeShader()
    {
        computeShader.SetVector(worldSpaceCameraPositionID, cam.transform.position);
        Matrix4x4 projectionMatrix = GL.GetGPUProjectionMatrix(cam.projectionMatrix, false);
        Matrix4x4 viewProjectionMatrix = projectionMatrix * cam.worldToCameraMatrix;
        computeShader.SetMatrix(vpMatrixID, viewProjectionMatrix);
        computeShader.SetFloat(TimeID, Time.time);

        // Low LOD使用固定的2x2全局子网格；相位必须与合并Tile起点保持一致
        int lowLODGridPhase = ((1 - standardTileRadius) * (tileResolution - 1)) % 2;
        if (lowLODGridPhase < 0)
        {
            lowLODGridPhase += 2;
        }
        computeShader.SetInt(lowLODGridPhaseID, lowLODGridPhase);
    }

    // 在Scene视图中画出通过Game相机视锥检测的Tile包围框
    void OnDrawGizmos()
    {
        if (visibleTiles == null) return;

        Color c = Color.cyan;
        c.a = 0.5f;
        Gizmos.color = c;
        foreach (Tile tile in visibleTiles)
        {
            Gizmos.DrawWireCube(tile.bounds.center, tile.bounds.size);
        }
    }

    // 计算Tile包围盒
    private Bounds CalculateTileBounds(Terrain terrain, int tileXIndex, int tileZIndex, float tileScaleX = 1.0f, float tileScaleZ = 1.0f)
    {
        float terrainMinY = terrain.transform.position.y - 2f;
        float terrainMaxY = terrain.transform.position.y + terrain.terrainData.size.y +
            3f;

        Vector3 min = new Vector3
        (
            terrain.transform.position.x + tileXIndex * tileSizeX,
            terrainMinY,
            terrain.transform.position.z + tileZIndex * tileSizeZ
        );

        Vector3 max = new Vector3
        (
            min.x + tileSizeX * tileScaleX,
            terrainMaxY,
            min.z + tileSizeZ * tileScaleZ
        );
        Bounds bounds = new Bounds();
        bounds.SetMinMax(min, max);
        return bounds;
    }

    // 分别渲染High LOD和Low LOD草地
    private void RenderGrass()
    {
        // 获取标准Tile的草叶实例数量
        ComputeBuffer.CopyCount(grassBladesBuffer, argsBuffer, sizeof(int));

        // 获取合并Tile的草叶实例数量
        ComputeBuffer.CopyCount(lowLODGrassBladesBuffer, lowLODArgsBuffer, sizeof(int));

        // 绘制标准Tile的High LOD草叶
        Graphics.DrawProceduralIndirect(material, bounds, MeshTopology.Triangles, argsBuffer, 0, null, highLODPropertyBlock, UnityEngine.Rendering.ShadowCastingMode.Off, true, gameObject.layer);

        // 绘制合并Tile的Low LOD草叶
        Graphics.DrawProceduralIndirect(material, bounds, MeshTopology.Triangles, lowLODArgsBuffer, 0, null, lowLODPropertyBlock, UnityEngine.Rendering.ShadowCastingMode.Off, true, gameObject.layer);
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

    // 更新草簇参数GPU Buffer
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

    // 传递参数给GPU（ComputeShader）开始计算
    private void UpdateGpuParameters()
    {
        grassBladesBuffer.SetCounterValue(0);     // 重置计数器
        lowLODGrassBladesBuffer.SetCounterValue(0);
        SetupComputeShader();                     // 传全局参数

        // 遍历每个可见Tile, 各自Dispatch
        foreach (Tile tile in visibleTiles)
        {
            SetupComputeShaderForTile(tile);

            // 根据Tile在地形边界处的裁切情况调整分辨率和线程组数量
            int threadGroupsX = Mathf.CeilToInt(tileResolution / (8f * tile.xResolutionDivisor));
            int threadGroupsZ = Mathf.CeilToInt(tileResolution / (8f * tile.zResolutionDivisor));

            computeShader.Dispatch(0, threadGroupsX, threadGroupsZ, 1);
        }
    }


    // Tile剔除 参数
    private void SetupComputeShaderForTile(Tile tile)
    {
        Terrain terrain = tile.terrain;   // 这块Tile对应的地形
        bool isHighLOD = tile.spaceMultiplier == 1f;

        // 0代表High LOD，1代表Low LOD
        computeShader.SetInt(lodLevelID, isHighLOD ? 0 : 1);

        // 地形边界处的合并Tile按实际覆盖范围调整各轴分辨率
        computeShader.SetInt(resolutionXID, tileResolution / tile.xResolutionDivisor);
        computeShader.SetInt(resolutionYID, tileResolution / tile.zResolutionDivisor);
        // 标准Tile写入High LOD实例Buffer，合并Tile写入Low LOD实例Buffer
        if (isHighLOD)
        {
            computeShader.SetBuffer(0, grassBladesBufferID, grassBladesBuffer);
        }
        else
        {
            computeShader.SetBuffer(0, grassBladesBufferID, lowLODGrassBladesBuffer);
        }

        // 合并Tile的spaceMultiplier增大草间距，使远处草更疏
        float adjustedGrassSpacing = grassSpacing * tile.spaceMultiplier;
        computeShader.SetFloat(grassSpacingID, adjustedGrassSpacing);
        computeShader.SetFloat(jitterStrengthID, jitterStrength);
        computeShader.SetVector(tilePositionID, tile.bounds.min);   // 这块Tile的起点
        computeShader.SetFloat(baseGrassSpacingID, grassSpacing);   // 标准Tile基础间距，用于生成稳定的全局随机种子

        // 这块Tile地形的参数
        computeShader.SetVector(terrainPositionID, terrain.transform.position);
        computeShader.SetTexture(0, heightMapID, terrain.terrainData.heightmapTexture);
        if (terrain.terrainData.alphamapTextures.Length > 0)
        {
            computeShader.SetTexture(0, detailMapID, terrain.terrainData.alphamapTextures[0]);
        }
        computeShader.SetFloat(heightMapScaleID, terrain.terrainData.size.x);
        computeShader.SetFloat(heightMapMultiplierID, terrain.terrainData.size.y);

        // 剔除参数: 按LOD层级选择
        if (isHighLOD)   // 近处标准块 LOD0
        {
            computeShader.SetFloat(distanceCullStartDistID, distanceCullStartDisLOD0);
            computeShader.SetFloat(distanceCullEndDistID, distanceCullEndDisLOD0);
            computeShader.SetFloat(distanceCullMinimumGrassAmountlID, 0.25f);              // 近处最远保留25%草
            computeShader.SetFloat(distanceCullHardEndDistID, distanceCullStartDisLOD1);   // LOD0草持续到LOD1开始, 超过剔0
        }
        else                              // 远处合并块 LOD1
        {
            computeShader.SetFloat(distanceCullStartDistID, distanceCullStartDisLOD1);
            computeShader.SetFloat(distanceCullEndDistID, distanceCullEndDisLOD1);
            computeShader.SetFloat(distanceCullMinimumGrassAmountlID, 0);                   // 远处最远剔到0
            computeShader.SetFloat(distanceCullHardEndDistID, distanceCullEndDisLOD1);      // LOD1超过End完全剔除
        }
        computeShader.SetFloat(frustumCullNearOffsetID, frustumCullNearOffset);
        computeShader.SetFloat(frustumCullEdgeOffsetID, frustumCullEdgeOffset);

        // 簇参数
        UpdateClumpParametersBuffer();
        computeShader.SetBuffer(0, clumpParametersID, clumpParametersBuffer);
        computeShader.SetTexture(0, clumpTexID, clumpTexture);
        computeShader.SetFloat(clumpScaleID, clumpScale);
        computeShader.SetFloat(numClumpParametersID, clumpParameters.Count);

        // 风参数
        computeShader.SetTexture(0, LocalWindTexID, localWindTex);
        computeShader.SetFloat(LocalWindScaleID, localWindScale);
        computeShader.SetFloat(LocalWindSpeedID, localWindSpeed);
        computeShader.SetFloat(LocalWindStrengthID, localWindStrength);
        computeShader.SetFloat(LocalWindRotateAmountID, localWindRotateAmount);
    }

    // 统一释放所有ComputeBuffer资源
    private void DisposeBuffers()
    {
        // 释放High LOD网格Buffer
        DisposeBuffer(highMeshTrianglesBuffer);
        DisposeBuffer(highMeshColorsBuffer);
        DisposeBuffer(highMeshUvsBuffer);

        // 释放Low LOD网格Buffer
        DisposeBuffer(lowMeshTrianglesBuffer);
        DisposeBuffer(lowMeshColorsBuffer);
        DisposeBuffer(lowMeshUvsBuffer);

        DisposeBuffer(grassBladesBuffer);
        DisposeBuffer(argsBuffer);
        DisposeBuffer(clumpParametersBuffer);
        DisposeBuffer(lowLODGrassBladesBuffer);
        DisposeBuffer(lowLODArgsBuffer);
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
