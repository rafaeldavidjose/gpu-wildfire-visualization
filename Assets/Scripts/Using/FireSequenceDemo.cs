using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public class FireSequenceDemo : MonoBehaviour
{
    [Header("Prefabs")]
    [SerializeField] private GameObject firePrefab;
    [SerializeField] private GameObject ashPrefab;
    [SerializeField] private GameObject ashDecalPrefab;
    
    [Header("Timing Settings")]
    [SerializeField] private float ignitionDuration = 1.5f;
    [SerializeField] private float activeDuration = 2f;         
    [SerializeField] private float extinctionDuration = 1.5f;   
    [SerializeField] private float ashDuration = 1f;            
    
    [Header("Scale Settings")]
    [SerializeField] private float scaleMultiplier = 1f; 
    
    [Header("Debug")]
    [SerializeField] private bool autoStart = true;
    [SerializeField] private bool showPhaseLabels = true;
    
    private GameObject currentFire;
    private GameObject currentAsh;
    private GameObject currentDecal;
    private string currentPhase = "Idle";
    
    void Start()
    {
        if (autoStart)
        {
            StartFireSequence();
        }
    }
    
    [ContextMenu("Start Fire Sequence")]
    public void StartFireSequence()
    {
        StartCoroutine(FireSequenceCoroutine());
    }
    
    [ContextMenu("Reset Demo")]
    public void ResetDemo()
    {
        StopAllCoroutines();
        CleanupObjects();
        currentPhase = "Idle";
    }
    
    private IEnumerator FireSequenceCoroutine()
    {
        CleanupObjects();
        
        
        currentPhase = "Ignition";
        Debug.Log("🔥 Phase A: Fire Ignition Started");
        
        currentFire = Instantiate(firePrefab, transform.position, transform.rotation);
        currentFire.transform.localScale = Vector3.one * 0.001f; 
        
        
        ConfigureFireVFX(currentFire);
        
        yield return StartCoroutine(ScaleFireUp(currentFire, ignitionDuration));
        
        
        currentPhase = "Active Fire";
        Debug.Log("🔥 Phase B: Active Fire");
        
        yield return new WaitForSeconds(activeDuration);
        
        
        currentPhase = "Extinction";
        Debug.Log("🔥 Phase C: Fire Extinction Started");
        
        
        Vector3 currentFireScale = currentFire.transform.localScale;
        currentAsh = Instantiate(ashPrefab, transform.position, transform.rotation);
        currentAsh.transform.localScale = Vector3.one * 0.001f;
        
        
        StartCoroutine(ScaleAshUp(currentAsh, currentFireScale, extinctionDuration));
        yield return StartCoroutine(ScaleFireDown(currentFire, extinctionDuration));
        
        
        if (currentFire != null)
        {
            Destroy(currentFire);
        }
        
        
        currentPhase = "Ashes";
        Debug.Log("🔥 Phase D: Ashes and Decals");
        
        
        Vector3 decalPosition = transform.position + Vector3.up * 0.05f;
        Quaternion decalRotation = Quaternion.Euler(90, 0, Random.Range(0f, 360f));
        currentDecal = Instantiate(ashDecalPrefab, decalPosition, decalRotation);
        
        
        var projector = currentDecal.GetComponent<DecalProjector>();
        if (projector != null)
        {
            projector.fadeFactor = 0f;
            StartCoroutine(FadeInDecal(projector, 0.5f));
        }
        
        yield return new WaitForSeconds(ashDuration);
        
        currentPhase = "Complete";
        Debug.Log("✅ Fire sequence completed!");
    }
    
    private IEnumerator ScaleFireUp(GameObject fire, float duration)
    {
        if (fire == null) yield break;
        
        float elapsed = 0f;
        Vector3 initialScale = fire.transform.localScale;
        Vector3 targetScale = firePrefab.transform.localScale * scaleMultiplier; 
        
        while (elapsed < duration && fire != null)
        {
            elapsed += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / duration);
            
            fire.transform.localScale = Vector3.Lerp(initialScale, targetScale, normalizedTime);
            
            
            ConfigureFireVFXProgressive(fire, normalizedTime, targetScale);
            
            yield return null;
        }
        
        if (fire != null)
        {
            fire.transform.localScale = targetScale;
        }
    }
    
    private IEnumerator ScaleFireDown(GameObject fire, float duration)
    {
        if (fire == null) yield break;
        
        float elapsed = 0f;
        Vector3 startScale = fire.transform.localScale;
        Vector3 endScale = Vector3.one * 0.001f; 
        
        while (elapsed < duration && fire != null)
        {
            elapsed += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / duration);
            
            fire.transform.localScale = Vector3.Lerp(startScale, endScale, normalizedTime);
            
            
            ConfigureFireVFXExtinction(fire, 1f - normalizedTime);
            
            yield return null;
        }
    }
    
    private IEnumerator ScaleAshUp(GameObject ash, Vector3 targetScale, float duration)
    {
        if (ash == null) yield break;
        
        float elapsed = 0f;
        Vector3 startScale = ash.transform.localScale;
        
        while (elapsed < duration && ash != null)
        {
            elapsed += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / duration);
            
            ash.transform.localScale = Vector3.Lerp(startScale, targetScale, normalizedTime);
            
            
            ConfigureAshVFX(ash, normalizedTime);
            
            yield return null;
        }
        
        if (ash != null)
        {
            ash.transform.localScale = targetScale;
        }
    }
    
    private IEnumerator FadeInDecal(DecalProjector projector, float duration)
    {
        if (projector == null) yield break;
        
        float elapsed = 0f;
        
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / duration);
            
            projector.fadeFactor = Mathf.Lerp(0f, 0.9f, normalizedTime); 
            
            yield return null;
        }
        
        projector.fadeFactor = 0.9f;
    }
    
    private void ConfigureFireVFX(GameObject fire)
    {
        
        var vfx = fire.GetComponentInChildren<UnityEngine.VFX.VisualEffect>();
        if (vfx != null)
        {
            vfx.SetFloat("FlamesRate", Random.Range(20f, 40f));
            vfx.SetVector3("FlamesVelocity", new Vector3(Random.Range(0.05f, 0.2f), Random.Range(0.8f, 1.2f), Random.Range(0.05f, 0.2f)));
            vfx.SetVector3("WindForce", Vector3.zero);
            vfx.SetFloat("SmokeRate", Random.Range(10f, 20f));
            vfx.SetVector3("SmokeVelocity", new Vector3(Random.Range(0.05f, 0.2f), Random.Range(1.5f, 2.0f), Random.Range(0.05f, 0.2f)));
            vfx.SetFloat("SmokeSize", Random.Range(1.5f, 2.5f));
            vfx.SetFloat("SmokeLifetime", Random.Range(1.5f, 2.5f));
        }
    }
    
    private void ConfigureFireVFXProgressive(GameObject fire, float scaleRatio, Vector3 targetScale)
    {
        
        var vfx = fire.GetComponentInChildren<UnityEngine.VFX.VisualEffect>();
        if (vfx != null)
        {
            vfx.SetFloat("FlamesRate", Mathf.Lerp(5f, Random.Range(20f, 40f), scaleRatio));
            vfx.SetFloat("SmokeRate", Mathf.Lerp(2f, Random.Range(10f, 20f), scaleRatio));
        }
    }
    
    private void ConfigureFireVFXExtinction(GameObject fire, float inverseRatio)
    {
        
        var vfx = fire.GetComponentInChildren<UnityEngine.VFX.VisualEffect>();
        if (vfx != null)
        {
            vfx.SetFloat("FlamesRate", Mathf.Lerp(5f, 30f, inverseRatio));
            vfx.SetFloat("SmokeRate", Mathf.Lerp(2f, 15f, inverseRatio));
        }
    }
    
    private void ConfigureAshVFX(GameObject ash, float progress)
    {
        
        var vfx = ash.GetComponent<UnityEngine.VFX.VisualEffect>();
        if (vfx != null)
        {
            vfx.SetFloat("EmissionRate", Mathf.Lerp(5f, 30f, progress));
        }
    }
    
    private void CleanupObjects()
    {
        if (currentFire != null)
        {
            Destroy(currentFire);
            currentFire = null;
        }
        
        if (currentAsh != null)
        {
            Destroy(currentAsh);
            currentAsh = null;
        }
        
        if (currentDecal != null)
        {
            Destroy(currentDecal);
            currentDecal = null;
        }
    }
    
    void OnGUI()
    {
        if (!showPhaseLabels) return;
        
        GUI.color = Color.white;
        GUI.Label(new Rect(10, 10, 200, 30), $"Current Phase: {currentPhase}");
        
        if (GUI.Button(new Rect(10, 50, 120, 30), "Start Sequence"))
        {
            StartFireSequence();
        }
        
        if (GUI.Button(new Rect(140, 50, 80, 30), "Reset"))
        {
            ResetDemo();
        }
    }
}