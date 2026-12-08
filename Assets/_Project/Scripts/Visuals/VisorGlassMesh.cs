using UnityEngine;

namespace Hadal.Visuals
{
    /// <summary>
    /// Процедурная чаша стекла визора в пространстве камеры: края на глубине depth (сразу за near plane),
    /// центр выпирает вперёд. Покрывает обзор до ±74° по горизонтали и ±65° по вертикали: хватает для FOV 75–85
    /// и мониторов до 32:9. Шейдер стекла работает в экранных UV, поэтому подойдёт и модель шлема от художника.
    /// </summary>
    public static class VisorGlassMesh
    {
        public static Mesh Build(float nearClip, int columns = 24, int rows = 14)
        {
            float depth = Mathf.Max(nearClip * 1.6f, 0.06f);
            float halfW = depth * 3.6f, halfH = depth * 2.2f, bulge = depth * 0.35f;

            var verts = new Vector3[(columns + 1) * (rows + 1)];
            var uvs = new Vector2[verts.Length];
            for (int y = 0, i = 0; y <= rows; y++)
                for (int x = 0; x <= columns; x++, i++)
                {
                    float u = x / (float)columns, v = y / (float)rows;
                    float su = u * 2f - 1f, sv = v * 2f - 1f;
                    verts[i] = new Vector3(su * halfW, sv * halfH, depth + bulge * (1f - su * su) * (1f - sv * sv));
                    uvs[i] = new Vector2(u, v);
                }

            var tris = new int[columns * rows * 6];
            for (int y = 0, t = 0, i = 0; y < rows; y++, i++)
                for (int x = 0; x < columns; x++, i++, t += 6)
                {
                    tris[t] = i; tris[t + 1] = i + columns + 1; tris[t + 2] = i + 1;
                    tris[t + 3] = i + 1; tris[t + 4] = i + columns + 1; tris[t + 5] = i + columns + 2;
                }

            var mesh = new Mesh { name = "VisorGlass (procedural)", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
