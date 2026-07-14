using UnityEngine;

[System.Serializable]
public class FirePointData
{
    public string id;
    public Vector3 position;
    public float ignitionTime;
    public float extinctionTime;
    public bool hasSpawned;
    public bool hasExtinguished;
    public GameObject fireInstance;
}