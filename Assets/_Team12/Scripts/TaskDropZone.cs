using UnityEngine;

/// <summary>
/// Shift task: put the given item down (Q) inside this zone.
///   "端菜" : the food plate from the kitchen pass -> the dining-area table zone.
///   "收桌" : the dirty plate from the VIP table  -> the kitchen return zone.
/// The green marker shows where to go and hides once the task is done or the fire starts.
/// </summary>
public class TaskDropZone : MonoBehaviour
{
    public string taskName = "工作";
    public HoldableItem requiredItem;
    public Vector3 size = new Vector3(3f, 2.5f, 3f);
    public GameObject marker;

    public bool Done { get; private set; }

    void Update()
    {
        var gm = GameManager.Instance;
        if (Done) return;
        if (gm != null && gm.FireStarted) { if (marker != null) marker.SetActive(false); enabled = false; return; }
        if (requiredItem == null || requiredItem.IsHeld) return;

        Vector3 local = transform.InverseTransformPoint(requiredItem.transform.position);
        if (Mathf.Abs(local.x) <= size.x * 0.5f && local.y >= -0.5f && local.y <= size.y &&
            Mathf.Abs(local.z) <= size.z * 0.5f)
        {
            Done = true;
            if (marker != null) marker.SetActive(false);
            if (gm != null) gm.OnShiftTaskDone();
        }
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.6f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(new Vector3(0f, size.y * 0.5f, 0f), size);
    }
}
