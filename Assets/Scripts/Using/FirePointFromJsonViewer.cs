using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
using NaughtyAttributes;
using TMPro;
using Newtonsoft.Json.Linq;
using UnityEngine.Rendering.Universal;

public class FirePointFromJsonViewer : MonoBehaviour
{
    [Header("Terrain Settings")]
    [SerializeField] private Terrain terrain;
    [SerializeField] private LatLngAreaDrawer areaDrawer;

    [Header("Simulation")]
    [Range(0.3f, 60f)]
    [SerializeField] private float simulationMinuteToSeconds = 1f; // 1 minute of simulation time = 1 second in real time
    [SerializeField] private TextMeshProUGUI simulationTimerText;
    [SerializeField] private bool enableWind = true;

    [Header("Fire Settings")]
    [SerializeField] private GameObject firePrefab;

    [Header("Animation Settings")]
    [SerializeField] private float baseTransitionTime = 5f;  // Base duration for both animations: appearance and extinction
    [Tooltip("Animation curve to control fire growth")]
    [SerializeField] private AnimationCurve fireGrowthCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [Tooltip("Animation curve to control fire extinction")]
    [SerializeField] private AnimationCurve fireExtinctionCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [SerializeField] private float scaleMultiplier = 1f; // Multiplier for fire scale

    [Header("Extinction Settings")]
    [SerializeField] private GameObject ashPrefab;
    [SerializeField] private GameObject ashDecalPrefab;
    [SerializeField] private float ashFadeInDuration = 3f;
    [SerializeField] private float ashFadeOutDelay = 5f;
    [SerializeField] private float ashFadeOutDuration = 3f;

    private List<FirePointData> firePoints = new();
    private Dictionary<string, float> extinctionTimes = new();
    private Dictionary<GameObject, GameObject> fireToAshMap = new();
    private Dictionary<GameObject, GameObject> fireToDecalMap = new();
    private List<WindEntry> windEntries = new();
    private float currentSimulationTime = 0f;
    private float minIgnitionTime = float.MaxValue;
    private float maxIgnitionTime = float.MinValue;

    // Object pooling
    private Queue<GameObject> firePool = new();
    private Queue<GameObject> ashPool = new();
    private Queue<GameObject> decalPool = new();
    private const int INITIAL_POOL_SIZE = 300;
    
    // Cached components
    private Dictionary<GameObject, UnityEngine.VFX.VisualEffect> fireVFXCache = new();
    private Dictionary<GameObject, UnityEngine.VFX.VisualEffect> ashVFXCache = new();
    private Dictionary<GameObject, DecalProjector> decalProjectorCache = new();

    // Optimization for simulation
    private int nextFireIndex = 0;
    private Vector3 lastAppliedWind = Vector3.zero;
    
    private const string SavedIgnitionJsonKey = "SavedFirePointJson";
    private const string SavedExtinctionJsonKey = "SavedExtinctionPointJson";
    private const string SavedWindJsonKey = "SavedWindDataJson";

    void Start()
    {
        // Initialize animation curves if they're null
        if (fireGrowthCurve == null)
        {
            fireGrowthCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        }

        if (fireExtinctionCurve == null)
        {
            fireExtinctionCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        }
        
        InitializeObjectPools();
        LoadSavedFirePoints();
        LoadWindFromPrefs();
        StartCoroutine(RunSimulation());
    }

    private void InitializeObjectPools()
    {
        for (int i = 0; i < INITIAL_POOL_SIZE; i++)
        {
            if (firePrefab != null)
            {
                GameObject fire = Instantiate(firePrefab);
                fire.SetActive(false);
                firePool.Enqueue(fire);
                
                var vfx = fire.GetComponentInChildren<UnityEngine.VFX.VisualEffect>();
                if (vfx != null) fireVFXCache[fire] = vfx;
            }

            if (ashPrefab != null)
            {
                GameObject ash = Instantiate(ashPrefab);
                ash.SetActive(false);
                ashPool.Enqueue(ash);
                
                var vfx = ash.GetComponent<UnityEngine.VFX.VisualEffect>();
                if (vfx != null) ashVFXCache[ash] = vfx;
            }

            if (ashDecalPrefab != null)
            {
                GameObject decal = Instantiate(ashDecalPrefab);
                decal.SetActive(false);
                decalPool.Enqueue(decal);
                
                var projector = decal.GetComponent<DecalProjector>();
                if (projector != null) decalProjectorCache[decal] = projector;
            }
        }
    }

    [Button("Load Fire Ignition JSON", EButtonEnableMode.Editor)]
    private void LoadFirePointsFromJson()
    {
#if UNITY_EDITOR
        string filePath = EditorUtility.OpenFilePanel("Select fire_ignition_data.json", "", "json");

        if (string.IsNullOrEmpty(filePath))
        {
            Debug.LogWarning("No file selected.");
            return;
        }

        string jsonData = File.ReadAllText(filePath);
        SaveJson(jsonData, SavedIgnitionJsonKey);
        ParseFirePoints(jsonData);
#endif
    }

    [Button("Load Fire Extinction JSON", EButtonEnableMode.Editor)]
    private void LoadFireExtinctionFromJson()
    {
#if UNITY_EDITOR
        string filePath = EditorUtility.OpenFilePanel("Select fire_extinction_data.json", "", "json");

        if (string.IsNullOrEmpty(filePath))
        {
            Debug.LogWarning("No file selected.");
            return;
        }

        string jsonData = File.ReadAllText(filePath);
        SaveJson(jsonData, SavedExtinctionJsonKey);
        ParseExtinctionTimes(jsonData);
#endif
    }

    [Button("Load Wind JSON", EButtonEnableMode.Editor)]
    private void LoadWindDataFromJson()
    {
#if UNITY_EDITOR
        string filePath = EditorUtility.OpenFilePanel("Select wind_data.json", "", "json");

        if (string.IsNullOrEmpty(filePath))
        {
            Debug.LogWarning("No wind file selected.");
            return;
        }

        string jsonData = File.ReadAllText(filePath);
        SaveJson(jsonData, SavedWindJsonKey);
        ParseWindData(jsonData);
#endif
    }

    private void LoadSavedFirePoints()
    {
        if (PlayerPrefs.HasKey(SavedIgnitionJsonKey))
        {
            string savedJson = PlayerPrefs.GetString(SavedIgnitionJsonKey);
            ParseFirePoints(savedJson);
        }

        if (PlayerPrefs.HasKey(SavedExtinctionJsonKey))
        {
            string savedJson = PlayerPrefs.GetString(SavedExtinctionJsonKey);
            ParseExtinctionTimes(savedJson);
        }
    }

    private void LoadWindFromPrefs()
    {
        if (PlayerPrefs.HasKey(SavedWindJsonKey))
        {
            string savedJson = PlayerPrefs.GetString(SavedWindJsonKey);
            ParseWindData(savedJson);
        }
        else
        {
            Debug.LogWarning("⚠️ No wind data found in PlayerPrefs. Load it via the Editor button.");
        }
    }

    private void SaveJson(string jsonData, string key)
    {
        PlayerPrefs.SetString(key, jsonData);
        PlayerPrefs.Save();
    }

    private void ParseFirePoints(string jsonData)
    {
        firePoints.Clear();
        nextFireIndex = 0;

        JObject root = JObject.Parse(jsonData);

        foreach (var pair in root)
        {
            string id = pair.Key;
            JObject entry = (JObject)pair.Value;

            string timeString = entry["time"]?.ToString() ?? "0H:0M";

            float ignitionTime = ConvertTimeToMinutes(timeString);

            JArray polygon = (JArray)entry["polygon"];
            if (polygon == null || polygon.Count == 0)
                continue;

            float lat = (float)polygon[0]["lat"];
            float lng = (float)polygon[0]["long"];

            Vector3 position = ConvertLatLngToUnity(lat, lng);

            firePoints.Add(new FirePointData
            {
                id = id,
                position = position,
                ignitionTime = ignitionTime,
                extinctionTime = float.MaxValue, // Default value, will be updated if extinction data exists
                hasSpawned = false,
                hasExtinguished = false,
                fireInstance = null
            });
        }

        firePoints.Sort((a, b) => a.ignitionTime.CompareTo(b.ignitionTime));
        Debug.Log($"✅ Loaded {firePoints.Count} fire points.");

        // Pre-calculate min/max for gizmos
        foreach (var fp in firePoints)
        {
            if (fp.ignitionTime < minIgnitionTime) minIgnitionTime = fp.ignitionTime;
            if (fp.ignitionTime > maxIgnitionTime) maxIgnitionTime = fp.ignitionTime;
        }

        // Apply extinction times if they exist
        UpdateFirePointsWithExtinctionTimes();
    }

    private void ParseExtinctionTimes(string jsonData)
    {
        extinctionTimes.Clear();

        JObject root = JObject.Parse(jsonData);

        foreach (var pair in root)
        {
            string id = pair.Key;
            JObject entry = (JObject)pair.Value;

            string timeString = entry["time"]?.ToString() ?? "0H:0M";
            float extinctionTime = ConvertTimeToMinutes(timeString);

            extinctionTimes[id] = extinctionTime;
        }

        Debug.Log($"✅ Loaded {extinctionTimes.Count} extinction times.");

        // Update existing fire points if they exist
        UpdateFirePointsWithExtinctionTimes();
    }

    private void ParseWindData(string jsonData)
    {
        JArray array = JArray.Parse(jsonData);
        windEntries.Clear();

        foreach (var entry in array)
        {
            windEntries.Add(new WindEntry
            {
                minute = entry.Value<float>("minute"),
                wind_speed = entry.Value<float>("wind_speed"),
                wind_direction = entry.Value<float>("wind_direction")
            });
        }

        Debug.Log($"✅ Loaded {windEntries.Count} wind entries.");
    }

    private void UpdateFirePointsWithExtinctionTimes()
    {
        if (firePoints.Count == 0 || extinctionTimes.Count == 0)
            return;

        foreach (var firePoint in firePoints)
        {
            if (extinctionTimes.TryGetValue(firePoint.id, out float extinctionTime))
            {
                firePoint.extinctionTime = extinctionTime;
            }
        }
    }

    private float ConvertTimeToMinutes(string time)
    {
        string[] parts = time.Split(':');
        int h = int.Parse(parts[0].Replace("H", ""));
        int m = int.Parse(parts[1].Replace("M", ""));
        return h * 60 + m;
    }

    private Vector2 ConvertLatLngToLocalXZ(float lat, float lng)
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

        return new Vector2(x, z);
    }

    private Vector3 ConvertLatLngToUnity(float lat, float lng)
    {
        Vector2 xz = ConvertLatLngToLocalXZ(lat, lng);

        Vector3 position = new Vector3(xz.x, 0, xz.y);
        position.y = terrain.SampleHeight(position) + terrain.transform.position.y;

        return terrain.transform.position + position;
    }

    [Button("Export Transformed Coordinates CSV", EButtonEnableMode.Editor)]
    private void ExportTransformedCoordinates()
    {
#if UNITY_EDITOR
        string filePath = EditorUtility.OpenFilePanel("Select fire ignition or polygon JSON", "", "json");
        if (string.IsNullOrEmpty(filePath))
        {
            Debug.LogWarning("No file selected.");
            return;
        }

        string outPath = EditorUtility.SaveFilePanel("Save transformed coordinates CSV", "", "transformed_coordinates.csv", "csv");
        if (string.IsNullOrEmpty(outPath))
            return;

        JObject root = JObject.Parse(File.ReadAllText(filePath));
        float scale = areaDrawer.RealWorldScale;
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        int count = 0;

        using (StreamWriter writer = new StreamWriter(outPath))
        {
            writer.WriteLine("id,vertex,lat,lng,x_m,z_m");

            foreach (var pair in root)
            {
                JArray polygon = (JArray)((JObject)pair.Value)["polygon"];
                if (polygon == null)
                    continue;

                for (int v = 0; v < polygon.Count; v++)
                {
                    float lat = (float)polygon[v]["lat"];
                    float lng = (float)polygon[v]["long"];
                    Vector2 xz = ConvertLatLngToLocalXZ(lat, lng);

                    writer.WriteLine(string.Format(culture, "{0},{1},{2:R},{3:R},{4:R},{5:R}",
                        pair.Key, v, lat, lng, xz.x * scale, xz.y * scale));
                    count++;
                }
            }
        }

        Debug.Log($"✅ Exported {count} transformed coordinates to: {outPath}");
#endif
    }

    private void OnDrawGizmosSelected()
    {
        if (firePoints == null || firePoints.Count == 0 || terrain == null)
            return;

        // Only recalculate if not done or if playing in editor
        if (minIgnitionTime == float.MaxValue || maxIgnitionTime == float.MinValue)
        {
            foreach (var fp in firePoints)
            {
                if (fp.ignitionTime < minIgnitionTime) minIgnitionTime = fp.ignitionTime;
                if (fp.ignitionTime > maxIgnitionTime) maxIgnitionTime = fp.ignitionTime;
            }
        }

        // Batch matrix for faster gizmo rendering
        Matrix4x4 originalMatrix = Gizmos.matrix;
        Gizmos.color = Color.white;

        foreach (var point in firePoints)
        {
            float t = Mathf.InverseLerp(minIgnitionTime, maxIgnitionTime, point.ignitionTime);
            Gizmos.color = Color.LerpUnclamped(Color.yellow, Color.red, t);

            // Small cube is cheaper than sphere and faster to draw
            Gizmos.DrawCube(point.position, Vector3.one * 0.01f);
        }

        Gizmos.matrix = originalMatrix;
    }

    IEnumerator RunSimulation()
    {
        float lastUpdate = Time.time;
        float uiUpdateInterval = 0.1f;
        float lastUIUpdate = 0f;

        while (true)
        {
            float elapsed = Time.time - lastUpdate;
            lastUpdate = Time.time;
            currentSimulationTime += elapsed / simulationMinuteToSeconds;

            // Update UI less frequently
            if (Time.time - lastUIUpdate > uiUpdateInterval)
            {
                UpdateSimulationTimerUI();
                lastUIUpdate = Time.time;
            }

            // Handle ignition of new fire points (optimized)
            while (nextFireIndex < firePoints.Count && firePoints[nextFireIndex].ignitionTime <= currentSimulationTime)
            {
                var point = firePoints[nextFireIndex];
                if (!point.hasSpawned)
                {
                    point.fireInstance = SpawnFireAtPoint(point);
                    point.hasSpawned = true;
                }
                nextFireIndex++;
            }

            // Handle extinction of existing fires
            for (int i = 0; i < nextFireIndex; i++)
            {
                var point = firePoints[i];
                if (point.hasSpawned && !point.hasExtinguished &&
                    currentSimulationTime >= point.extinctionTime &&
                    point.extinctionTime < float.MaxValue &&
                    point.fireInstance != null)
                {
                    point.hasExtinguished = true;
                    StartCoroutine(HandleFireExtinction(point));
                }
            }

            // Propagate wind changes to all active fire instances
            if (enableWind)
            {
                Vector3 currentWind = GetCurrentWindForce();
                if (currentWind != lastAppliedWind)
                {
                    lastAppliedWind = currentWind;
                    for (int i = 0; i < nextFireIndex; i++)
                    {
                        var point = firePoints[i];
                        if (point.hasSpawned && !point.hasExtinguished && point.fireInstance != null &&
                            fireVFXCache.TryGetValue(point.fireInstance, out var vfx))
                        {
                            vfx.SetVector3("WindForce", currentWind);
                        }
                    }
                }
            }

            yield return null;
        }
    }

    private GameObject GetFromPool(Queue<GameObject> pool, GameObject prefab)
    {
        GameObject obj = null;
        
        if (pool.Count > 0)
        {
            obj = pool.Dequeue();
        }
        else
        {
            obj = Instantiate(prefab);
            
            if (prefab == firePrefab)
            {
                var vfx = obj.GetComponentInChildren<UnityEngine.VFX.VisualEffect>();
                if (vfx != null) fireVFXCache[obj] = vfx;
            }
            else if (prefab == ashPrefab)
            {
                var vfx = obj.GetComponent<UnityEngine.VFX.VisualEffect>();
                if (vfx != null) ashVFXCache[obj] = vfx;
            }
            else if (prefab == ashDecalPrefab)
            {
                var projector = obj.GetComponent<DecalProjector>();
                if (projector != null) decalProjectorCache[obj] = projector;
            }
        }
        
        obj.SetActive(true);
        return obj;
    }

    private void ReturnToPool(GameObject obj, Queue<GameObject> pool)
    {
        if (obj != null)
        {
            obj.SetActive(false);
            pool.Enqueue(obj);
        }
    }

    private GameObject SpawnFireAtPoint(FirePointData point)
    {
        try
        {
            // Always spawn a fire for each point regardless of proximity
            GameObject fire = GetFromPool(firePool, firePrefab);
            fire.transform.position = point.position;
            fire.transform.rotation = GetTerrainRotation(point.position);
            fire.transform.localScale = Vector3.one * 0.001f; // Start with very small scale, not zero to avoid issues

            // Apply random variation to VFX parameters for visual diversity
            if (fireVFXCache.TryGetValue(fire, out var fireVFX))
            {
                fireVFX.SetFloat("FlamesRate", Random.Range(20f, 40f));
                fireVFX.SetVector3("FlamesVelocity", new Vector3(Random.Range(0.05f, 0.2f), Random.Range(0.8f, 1.2f), Random.Range(0.05f, 0.2f)));
                fireVFX.SetVector3("WindForce", GetCurrentWindForce());
                fireVFX.SetFloat("SmokeRate", Random.Range(10f, 20f));
                fireVFX.SetVector3("SmokeVelocity", new Vector3(Random.Range(0.05f, 0.2f), Random.Range(1.5f, 2.0f), Random.Range(0.05f, 0.2f)));
                fireVFX.SetFloat("SmokeSize", Random.Range(1.5f, 2.5f));
                fireVFX.SetFloat("SmokeLifetime", Random.Range(1.5f, 2.5f));
            }

            // Use adjusted transition time based on simulation speed
            float adjustedTransitionTime = GetAdjustedTransitionTime();
            // Apply scale multiplier to the target scale
            Vector3 targetScale = firePrefab.transform.localScale * scaleMultiplier;

            StartCoroutine(ScaleFireOverTime(fire, targetScale, adjustedTransitionTime));
            return fire;
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Error spawning fire at point {point.id}: {e.Message}");
            return null;
        }
    }

    // Get transition time adjusted for simulation speed
    private float GetAdjustedTransitionTime()
    {
        // If simulation is faster (smaller value), animations should be faster too
        // If simulationMinuteToSeconds = 0.5 (2x speed), transitions should be half as long
        float speedFactor = Mathf.Max(0.1f, simulationMinuteToSeconds);
        return baseTransitionTime * speedFactor;
    }

    IEnumerator ScaleFireOverTime(GameObject fireInstance, Vector3 targetScale, float duration)
    {
        if (fireInstance == null) yield break;

        float elapsed = 0f;
        Vector3 initialScale = fireInstance.transform.localScale;

        while (elapsed < duration && fireInstance != null)
        {
            elapsed += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / duration);

            // Use animation curve for smoother and more controllable growth
            float curvedProgress = fireGrowthCurve.Evaluate(normalizedTime);

            if (fireInstance == null) yield break;

            fireInstance.transform.localScale = Vector3.Lerp(initialScale, targetScale, curvedProgress);

            // Gradually adjust VFX parameters based on scale
            if (fireVFXCache.TryGetValue(fireInstance, out var fireVFX))
            {
                // Scale VFX parameters based on current size
                float scaleRatio = fireInstance.transform.localScale.x / targetScale.x;

                // Adjust rates based on current size
                fireVFX.SetFloat("FlamesRate", Mathf.Lerp(5f, Random.Range(20f, 40f), scaleRatio));
                fireVFX.SetFloat("SmokeRate", Mathf.Lerp(2f, Random.Range(10f, 20f), scaleRatio));
            }

            yield return null;
        }

        if (fireInstance != null)
        {
            fireInstance.transform.localScale = targetScale;
        }
    }

    private Quaternion GetTerrainRotation(Vector3 position)
    {
        Vector3 normal = terrain.terrainData.GetInterpolatedNormal(
            position.x / terrain.terrainData.size.x,
            position.z / terrain.terrainData.size.z
        );
        return Quaternion.FromToRotation(Vector3.up, normal);
    }

    private void UpdateSimulationTimerUI()
    {
        if (simulationTimerText == null) return;

        int minutes = Mathf.FloorToInt(currentSimulationTime / 60);
        int seconds = Mathf.FloorToInt(currentSimulationTime % 60);
        simulationTimerText.text = $"Simulation Time: {minutes:D2}:{seconds:D2}";
    }

    IEnumerator HandleFireExtinction(FirePointData point)
    {
        GameObject fire = point.fireInstance;
        if (fire == null) yield break;

        Vector3 currentFireScale = fire.transform.localScale;
        float adjustedTransitionTime = GetAdjustedTransitionTime();

        // Phase 1: Simultaneous transition - Fire decreases WHILE ashes grow
        GameObject ash = SpawnAsh(fire.transform.position, fire.transform.rotation, currentFireScale);
        fireToAshMap[fire] = ash;

        // Execute both animations simultaneously
        StartCoroutine(ExtinguishFire(fire, currentFireScale, adjustedTransitionTime));
        yield return StartCoroutine(GrowAsh(ash, currentFireScale, adjustedTransitionTime));

        // Destroy the fire instance after the transition is complete
        if (fire != null)
        {
            ReturnToPool(fire, firePool);
        }

        // Phase 2: Spawn decal at ash position when ashes finish growing
        GameObject decal = SpawnDecal(ash.transform.position);
        if (decal != null)
        {
            fireToDecalMap[fire] = decal;
            yield return StartCoroutine(FadeInDecal(decal, ashFadeInDuration));
        }

        // Phase 3: The ashes remain for a while before fading out
        yield return new WaitForSeconds(ashFadeOutDelay);

        // Phase 4: Extinguish the ash after a delay
        if (ash != null)
        {
            yield return StartCoroutine(ExtinguishAsh(ash, ashFadeOutDuration));
        }
    }

    IEnumerator ExtinguishFire(GameObject fire, Vector3 startScale, float duration)
    {
        if (fire == null) yield break;

        float elapsed = 0f;

        while (elapsed < duration && fire != null)
        {
            elapsed += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / duration);
            float curvedProgress = fireExtinctionCurve.Evaluate(normalizedTime);

            fire.transform.localScale = Vector3.Lerp(startScale, Vector3.one * 0.001f, curvedProgress);

            // Gradually reduce VFX parameters
            if (fireVFXCache.TryGetValue(fire, out var fireVFX))
            {
                float inverseRatio = 1f - curvedProgress;
                fireVFX.SetFloat("FlamesRate", Mathf.Lerp(5f, 30f, inverseRatio));
                fireVFX.SetFloat("SmokeRate", Mathf.Lerp(2f, 15f, inverseRatio));
            }

            yield return null;
        }
    }

    GameObject SpawnAsh(Vector3 position, Quaternion rotation, Vector3 targetScale)
    {
        if (ashPrefab == null) return null;

        GameObject ash = GetFromPool(ashPool, ashPrefab);
        ash.transform.position = position;
        ash.transform.rotation = rotation;
        ash.transform.localScale = Vector3.one * 0.001f; // Start very small

        return ash;
    }

    IEnumerator GrowAsh(GameObject ash, Vector3 targetScale, float duration)
    {
        if (ash == null) yield break;

        float elapsed = 0f;
        Vector3 startScale = ash.transform.localScale;

        while (elapsed < duration && ash != null)
        {
            elapsed += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / duration);
            float curvedProgress = fireGrowthCurve.Evaluate(normalizedTime);

            ash.transform.localScale = Vector3.Lerp(startScale, targetScale, curvedProgress);

            // Gradually increase ash VFX parameters
            if (ashVFXCache.TryGetValue(ash, out var ashVFX))
            {
                ashVFX.SetFloat("EmissionRate", Mathf.Lerp(5f, 30f, curvedProgress));
            }

            yield return null;
        }
    }

    GameObject SpawnDecal(Vector3 position)
    {
        if (ashDecalPrefab == null) return null;

        // Position slightly above the ground to avoid z-fighting
        Vector3 decalPosition = position + Vector3.up * 0.05f;
        Quaternion randomRotation = Quaternion.Euler(90, 0, Random.Range(0f, 360f));
        GameObject decal = GetFromPool(decalPool, ashDecalPrefab);
        decal.transform.position = decalPosition;
        decal.transform.rotation = randomRotation;

        // Start with decal invisible
        if (decalProjectorCache.TryGetValue(decal, out var projector))
        {
            projector.fadeFactor = 0f;
        }

        return decal;
    }

    IEnumerator FadeInDecal(GameObject decal, float duration)
    {
        if (decal == null) yield break;

        if (decalProjectorCache.TryGetValue(decal, out var projector))
        {
            float elapsed = 0f;

            while (elapsed < duration && decal != null)
            {
                elapsed += Time.deltaTime;
                float normalizedTime = Mathf.Clamp01(elapsed / duration);
                float curvedProgress = fireGrowthCurve.Evaluate(normalizedTime);

                projector.fadeFactor = Mathf.Lerp(0f, 0.9f, curvedProgress);

                yield return null;
            }

            if (projector != null)
            {
                projector.fadeFactor = 0.9f;
            }
        }
    }

    IEnumerator ExtinguishAsh(GameObject ash, float duration)
    {
        if (ash == null) yield break;

        Vector3 startScale = ash.transform.localScale;
        float elapsed = 0f;

        while (elapsed < duration && ash != null)
        {
            elapsed += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / duration);
            float curvedProgress = fireExtinctionCurve.Evaluate(normalizedTime);

            ash.transform.localScale = Vector3.Lerp(startScale, Vector3.one * 0.001f, curvedProgress);

            // Gradually reduce ash VFX parameters
            if (ashVFXCache.TryGetValue(ash, out var ashVFX))
            {
                float inverseRatio = 1f - curvedProgress;
                ashVFX.SetFloat("EmissionRate", Mathf.Lerp(2f, 30f, inverseRatio));
            }

            yield return null;
        }

        // Destroy the ash after fade out
        if (ash != null)
        {
            ReturnToPool(ash, ashPool);
        }
    }

    private Vector3 GetCurrentWindForce()
    {
        if (!enableWind || windEntries == null || windEntries.Count == 0)
            return Vector3.zero;

        WindEntry latest = windEntries[0];
        foreach (var entry in windEntries)
        {
            if (entry.minute > currentSimulationTime) break;
            latest = entry;
        }

        return latest.ToVector3();
    }
}