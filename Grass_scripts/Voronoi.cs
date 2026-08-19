using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Voronoi : MonoBehaviour
{

    [SerializeField]
    private Material voronoiMaterial;   // 用Voronoi.shader的材质
    [SerializeField]
    private int textureWidth = 512;     // 纹理宽
    [SerializeField]
    private int textureHeight = 512;    // 纹理高
    [Range(1, 60)] public int numClumps = 30;            // Voronoi块数量
    [Range(1, 20)] public int numClumpTypes = 4;         // 簇的类型数量
    private RenderTexture voronoiRenderTexture;          // 存储Voronoi图的RT


    // Start is called before the first frame update
    void Start()
    {
        // 创建RT
        voronoiRenderTexture = new RenderTexture(textureWidth, textureHeight, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
        voronoiRenderTexture.Create();
    }

    // Update is called once per frame
    void Update()
    {
        // 传输参数到shader
        voronoiMaterial.SetInt("_NumClumps", numClumps);
        voronoiMaterial.SetInt("_NumClumpTypes", numClumpTypes);
        Graphics.Blit(null, voronoiRenderTexture, voronoiMaterial, 0);  // 不读取纹理, 目标纹理, 材质, pass索引
    }

    private void OnGUI()
    {
        GUI.DrawTexture(new Rect(20, 20, 512, 512), voronoiRenderTexture, ScaleMode.ScaleToFit);
    }

    void OnDestroy()
    {
        // 资源释放
        if (voronoiRenderTexture != null)
        {
            voronoiRenderTexture.Release();
            if (Application.isPlaying) Destroy(voronoiRenderTexture);
            else DestroyImmediate(voronoiRenderTexture);
        }
    }
}
