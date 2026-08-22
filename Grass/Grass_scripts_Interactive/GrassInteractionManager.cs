using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

public class GrassInteractionManager : MonoBehaviour
{
    public static GrassInteractionManager Instance { get; private set; }
    private const int MaxInteractors = 64;

    [StructLayout(LayoutKind.Sequential)]                        // 顺序布局
    private struct GrassInteractorData
    {
        public Vector4 positionRadius;                           // 位置 xyz，互动半径 w
        public Vector4 parameters;                               // 强度 x，倒伏 y，速度 xz
    }

    [Header("Interaction")]
    [SerializeField] private ComputeShader grassInteractionCS;    // 互动 ComputeShader
    [SerializeField] private Texture2D interactionInitTexture;    // 纹理

    [Header("Resolution")]
    [SerializeField] private int textureResolution = 512;

    [Header("WorldRemaping")]
    public Vector2 worldSize = new Vector2(40f, 40f);             // 草场世界尺寸
    public Vector2 worldCenter = Vector2.zero;                    // 草场中心

    [Header("Follow")]
    public Transform followTarget;                                // 互动要跟随的角色（角色或相机）

    [Header("Attenuation")]
    public float decaySpeed = 2f;                                 // 草叶恢复速度

    // 运行时状态
    private RenderTexture[] interactionRTs;                       // 两张 Ping-Pong 互动纹理
    private int currentRTIndex = 0;                               // 当前最新结果在哪张
     
    private readonly List<GrassInteractor> interactors = new List<GrassInteractor>();
    private ComputeBuffer interactorBuffer;                      // Buffer
    private GrassInteractorData[] interactorData;
    private int activeInteractorCount;

    // kernel 的索引
    private int decayKernel;
    private int shiftKernel;
    private int writeKernel;

    // 轨迹平移重映射用
    private Vector3 lastManagerPosition;
    private Vector2 worldShift;

    // 时间增量
    private float deltaTime;

    void Start()
    {

    }

    private void Awake()
    {
        Initialize();
    }

    void Update()
    {
        deltaTime = Time.deltaTime;
        UpdateFollowCenter();
        ComputeWorldShift();
        UpdateInteractorBuffer();
        RunInteractionCompute();
        SetShaderParameters();
    }

    private void OnDestroy()
    {
        ReleaseResources();           // 释放
    }

    // 初始化
    private void Initialize() 
    {
        if (Instance != null && Instance != this)   // 多余销毁
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        CreateInteractionRTs();       // 建 RT
        CreateInteractorBuffer();     // 建 Buffer
        CacheKernels();               // 建 Kernels
        lastManagerPosition = followTarget != null ? followTarget.position : transform.position;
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

    // 创建一张RT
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

    // 初始化RT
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
        GL.Clear(true, true, new Color(0.5f, 0.5f, 0f, 0f));
        RenderTexture.active = prev;
    }

    // 创建Buffer
    private void CreateInteractorBuffer()
    {
        // 每个 Interactor = 2 个 float4（32字节），与 Shader 的 GrassInteractorData 结构体一致
        interactorData = new GrassInteractorData[MaxInteractors];
        interactorBuffer = new ComputeBuffer(MaxInteractors, sizeof(float) * 8, ComputeBufferType.Default);
    }

    // 缓存 Kernel 索引
    private void CacheKernels()
    {
        decayKernel = grassInteractionCS.FindKernel("Decay");
        shiftKernel = grassInteractionCS.FindKernel("ShiftAndRemap");
        writeKernel = grassInteractionCS.FindKernel("WriteTrail");
    }

    // 互动跟随角色
    private void UpdateFollowCenter()
    {
        if (followTarget != null)
            worldCenter = new Vector2(followTarget.position.x, followTarget.position.z);
    }

    // 计算位移
    private void ComputeWorldShift()
    {
        if (followTarget != null)
        {
            Vector3 followPos = followTarget.position;
            Vector3 positionOffset = followPos - lastManagerPosition;
            worldShift = new Vector2(positionOffset.x, positionOffset.z);
            lastManagerPosition = followPos;
        }
        else
        {
            Vector3 positionOffset = transform.position - lastManagerPosition;
            worldShift = new Vector2(positionOffset.x, positionOffset.z);
            lastManagerPosition = transform.position;
        }
    }

    // 上传数据到 Buffer
    private void UpdateInteractorBuffer()
    {
        activeInteractorCount = 0;
        for (int i = 0; i < interactors.Count && activeInteractorCount < MaxInteractors; i++)
        {
            if (interactors[i] == null) continue;
            PackInteractorData(interactorData, activeInteractorCount, interactors[i]);
            activeInteractorCount++;
        }
        interactorBuffer.SetData(interactorData);
    }

    // 打包
    private void PackInteractorData(GrassInteractorData[] data, int index, GrassInteractor inter)
    {
        var p = inter.currentPosition;
        var v = inter.Velocity;
        data[index].positionRadius = new Vector4(p.x, p.y, p.z, inter.radius);
        data[index].parameters = new Vector4(inter.strength, inter.bendAmount, v.x, v.z);
    }

    // Ping-Pong
    private void RunInteractionCompute()
    {
        int readIndex = currentRTIndex;
        int writeIndex = (currentRTIndex + 1) % 2;

        RenderTexture readRT = interactionRTs[readIndex];
        RenderTexture writeRT = interactionRTs[writeIndex];

        int threadGroupsX = Mathf.CeilToInt(textureResolution / 8f);
        int threadGroupsY = Mathf.CeilToInt(textureResolution / 8f);

        DispatchDecay(readRT, writeRT, threadGroupsX, threadGroupsY);
        DispatchShiftAndRemap(writeRT, readRT, threadGroupsX, threadGroupsY);
        DispatchWriteTrail(readRT, writeRT, threadGroupsX, threadGroupsY);

        currentRTIndex = writeIndex;
    }

    // 衰减 kernel
    private void DispatchDecay(RenderTexture readRT, RenderTexture writeRT, int tx, int ty)
    {
        grassInteractionCS.SetTexture(decayKernel, "_ReadRT", readRT);
        grassInteractionCS.SetTexture(decayKernel, "_WriteRT", writeRT);
        grassInteractionCS.SetFloat("_DecaySpeed", decaySpeed);
        grassInteractionCS.SetFloat("_DeltaTime", deltaTime);   // 若有需要可补上
        grassInteractionCS.SetInt("_TextureResolution", textureResolution);
        grassInteractionCS.Dispatch(decayKernel, tx, ty, 1);
    }

    // kernel 平移重映射
    private void DispatchShiftAndRemap(RenderTexture readRT, RenderTexture writeRT, int tx, int ty)
    {
        grassInteractionCS.SetTexture(shiftKernel, "_ReadRT_Sampler", readRT);  // ← 新增：供采样
        grassInteractionCS.SetTexture(shiftKernel, "_ReadRT", readRT);
        grassInteractionCS.SetTexture(shiftKernel, "_WriteRT", writeRT);
        grassInteractionCS.SetVector("_WorldCenter", (Vector4)worldCenter);
        grassInteractionCS.SetVector("_WorldSize", (Vector4)worldSize);
        grassInteractionCS.SetVector("_WorldShift", (Vector4)worldShift);
        grassInteractionCS.SetInt("_TextureResolution", textureResolution);
        grassInteractionCS.Dispatch(shiftKernel, tx, ty, 1);
    }

    // 写入轨迹 kernel
    private void DispatchWriteTrail(RenderTexture readRT, RenderTexture writeRT, int tx, int ty)
    {
        grassInteractionCS.SetTexture(writeKernel, "_ReadRT", readRT);    // 读平移衰减后的结果
        grassInteractionCS.SetTexture(writeKernel, "_WriteRT", writeRT); // 写最终结果
        grassInteractionCS.SetBuffer(writeKernel, "_Interactors", interactorBuffer);
        grassInteractionCS.SetInt("_InteractorCount", activeInteractorCount);
        grassInteractionCS.SetInt("_TextureResolution", textureResolution);
        grassInteractionCS.Dispatch(writeKernel, tx, ty, 1);
    }

    // 暴漏全局参数
    private void SetShaderParameters()
    {
        Shader.SetGlobalTexture("_GrassInteractionRT", interactionRTs[currentRTIndex]);
        Shader.SetGlobalBuffer("_GrassInteractors", interactorBuffer);
        Shader.SetGlobalVector("_GrassWorldCenter", worldCenter);
        Shader.SetGlobalVector("_GrassWorldSize", worldSize);
        Shader.SetGlobalInt("_GrassInteractorCount", activeInteractorCount); 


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
