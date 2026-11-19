using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class ObstaclesManager : MonoBehaviour
{
    //[Header("CSV File Path")]
    private string filePath0 = @"Assets/logger/obstacleLogger/task1_FPVAR_test.csv";
    private string filePath1 = @"Assets/logger/obstacleLogger/task1_FPVAR_v1.csv";
    private string filePath2 = @"Assets/logger/obstacleLogger/task1_FPVAR_v2.csv";
    private string filePath3 = @"Assets/logger/obstacleLogger/task1_FPVAR_v3.csv";
    private string filePath4 = @"Assets/logger/obstacleLogger/task1_FPVAR_v4.csv";
    public string[] csvFiles;
    public string filePath;

    [Header("Cube Texture")]
    public Texture2D cubeTexture;  // 在 Inspector 拖入你的 texture

    private GameObject obstacleParent;
    private Mesh doubleSidedMesh;
    private Material obstacleMaterial;
    public List<GameObject> obstacles = new List<GameObject>();

    void Awake()
    {
        // 初始化 CSV 路徑陣列
        csvFiles = new string[] {filePath0, filePath1, filePath2, filePath3, filePath4};

        // 建立一個空物件當容器
        obstacleParent = new GameObject("ObstacleParent");
    }

    // 呼叫這個函數把下拉選單選到的 index 對應到完整路徑
    public void SetCSVFileByIndex(int index)
    {
        if (index >= 0 && index < csvFiles.Length)
        {
            filePath = csvFiles[index];
            Debug.Log("Selected : " + filePath);

            // 清除舊的障礙物
            ClearObstacles();

            // 讀取 CSV 並建立新障礙物
            ReadCSVAndCreateCubes(filePath);
        }
    }

    void ReadCSVAndCreateCubes(string path)
    {
        if (!File.Exists(path))
        {
            Debug.LogError("CSV 檔案不存在: " + path);
            return;
        }

        string[] lines = File.ReadAllLines(path);

        for (int i = 1; i < lines.Length; i++)
        {
            string[] data = lines[i].Split(',');
            if (data.Length < 7) continue;

            float centerX = float.Parse(data[0]);
            float centerY = float.Parse(data[1]);
            float centerZ = float.Parse(data[2]);
            float width = float.Parse(data[3]);
            float length = float.Parse(data[4]);
            float height = float.Parse(data[5]);
            float rotation = float.Parse(data[6]);

            CreateCube(centerX, centerY, centerZ, width, length, height, rotation);
        }
    }

    void CreateCube(float x, float y, float z, float width, float length, float height, float rotation)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        if (doubleSidedMesh == null)
            doubleSidedMesh = CreateDoubleSidedMesh(cube.GetComponent<MeshFilter>().sharedMesh);
        cube.GetComponent<MeshFilter>().sharedMesh = doubleSidedMesh;
        cube.layer = LayerMask.NameToLayer("930");
        cube.tag = "obstacle";

        cube.transform.position = new Vector3(x, y, z);
        cube.transform.localScale = new Vector3(width, height, length);
        cube.transform.rotation = Quaternion.Euler(0, rotation, 0);

        // 建立材質並套上 Texture
        if (cubeTexture != null)
        {
            if (obstacleMaterial == null) obstacleMaterial = new Material(Shader.Find("Standard"));
            obstacleMaterial.mainTexture = cubeTexture;
            cube.GetComponent<Renderer>().sharedMaterial = obstacleMaterial;
        }

        cube.transform.SetParent(obstacleParent.transform);
        obstacles.Add(cube);
    }

    void ClearObstacles()
    {
        obstacles.Clear();
        foreach (Transform child in obstacleParent.transform)
            Destroy(child.gameObject);
    }

    private static Mesh CreateDoubleSidedMesh(Mesh source)
    {
        Vector3[] vertices = source.vertices;
        Vector3[] normals = source.normals;
        Vector2[] uv = source.uv;
        Vector4[] tangents = source.tangents;
        int n = vertices.Length;
        var bothVertices = new Vector3[n * 2];
        var bothNormals = new Vector3[n * 2];
        var bothUV = new Vector2[n * 2];
        var bothTangents = new Vector4[n * 2];
        for (int i = 0; i < n; i++)
        {
            bothVertices[i] = bothVertices[i + n] = vertices[i];
            bothNormals[i] = normals[i];
            bothNormals[i + n] = -normals[i];
            bothUV[i] = bothUV[i + n] = uv[i];
            if (tangents.Length == n)
            {
                bothTangents[i] = tangents[i];
                bothTangents[i + n] = new Vector4(tangents[i].x, tangents[i].y, tangents[i].z, -tangents[i].w);
            }
        }
        int[] front = source.triangles;
        int[] triangles = new int[front.Length * 2];
        System.Array.Copy(front, triangles, front.Length);
        for (int i = 0; i < front.Length; i += 3)
        {
            triangles[front.Length + i] = front[i] + n;
            triangles[front.Length + i + 1] = front[i + 2] + n;
            triangles[front.Length + i + 2] = front[i + 1] + n;
        }
        var mesh = new Mesh { name = "Double-sided obstacle cube" };
        mesh.vertices = bothVertices;
        mesh.normals = bothNormals;
        mesh.uv = bothUV;
        if (tangents.Length == n) mesh.tangents = bothTangents;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    private void OnDestroy()
    {
        if (doubleSidedMesh) Destroy(doubleSidedMesh);
        if (obstacleMaterial) Destroy(obstacleMaterial);
        if (obstacleParent) Destroy(obstacleParent);
    }
}
