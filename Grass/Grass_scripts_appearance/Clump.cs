using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct ClumpParameters
{
    public float pullToCentre;          // 拉向簇中心
    public float pointInSameDirection;  // 朝向一致性
    public float baseHeight;            // 基础高度
    public float heightRandom;          // 高度随机
    public float baseWidth;             // 基础宽度
    public float widthRandom;           // 宽度随机
    public float baseTilt;              // 基础倾斜度
    public float tiltRandom;            // 倾斜随机
    public float baseBend;              // 基础弯曲度
    public float bendRandom;            // 弯曲随机
}

public class Clump : MonoBehaviour
{
    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
