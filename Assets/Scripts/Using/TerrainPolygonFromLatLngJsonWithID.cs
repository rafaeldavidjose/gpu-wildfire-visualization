using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor; // For Handles.Label()
using NaughtyAttributes; // For UI buttons in the Inspector
using Newtonsoft.Json.Linq; // For JSON parsing

public class TerrainPolygonFromLatLngJsonWithID : MonoBehaviour
{
    [Header("Terrain Settings")]
    [SerializeField] private Terrain terrain; // Reference to the terrain object
    [SerializeField] private LatLngAreaDrawer areaDrawer;

    private List<TerrainPolygon> polygons = new List<TerrainPolygon>(); // Stores loaded polygons
    private Vector3 firstFirePosition = Vector3.zero;

    private const string SavedJsonKey = "SavedPolygonLatLngJson"; // Key for saving polygons in PlayerPrefs

    void Start()
    {
        LoadSavedPolygons();
    }

    [Button("Load Polygon JSON", enabledMode: EButtonEnableMode.Editor)]
    private void LoadPolygonsFromJson()
    {
#if UNITY_EDITOR
        string filePath = EditorUtility.OpenFilePanel("Select Polygon JSON", "", "json");

        if (string.IsNullOrEmpty(filePath))
        {
            Debug.LogWarning("No file selected.");
            return;
        }

        string jsonData = File.ReadAllText(filePath);
        SaveJson(jsonData);
        ParsePolygons(jsonData);
#endif
    }

    private void LoadSavedPolygons()
    {
        if (PlayerPrefs.HasKey(SavedJsonKey))
        {
            string savedJson = PlayerPrefs.GetString(SavedJsonKey);
            ParsePolygons(savedJson);
        }
    }

    private void SaveJson(string jsonData)
    {
        PlayerPrefs.SetString(SavedJsonKey, jsonData);
        PlayerPrefs.Save();
    }

    private void ParsePolygons(string jsonData)
    {
        polygons.Clear();

        JObject rootObject = JObject.Parse(jsonData);
        Bounds bounds = CalculateGeoBounds(rootObject);
        Vector3 terrainSize = terrain.terrainData.size;
        Vector3 terrainPos = terrain.transform.position;

        float geoWidth = bounds.size.x;
        float geoHeight = bounds.size.y;
        float scaleFactor = Mathf.Min(terrainSize.x / geoWidth, terrainSize.z / geoHeight);

        Vector2 geoCenter = new Vector2(
            (bounds.min.x + bounds.max.x) / 2,
            (bounds.min.y + bounds.max.y) / 2
        );

        Vector2 terrainCenter = new Vector2(
            terrainPos.x + terrainSize.x / 2,
            terrainPos.z + terrainSize.z / 2
        );

        foreach (var pair in rootObject)
        {
            string idString = pair.Key;
            JObject polygonEntry = (JObject)pair.Value;

            int id = int.Parse(idString);
            string timeString = polygonEntry["time"]?.ToString() ?? "0H:0M";
            float fireSpreadTime = ConvertTimeToSeconds(timeString);

            JToken polygonToken = polygonEntry["polygon"];
            List<Vector3> vertices = new List<Vector3>();

            if (id == 0 && polygonToken is JArray singlePointArray && singlePointArray.Count > 0)
            {
                var firstPoint = singlePointArray[0];
                firstFirePosition = ConvertLatLngToUnity(
                    (float)firstPoint["lat"],
                    (float)firstPoint["long"]
                );
                Debug.Log($"🔥 First fire position set at: {firstFirePosition}");
                continue;
            }

            if (polygonToken is JArray polygonArray)
            {
                foreach (var point in polygonArray)
                {
                    Vector3 pointPos = ConvertLatLngToUnity(
                        (float)point["lat"],
                        (float)point["long"]
                    );
                    vertices.Add(pointPos);
                }
            }

            polygons.Add(new TerrainPolygon(id, vertices, fireSpreadTime));
        }

        Debug.Log($"Successfully loaded {polygons.Count} polygons from ID-based JSON.");
    }

    private Bounds CalculateGeoBounds(JObject jsonObject)
    {
        Bounds bounds = new Bounds();
        bool initialized = false;

        foreach (var pair in jsonObject)
        {
            JObject polygonEntry = (JObject)pair.Value;
            JToken polygonToken = polygonEntry["polygon"];

            if (polygonToken is JArray polygonArray)
            {
                foreach (var point in polygonArray)
                {
                    Vector2 geoPoint = new Vector2((float)point["long"], (float)point["lat"]);

                    if (!initialized)
                    {
                        bounds = new Bounds(geoPoint, Vector3.zero);
                        initialized = true;
                    }
                    else
                    {
                        bounds.Encapsulate(geoPoint);
                    }
                }
            }
        }

        return bounds;
    }

    private Vector3 ConvertLatLngToUnity(float lat, float lng)
    {
        float deltaLat = lat - areaDrawer.MinLatitude;
        float deltaLng = lng - areaDrawer.MinLongitude;

        float latMean = (areaDrawer.MinLatitude + areaDrawer.MaxLatitude) / 2f;
        float latRad = Mathf.Deg2Rad * latMean;

        float metersPerDegLat = 111132.92f 
                            - 559.82f * Mathf.Cos(2 * latRad)
                            + 1.175f * Mathf.Cos(4 * latRad)
                            - 0.0023f * Mathf.Cos(6 * latRad);

        float metersPerDegLon = 111412.84f * Mathf.Cos(latRad)
                            - 93.5f * Mathf.Cos(3 * latRad)
                            + 0.118f * Mathf.Cos(5 * latRad);

        float scale = areaDrawer.RealWorldScale;

        float x = (deltaLng * metersPerDegLon) / scale;
        float z = (deltaLat * metersPerDegLat) / scale;

        Vector3 position = new Vector3(x, 0, z);
        position.y = terrain.SampleHeight(position) + terrain.transform.position.y;

        return terrain.transform.position + position;
    }

    private float ConvertTimeToSeconds(string time)
    {
        string[] parts = time.Split(':');
        int hours = int.Parse(parts[0].Replace("H", ""));
        int minutes = int.Parse(parts[1].Replace("M", ""));
        return (hours * 60 + minutes) * 1.0f; // Convert to seconds
    }

    void OnDrawGizmos()
    {
        if (polygons == null || polygons.Count == 0)
            return;

        Gizmos.color = Color.green;

        foreach (var polygon in polygons)
        {
            for (int i = 0; i < polygon.vertices.Count; i++)
            {
                Vector3 start = polygon.vertices[i];
                Vector3 end = polygon.vertices[(i + 1) % polygon.vertices.Count];

                Gizmos.DrawLine(start, end);
            }

            //Vector3 center = GetPolygonCenter(polygon.vertices);
            Gizmos.color = Color.red;
            //Gizmos.DrawSphere(center, 0.5f);

#if UNITY_EDITOR
            //Vector3 labelPosition = center + new Vector3(0, -1.5f, 0);
            // Handles.Label(labelPosition, polygon.id.ToString());
#endif
        }
    }

    private Vector3 GetPolygonCenter(List<Vector3> vertices)
    {
        Vector3 sum = Vector3.zero;
        foreach (var v in vertices) sum += v;
        return sum / vertices.Count;
    }

    public Vector3 GetFirstFirePosition()
    {
        return firstFirePosition;
    }

    public List<TerrainPolygon> GetPolygons()
    {
        return polygons;
    }

    [System.Serializable]
    public class TerrainPolygon
    {
        public int id;
        public List<Vector3> vertices;
        public float fireSpreadTime;

        public TerrainPolygon(int id, List<Vector3> vertices, float fireSpreadTime)
        {
            this.id = id;
            this.vertices = vertices;
            this.fireSpreadTime = fireSpreadTime;
        }
    }
}