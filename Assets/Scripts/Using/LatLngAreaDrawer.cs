using UnityEngine;

public class LatLngAreaDrawer : MonoBehaviour
{
    [Header("Latitude and Longitude Bounds")]
    [SerializeField] private float minLatitude = 38.0f;
    [SerializeField] private float maxLatitude = 38.005f;
    [SerializeField] private float minLongitude = -9.2f;
    [SerializeField] private float maxLongitude = -9.195f;

    [Header("Terrain Reference")]
    [SerializeField] private Terrain terrain;

    [Header("Scale Settings")]
    [SerializeField] private float realWorldScale = 100f; // 1 Unity unit = 100 meters

    public float MinLatitude => minLatitude;
    public float MaxLatitude => maxLatitude;
    public float MinLongitude => minLongitude;
    public float MaxLongitude => maxLongitude;
    public float RealWorldScale => realWorldScale;

    public Vector3 LatLngToWorld(float lat, float lng)
    {
        float deltaLat = lat - minLatitude;
        float deltaLng = lng - minLongitude;

        float latMean = (minLatitude + maxLatitude) / 2f;
        float latRad = Mathf.Deg2Rad * latMean;

        // Fórmulas precisas para metros por grau
        float metersPerDegLat = 111132.92f 
                            - 559.82f * Mathf.Cos(2 * latRad)
                            + 1.175f * Mathf.Cos(4 * latRad)
                            - 0.0023f * Mathf.Cos(6 * latRad);

        float metersPerDegLon = 111412.84f * Mathf.Cos(latRad)
                            - 93.5f * Mathf.Cos(3 * latRad)
                            + 0.118f * Mathf.Cos(5 * latRad);

        float x = (deltaLng * metersPerDegLon) / realWorldScale;
        float z = (deltaLat * metersPerDegLat) / realWorldScale;

        Vector3 position = new Vector3(x, 0, z);
        position.y = terrain.SampleHeight(position) + terrain.transform.position.y;

        return terrain.transform.position + position;
    }

    private void OnDrawGizmos()
    {
        if (terrain == null) return;

        Vector3 bottomLeft = LatLngToWorld(minLatitude, minLongitude);
        Vector3 bottomRight = LatLngToWorld(minLatitude, maxLongitude);
        Vector3 topRight = LatLngToWorld(maxLatitude, maxLongitude);
        Vector3 topLeft = LatLngToWorld(maxLatitude, minLongitude);

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(bottomLeft, bottomRight);
        Gizmos.DrawLine(bottomRight, topRight);
        Gizmos.DrawLine(topRight, topLeft);
        Gizmos.DrawLine(topLeft, bottomLeft);
    }
}