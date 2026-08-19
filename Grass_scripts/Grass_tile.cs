using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Grass_tile : MonoBehaviour
{
    // Tile 结构体
    struct Tile
    {
        public Terrain terrain;        // 对应地形
        public Bounds bounds;          // 世界包围盒
        public Vector2Int gridPosition;// 网格坐标
        public Tile(Terrain t, Bounds b, Vector2Int pos)
        {
            terrain = t;
            bounds = b;
            gridPosition = pos;
        }
    }


    void Start()
    {
        
    }

    void Update()
    {
        
    }
}
