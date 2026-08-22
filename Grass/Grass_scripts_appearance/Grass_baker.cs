using GrassSystem;                  // 引入刚刚创建的GrassSystem命名空间
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Grass_baker : MonoBehaviour
{
    //渲染材质变量
    public Material material;
    // Start is called before the first frame update
    void Start()
    {
        // 创建一个新的Mesh对象，并将GrassMesh的高LOD网格克隆到该对象中
        var clonedMesh = GrassMesh.CreateHighLODMesh();

        // 将克隆的网格分配给MeshFilter组件，并将材质分配给MeshRenderer组件
        MeshFilter meshFilter = gameObject.AddComponent<MeshFilter>();
        MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();

        // 将克隆的网格和材质分配给MeshFilter和MeshRenderer组件
        meshFilter.sharedMesh = clonedMesh;
        meshRenderer.sharedMaterial = material;
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
