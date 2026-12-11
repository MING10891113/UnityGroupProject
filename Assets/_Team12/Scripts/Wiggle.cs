using UnityEngine;

/// <summary>Swings an object back and forth around a local axis (e.g. the lucky cat's waving paw).</summary>
public class Wiggle : MonoBehaviour
{
    public Vector3 axis = Vector3.right;
    public float angle = 25f;
    public float speed = 3f;
    Quaternion start;

    void Start() => start = transform.localRotation;

    void Update() => transform.localRotation = start * Quaternion.AngleAxis(Mathf.Sin(Time.time * speed) * angle, axis);
}
