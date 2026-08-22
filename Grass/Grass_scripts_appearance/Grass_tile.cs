using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class Grass : MonoBehaviour
{
    private struct Tile
    {
        public Terrain terrain;
        public Bounds bounds;
        public Vector2Int gridPosition;
        public float spaceMultiplier;      // 间距倍数
        public int xResolutionDivisor;     // X分辨率除数
        public int zResolutionDivisor;     // Z分辨率除数

        public Tile(Terrain t, Bounds b, Vector2Int pos, float mul = 1, int xd = 1, int zd = 1)
        {
            terrain = t;
            bounds = b;
            gridPosition = pos;
            spaceMultiplier = mul;         // 默认1
            xResolutionDivisor = xd;       // 默认1
            zResolutionDivisor = zd;       // 默认1
        }   
    }
}