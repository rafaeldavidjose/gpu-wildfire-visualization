using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using NaughtyAttributes;

public class Perlin : MonoBehaviour
{
    [SerializeField]
    private Terrain terrain;

    private enum TerrainSource { PerlinNoise, JsonFile }

    [SerializeField]
    [Dropdown(nameof(terrainSourceOptions))]
    private TerrainSource terrainSource = TerrainSource.PerlinNoise;

    private readonly DropdownList<TerrainSource> terrainSourceOptions = new()
    {
        { "Perlin Noise", TerrainSource.PerlinNoise },
        { "JSON Heightmap", TerrainSource.JsonFile }
    };

    [SerializeField] [ShowAssetPreview] [ReadOnly]
    private Texture2D heightmapTexture;

    private float[,] heights;
    private float[,] jsonHeightMap;
    private int jsonWidth = 0;
    private int jsonHeight = 0;

    [SerializeField]
    private float perlinTileSize = 10f;

    [SerializeField]
    private PostProcess postProcessing = PostProcess.None;

    [SerializeField] [Range(0, 1)] [ShowIf(nameof(PostNormalize))]
    private float maxPostHeight = 1f;

    [SerializeField] [ShowIf(nameof(PostScale))]
    private float scaleFactor = 1f;

    private float maxHeight;

    private enum PostProcess { None, Normalize, Scale }

    public bool PostNormalize => postProcessing == PostProcess.Normalize;
    public bool PostScale => postProcessing == PostProcess.Scale;
    private bool UsingPerlin => terrainSource == TerrainSource.PerlinNoise;
    private bool UsingJson => terrainSource == TerrainSource.JsonFile;

    private float[,] Heights
    {
        get
        {
            if (heights == null)
            {
                int resolution = terrain.terrainData.heightmapResolution;
                heights = new float[resolution, resolution];
                maxHeight = 0;
            }
            return heights;
        }
    }

    private void UpdateHeighmapResolution()
    {
        SceneView.lastActiveSceneView.Frame(terrain.terrainData.bounds);
        heights = null;
    }

    private void Normalize(float[,] heightmap, float maxHeight = 1f)
    {
        int xdim = heightmap.GetLength(0);
        int ydim = heightmap.GetLength(1);
        float min = float.MaxValue;
        float max = float.MinValue;

        for (int i = 0; i < xdim; i++)
            for (int j = 0; j < ydim; j++)
            {
                float val = heightmap[i, j];
                if (val < min) min = val;
                if (val > max) max = val;
            }

        if (max - min > 0)
        {
            for (int i = 0; i < xdim; i++)
                for (int j = 0; j < ydim; j++)
                    heightmap[i, j] = maxHeight * (heightmap[i, j] - min) / (max - min);
        }
    }

    private void ApplyPostProcessing(float[,] heightmap)
    {
        if (PostNormalize) Normalize(heightmap, maxPostHeight);
        else if (PostScale)
        {
            int xdim = heightmap.GetLength(0);
            int ydim = heightmap.GetLength(1);
            for (int i = 0; i < xdim; i++)
                for (int j = 0; j < ydim; j++)
                    heightmap[i, j] *= scaleFactor;
        }
    }

    private void UpdateHeightMapTexture()
    {
        int xdim = Heights.GetLength(0);
        int ydim = Heights.GetLength(1);
        heightmapTexture = new Texture2D(xdim, ydim);

        for (int x = 0; x < xdim; x++)
            for (int y = 0; y < ydim; y++)
            {
                float g = heights[x, y];
                heightmapTexture.SetPixel(x, y, new Color(g, g, g));
            }

        heightmapTexture.Apply();
    }

    [Button("Load HeightMap from JSON", enabledMode: EButtonEnableMode.Editor)]
    [ShowIf(nameof(UsingJson))]
    private void LoadHeightMapFromJson()
    {
        string path = EditorUtility.OpenFilePanel("Select Heightmap JSON", "", "json");
        if (string.IsNullOrEmpty(path)) return;

        try
        {
            string jsonContent = File.ReadAllText(path);
            HeightMapData loadedData = JsonUtility.FromJson<HeightMapData>(jsonContent);
            jsonWidth = loadedData.width;
            jsonHeight = loadedData.height;
            jsonHeightMap = new float[jsonWidth, jsonHeight];

            for (int i = 0; i < jsonWidth; i++)
                for (int j = 0; j < jsonHeight; j++)
                    jsonHeightMap[i, j] = loadedData.data[i * jsonHeight + j];

            Debug.Log($"Heightmap loaded: {jsonWidth}x{jsonHeight}. Now click 'Generate'.");
        }
        catch (Exception e)
        {
            Debug.LogError($"Failed to load heightmap JSON: {e.Message}");
        }
    }

    [Button("Generate", enabledMode: EButtonEnableMode.Editor)]
    private void Generate()
    {
        UpdateHeighmapResolution();
        int res = terrain.terrainData.heightmapResolution;

        if (UsingJson)
        {
            if (jsonHeightMap == null)
            {
                Debug.LogError("No JSON heightmap loaded! Load a JSON file first.");
                return;
            }

            if (jsonWidth != res || jsonHeight != res)
            {
                Debug.LogWarning($"JSON size ({jsonWidth}x{jsonHeight}) does not match terrain resolution ({res}x{res}). Resizing...");
                jsonHeightMap = ResizeHeightmap(jsonHeightMap, res, res);
            }

            heights = jsonHeightMap;
        }
        else
        {
            heights = new float[res, res];
            maxHeight = 0;
            for (int i = 0; i < res; i++)
                for (int j = 0; j < res; j++)
                {
                    float h = Mathf.PerlinNoise(perlinTileSize * i / res, perlinTileSize * j / res);
                    heights[i, j] = h;
                    if (h > maxHeight) maxHeight = h;
                }
        }

        ApplyPostProcessing(heights);
        terrain.terrainData.SetHeights(0, 0, heights);
        UpdateHeightMapTexture();
    }

    private float[,] ResizeHeightmap(float[,] original, int newWidth, int newHeight)
    {
        float[,] resized = new float[newWidth, newHeight];
        int oldWidth = original.GetLength(0);
        int oldHeight = original.GetLength(1);

        for (int x = 0; x < newWidth; x++)
            for (int y = 0; y < newHeight; y++)
            {
                float gx = x * (oldWidth - 1f) / (newWidth - 1f);
                float gy = y * (oldHeight - 1f) / (newHeight - 1f);
                int x0 = Mathf.FloorToInt(gx);
                int y0 = Mathf.FloorToInt(gy);
                int x1 = Mathf.Min(x0 + 1, oldWidth - 1);
                int y1 = Mathf.Min(y0 + 1, oldHeight - 1);

                float tx = gx - x0;
                float ty = gy - y0;

                float bl = original[x0, y0];
                float br = original[x1, y0];
                float tl = original[x0, y1];
                float tr = original[x1, y1];

                float b = Mathf.Lerp(bl, br, tx);
                float t = Mathf.Lerp(tl, tr, tx);
                resized[x, y] = Mathf.Lerp(b, t, ty);
            }

        return resized;
    }
}