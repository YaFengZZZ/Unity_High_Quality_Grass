using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GrassInteractionManager : MonoBehaviour
{
    public static GrassInteractionManager Instance { get; private set; }

    [Header("Interaction")]
    [SerializeField] private ComputeShader grassInteractionCS;    // 互动 ComputeShader
    [SerializeField] private Texture2D interactionInitTexture;    // 纹理

    [Header("Resolution")]
    [SerializeField] private int textureResolution = 512;

    [Header("WorldRemaping")]
    public Vector2 worldSize = new Vector2(40f, 40f);             // 草场世界尺寸
    public Vector2 worldCenter = Vector2.zero;                    // 草场中心

    [Header("Attenuation")]
    public float decaySpeed = 2f;                                 // 草叶恢复速度

    // 运行时状态
    private RenderTexture[] interactionRTs;                      // 两张 Ping-Pong 互动纹理
    private int currentRTIndex = 0;                              // 当前最新结果在哪张

    private readonly List<GrassInteractor> interactors = new List<GrassInteractor>();
    private ComputeBuffer interactorBuffer;                      // Buffer

    // kernel 的索引
    private int decayKernel;
    private int shiftKernel;
    private int writeKernel;

    // 轨迹平移重映射用
    private Vector3 lastManagerPosition;
    private Vector3 worldShift;

    // 时间增量
    private float deltaTime;

    void Start()
    {

    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        CreateInteractionRTs();       // 自己调：建两张纹理
        CreateInteractorBuffer();     // 自己调：建 Buffer
        CacheKernels();               // ← 修正①：改成你实际定义的方法名
        lastManagerPosition = transform.position;
    }

    void Update()
    {
        deltaTime = Time.deltaTime;
        ComputeWorldShift();
        UpdateInteractorBuffer();
        RunInteractionCompute();
        SetShaderParameters();
    }

    private void OnDestroy()
    {
        ReleaseResources();           // ← 修正②：调用你已定义的释放函数
    }

    // 创建RT
    private void CreateInteractionRTs()
    {
        interactionRTs = new RenderTexture[2];
        for (int i = 0; i < 2; i++)
        {
            CreateInteractionRT(i);
        }
    }

    // 循环记录RT
    private void CreateInteractionRT(int index)
    {
        interactionRTs[index] = new RenderTexture(textureResolution, textureResolution, 0, RenderTextureFormat.ARGBFloat)
        {
            enableRandomWrite = true,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            name = $"GrassInteractionRT_{index}"
        };
        interactionRTs[index].Create();

        InitializeRT(interactionRTs[index]);
    }

    // 初始化
    private void InitializeRT(RenderTexture rt)
    {
        if (interactionInitTexture == null)
            ClearRT(rt);
        else
            Graphics.Blit(interactionInitTexture, rt);
    }

    // 清理
    private void ClearRT(RenderTexture rt)
    {
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(true, true, Color.black);
        RenderTexture.active = prev;
    }

    // 创建Buffer
    private void CreateInteractorBuffer()
    {
        // 每个 Interactor 占用 8 个 float：
        // posX, posY, posZ, radius, strength, bendAmount, velocityX, velocityZ
        interactorBuffer = new ComputeBuffer(64, sizeof(float) * 8, ComputeBufferType.Default);
    }

    // 缓存 Kernel 索引
    private void CacheKernels()
    {
        decayKernel = grassInteractionCS.FindKernel("Decay");
        shiftKernel = grassInteractionCS.FindKernel("ShiftAndRemap");
        writeKernel = grassInteractionCS.FindKernel("WriteTrail");
    }

    // 记录初始位置
    private void SaveLastManagerPosition()
    {
        lastManagerPosition = transform.position;
    }

    // 计算位移
    private void ComputeWorldShift()
    {
        worldShift = transform.position - lastManagerPosition;
        lastManagerPosition = transform.position;
    }

    // 上传数据到 Buffer
    private void UpdateInteractorBuffer()
    {
        float[] data = new float[64 * 8];
        int count = Mathf.Min(interactors.Count, 64);

        for (int i = 0; i < count; i++)
        {
            PackInteractorData(data, i, interactors[i]);
        }

        interactorBuffer.SetData(data);
    }

    // 打包
    private void PackInteractorData(float[] data, int index, GrassInteractor inter)
    {
        if (inter == null) return;

        var p = inter.currentPosition;
        var v = inter.Velocity;
        data[index * 8 + 0] = p.x;
        data[index * 8 + 1] = p.y;
        data[index * 8 + 2] = p.z;
        data[index * 8 + 3] = inter.radius;
        data[index * 8 + 4] = inter.strength;
        data[index * 8 + 5] = inter.bendAmount;
        data[index * 8 + 6] = v.x;
        data[index * 8 + 7] = v.z;
    }

    // Ping-Pong
    private void RunInteractionCompute()
    {
        int readIndex = currentRTIndex;
        int writeIndex = (currentRTIndex + 1) % 2;

        RenderTexture readRT = interactionRTs[readIndex];
        RenderTexture writeRT = interactionRTs[writeIndex];

        UpdateInteractorBuffer();

        int threadGroupsX = Mathf.CeilToInt(textureResolution / 8f);
        int threadGroupsY = Mathf.CeilToInt(textureResolution / 8f);

        DispatchDecay(readRT, writeRT, threadGroupsX, threadGroupsY);
        DispatchShiftAndRemap(readRT, writeRT, threadGroupsX, threadGroupsY);
        DispatchWriteTrail(writeRT, threadGroupsX, threadGroupsY);

        currentRTIndex = writeIndex;
    }

    // 衰减 kernel
    private void DispatchDecay(RenderTexture readRT, RenderTexture writeRT, int tx, int ty)
    {
        grassInteractionCS.SetTexture(decayKernel, "_ReadRT", readRT);
        grassInteractionCS.SetTexture(decayKernel, "_WriteRT", writeRT);
        grassInteractionCS.SetFloat("_DecaySpeed", decaySpeed);
        grassInteractionCS.SetFloat("_DeltaTime", deltaTime);   // 若有需要可补上
        grassInteractionCS.Dispatch(decayKernel, tx, ty, 1);
    }

    // kernel 平移重映射
    private void DispatchShiftAndRemap(RenderTexture readRT, RenderTexture writeRT, int tx, int ty)
    {
        grassInteractionCS.SetTexture(shiftKernel, "_ReadRT", readRT);          // 按坐标读（本次没用上，但保留）
        grassInteractionCS.SetTexture(shiftKernel, "_ReadRT_Sampler", readRT);  // ← 新增：供采样
        grassInteractionCS.SetTexture(shiftKernel, "_ReadRT", readRT);
        grassInteractionCS.SetTexture(shiftKernel, "_WriteRT", writeRT);
        grassInteractionCS.SetVector("_WorldCenter", (Vector4)worldCenter);
        grassInteractionCS.SetVector("_WorldSize", (Vector4)worldSize);
        grassInteractionCS.SetVector("_WorldShift", (Vector4)worldShift);
        grassInteractionCS.SetFloat("_TextureResolution", textureResolution);
        grassInteractionCS.Dispatch(shiftKernel, tx, ty, 1);
    }

    // 写入轨迹 kernel
    private void DispatchWriteTrail(RenderTexture writeRT, int tx, int ty)
    {
        grassInteractionCS.SetTexture(writeKernel, "_ReadRT", writeRT);
        grassInteractionCS.SetTexture(writeKernel, "_WriteRT", writeRT);
        grassInteractionCS.SetBuffer(writeKernel, "_Interactors", interactorBuffer);
        grassInteractionCS.SetFloat("_InteractorCount", interactors.Count);
        grassInteractionCS.SetFloat("_TextureResolution", textureResolution);
        grassInteractionCS.Dispatch(writeKernel, tx, ty, 1);
    }

    // 暴漏全局参数
    private void SetShaderParameters()
    {
        Shader.SetGlobalTexture("_GrassInteractionRT", interactionRTs[currentRTIndex]);
        Shader.SetGlobalBuffer("_GrassInteractors", interactorBuffer);
        Shader.SetGlobalVector("_GrassWorldCenter", worldCenter);
        Shader.SetGlobalVector("_GrassWorldSize", worldSize);
        Shader.SetGlobalInt("_GrassInteractorCount", interactors.Count); 


    }

    // 公共注册接口
    public void RegisterInteractor(GrassInteractor inter)
    {
        if (!interactors.Contains(inter))
            interactors.Add(inter);
    }

    public void UnregisterInteractor(GrassInteractor inter)
    {
        interactors.Remove(inter);
    }


    // 释放资源
    private void ReleaseResources()
    {
        interactorBuffer?.Release();
        if (interactionRTs != null)
        {
            foreach (var rt in interactionRTs)
            {
                if (rt != null) rt.Release();   // 判空更安全
            }
        }
        if (Instance == this)
            Instance = null;
    }
}