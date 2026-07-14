using UnityEngine;

[System.Serializable]
public class WindEntry
{
    public float minute;
    public float wind_speed;
    public float wind_direction;

    public Vector3 ToVector3()
    {
        float radians = Mathf.Deg2Rad * (270f - wind_direction);
        float x = wind_speed * Mathf.Cos(radians);
        float z = wind_speed * Mathf.Sin(radians);
        return new Vector3(x, 0f, z);
    }
}