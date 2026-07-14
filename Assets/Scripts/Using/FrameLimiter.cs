using UnityEngine;

public class FrameLimiter : MonoBehaviour
{
    [SerializeField] int targetFps = 200;

    void Awake()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = targetFps;
    }
}
