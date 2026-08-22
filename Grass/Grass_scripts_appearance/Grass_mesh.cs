using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GrassSystem
{
    public class GrassMesh
    {
        public static Mesh CreateHighLODMesh()
        {
            Mesh mesh = new Mesh();

            // 单颗草数据
            // 顶点
            mesh.vertices = new Vector3[]
            {
            new Vector3(0.000000f, 0.015599f, 0.003445f),
            new Vector3(0.000000f, 0.000000f, -0.003444f),
            new Vector3(0.000000f, 0.000000f, 0.003444f),
            new Vector3(0.000000f, 0.015599f, -0.003445f),
            new Vector3(0.000000f, 0.027249f, -0.003193f),
            new Vector3(0.000000f, 0.027249f, 0.003193f),
            new Vector3(0.000000f, 0.038111f, -0.002942f),
            new Vector3(0.000000f, 0.038111f, 0.002942f),
            new Vector3(0.000000f, 0.047325f, -0.002620f),
            new Vector3(0.000000f, 0.047325f, 0.002620f),
            new Vector3(0.000000f, 0.055531f, -0.002338f),
            new Vector3(0.000000f, 0.055531f, 0.002338f),
            new Vector3(0.000000f, 0.063064f, -0.001728f),
            new Vector3(0.000000f, 0.063064f, 0.001728f),
            new Vector3(0.000000f, 0.070819f, 0.000000f)
            };

            // 面数据
            mesh.triangles = new int[]
            {
            0,  1,  2,
            0,  3,  1,
            0,  4,  3,
            0,  5,  4,
            5,  6,  4,
            5,  7,  6,
            7,  8,  6,
            7,  9,  8,
            9,  10, 8,
            9,  11, 10,
            12, 10, 11,
            11, 13, 12,
            13, 14, 12
            };

            // 顶点色数据
            mesh.colors = new Color[]
            {
            new Color(0.141177f, 0.000000f, 0.000000f, 1.000000f),
            new Color(0.000000f, 1.000000f, 0.000000f, 1.000000f),
            new Color(0.000000f, 0.000000f, 0.000000f, 1.000000f),
            new Color(0.141177f, 1.000000f, 0.000000f, 1.000000f),
            new Color(0.286275f, 1.000000f, 0.000000f, 1.000000f),
            new Color(0.286275f, 0.000000f, 0.000000f, 1.000000f),
            new Color(0.427451f, 1.000000f, 0.000000f, 1.000000f),
            new Color(0.427451f, 0.000000f, 0.000000f, 1.000000f),
            new Color(0.572549f, 1.000000f, 0.000000f, 1.000000f),
            new Color(0.572549f, 0.000000f, 0.000000f, 1.000000f),
            new Color(0.713726f, 1.000000f, 0.000000f, 1.000000f),
            new Color(0.713726f, 0.000000f, 0.000000f, 1.000000f),
            new Color(0.858824f, 1.000000f, 0.000000f, 1.000000f),
            new Color(0.858824f, 0.000000f, 0.000000f, 1.000000f),
            new Color(1.000000f, 0.498039f, 0.000000f, 1.000000f)
            };

            // UV数据
            mesh.uv = new Vector2[]
            {
            new Vector2(0.450011f, 0.220262f),
            new Vector2(0.550490f, 0.000000f),
            new Vector2(0.450038f, 0.000000f),
            new Vector2(0.550516f, 0.220262f),
            new Vector2(0.546832f, 0.384773f),
            new Vector2(0.453695f, 0.384773f),
            new Vector2(0.543177f, 0.538140f),
            new Vector2(0.457350f, 0.538140f),
            new Vector2(0.538472f, 0.668258f),
            new Vector2(0.462055f, 0.668258f),
            new Vector2(0.534360f, 0.784132f),
            new Vector2(0.466167f, 0.784132f),
            new Vector2(0.525474f, 0.890497f),
            new Vector2(0.475053f, 0.890497f),
            new Vector2(0.500264f, 1.000000f)
            };

            // 计算包围盒、法线、切线
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();

            //返回mesh
            return mesh;
        }

        // 创建低面数LOD草叶网格
        public static Mesh CreateLowLODMesh()
        {
            Mesh mesh = new Mesh();

            // 低面数草叶：7个顶点
            mesh.vertices = new Vector3[]
            {
            new Vector3(0.000000f, 0.00000f, -0.03444f),  // 草根右侧(G=1)
            new Vector3(0.000000f, 0.00000f,  0.03444f),  // 草根左侧(G=0)
            new Vector3(0.000000f, 0.27249f, -0.03193f),  // 草叶中下右侧(G=1)
            new Vector3(0.000000f, 0.27249f,  0.03193f),  // 草叶中下左侧(G=0)
            new Vector3(0.000000f, 0.47325f, -0.02620f),  // 草叶中上右侧(G=1)
            new Vector3(0.000000f, 0.47325f,  0.02620f),  // 草叶中上左侧(G=0)
            new Vector3(0.000000f, 0.70819f,  0.00000f)   // 草尖
            };

            // 5个三角形，共15个索引
            mesh.triangles = new int[]
            {
            3, 0, 1,       // 草根到中下
            3, 2, 0,
            5, 2, 3,       // 中下到中上
            5, 4, 2,
            5, 6, 4        // 中上到草尖
            };

            // R通道表示贝塞尔曲线参数t
            // G通道表示草叶左右两侧
            mesh.colors = new Color[]
            {
            new Color(0.000000f, 1.000000f, 0.000000f, 1.000000f),
            new Color(0.000000f, 0.000000f, 0.000000f, 1.000000f),
            new Color(0.286275f, 1.000000f, 0.000000f, 1.000000f),
            new Color(0.286275f, 0.000000f, 0.000000f, 1.000000f),
            new Color(0.572549f, 1.000000f, 0.000000f, 1.000000f),
            new Color(0.572549f, 0.000000f, 0.000000f, 1.000000f),
            new Color(1.000000f, 0.498039f, 0.000000f, 1.000000f)
            };

            // 草叶贴图UV
            mesh.uv = new Vector2[]
            {
            new Vector2(0.550490f, 0.000000f),
            new Vector2(0.450038f, 0.000000f),
            new Vector2(0.546832f, 0.384773f),
            new Vector2(0.453695f, 0.384773f),
            new Vector2(0.538472f, 0.668258f),
            new Vector2(0.462055f, 0.668258f),
            new Vector2(0.500264f, 1.000000f)
            };

            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();

            return mesh;
        }
    }
}
