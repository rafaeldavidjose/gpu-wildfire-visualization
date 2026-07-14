using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;
using Unity.Profiling;

public class PerformanceLogger : MonoBehaviour
{
    [System.Serializable]
    public class SimplePerformanceData
    {
        public float time;
        public float frameRate;
        public float totalMemoryMB;
        public float cpuFrameTimeMS;
        public float gpuFrameTimeMS;
        public int fireEventCount;
        public int activeFireObjects;
    }

    [Header("Minimal Logging Settings")]
    public bool isLogging = false;
    public float logInterval = 0.2f;
    public float logDuration = 10.0f;
    
    private List<SimplePerformanceData> performanceHistory = new List<SimplePerformanceData>();
    private float lastLogTime = 0f;
    private float loggingStartTime = 0f;
    private FirePointFromJsonViewer fireManager;
    private ProfilerRecorder gpuTimeRecorder;

    void Start()
    {
        gpuTimeRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "GPU Frame Time");
        fireManager = FindFirstObjectByType<FirePointFromJsonViewer>();
        Debug.Log("Performance Logger started with REAL GPU tracking!");
        Debug.Log("Controls: L = Toggle Logging, E = Export CSV");
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.L))
        {
            ToggleLogging();
        }
        
        if (Input.GetKeyDown(KeyCode.E))
        {
            ExportToCSV();
        }

        if (isLogging && Time.time - lastLogTime >= logInterval)
        {
            LogMinimalData();
            lastLogTime = Time.time;
            
            if (Time.time - loggingStartTime >= logDuration)
            {
                ToggleLogging();
                Debug.Log($"⏰ Auto-stopped after {logDuration} seconds");
            }
        }
    }

    void LogMinimalData()
    {
        float gpuTime = 0f;
        if (gpuTimeRecorder.Valid && gpuTimeRecorder.Count > 0)
        {
            gpuTime = gpuTimeRecorder.LastValue / 1000000f;
        }
        
        float relativeTime = Time.time - loggingStartTime;
        
        var data = new SimplePerformanceData
        {
            time = relativeTime,
            frameRate = 1.0f / Time.unscaledDeltaTime,
            totalMemoryMB = Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f),
            cpuFrameTimeMS = Time.unscaledDeltaTime * 1000f,
            gpuFrameTimeMS = gpuTime, // 0 when the profiler recorder has no valid sample; excluded from GPU statistics

            fireEventCount = GetFireCountFast(),
            activeFireObjects = GetActiveFireObjects()
        };
        
        performanceHistory.Add(data);
        
        if (performanceHistory.Count > 1000)
        {
            performanceHistory.RemoveAt(0);
        }
    }
    
    int GetFireCountFast()
    {
        if (fireManager != null)
        {
            return fireManager.transform.childCount;
        }
        return 0;
    }

    int GetActiveFireObjects()
    {
        GameObject[] fireObjects = GameObject.FindGameObjectsWithTag("Fire");
        int activeCount = 0;
        
        foreach (GameObject fireObj in fireObjects)
        {
            if (fireObj.activeInHierarchy)
            {
                activeCount++;
            }
        }
        
        return activeCount;
    }

    public void ToggleLogging()
    {
        isLogging = !isLogging;
        
        if (isLogging)
        {
            loggingStartTime = Time.time;
            lastLogTime = Time.time;
            performanceHistory.Clear();
            Debug.Log("🟢 Logging STARTED - Timer reset to 0");
        }
        else
        {
            float totalDuration = performanceHistory.Count > 0 ? 
                performanceHistory[performanceHistory.Count - 1].time : 0f;
            Debug.Log($"🔴 Logging STOPPED - Duration: {totalDuration:F1}s, Points: {performanceHistory.Count}");
        }
    }

    public void ExportToCSV()
    {
        if (performanceHistory.Count == 0)
        {
            Debug.LogWarning("No data to export!");
            return;
        }

        string timestamp = System.DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        string fileName = $"performance_{timestamp}.csv";
        
        string outputDir = Path.Combine(Application.dataPath, "..", "PerformanceExports");
        Directory.CreateDirectory(outputDir);
        string filePath = Path.Combine(outputDir, fileName);

        try
        {
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            
            using (StreamWriter writer = new StreamWriter(filePath))
            {
                writer.WriteLine("Time(s),FrameRate(FPS),TotalMemory(MB),CPUFrameTime(ms),GPUFrameTime(ms),FireEventCount,ActiveFireObjects");
                
                foreach (var data in performanceHistory)
                {
                    writer.WriteLine(string.Format(culture,
                                   "{0:F3},{1:F1},{2:F2},{3:F3},{4:F3},{5},{6}",
                                   data.time,
                                   data.frameRate,
                                   data.totalMemoryMB,
                                   data.cpuFrameTimeMS,
                                   data.gpuFrameTimeMS,
                                   data.fireEventCount,
                                   data.activeFireObjects));
                }
            }
            
            Debug.Log($"✅ Exported {performanceHistory.Count} points to: {filePath}");
            
            #if UNITY_EDITOR_WIN
            System.Diagnostics.Process.Start("explorer.exe", outputDir.Replace('/', '\\'));
            #endif
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Export failed: {e.Message}");
        }
    }

    void OnGUI()
    {
        if (GUI.Button(new Rect(10, 10, 100, 30), isLogging ? "Stop (L)" : "Start (L)"))
        {
            ToggleLogging();
        }
        
        if (GUI.Button(new Rect(115, 10, 100, 30), "Export (E)"))
        {
            ExportToCSV();
        }
        
        GUI.Label(new Rect(10, 45, 300, 20), $"Points: {performanceHistory.Count}");
        
        if (performanceHistory.Count > 0)
        {
            var latest = performanceHistory[performanceHistory.Count - 1];
            GUI.Label(new Rect(10, 65, 300, 20), $"FPS: {latest.frameRate:F1} | Memory: {latest.totalMemoryMB:F0}MB | Time: {latest.time:F1}s");
            GUI.Label(new Rect(10, 85, 300, 20), $"CPU: {latest.cpuFrameTimeMS:F1}ms | GPU: {latest.gpuFrameTimeMS:F1}ms");
            GUI.Label(new Rect(10, 105, 300, 20), $"Fire Events: {latest.fireEventCount} | Active Objects: {latest.activeFireObjects}");
        }
    }
}