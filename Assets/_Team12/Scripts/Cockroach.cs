using UnityEngine;

/// <summary>
/// A cockroach in the kitchen: scuttles around its corner in short dashes, stops, turns, and
/// runs away from the player when they come close. Decoration only (no collider).
/// </summary>
public class Cockroach : MonoBehaviour
{
    public float roamRadius = 0.8f;
    public float speed = 0.6f;
    public float fleeDistance = 1.5f;

    Vector3 home, target;
    float wait;
    Transform player;

    void Start()
    {
        home = transform.position;
        PickTarget();
        var gm = GameManager.Instance;
        if (gm != null) player = gm.player;
        wait = Random.value * 2f;
    }

    void PickTarget()
    {
        var r = Random.insideUnitCircle * roamRadius;
        target = home + new Vector3(r.x, 0f, r.y);
    }

    void Update()
    {
        float s = speed;
        if (player != null)
        {
            Vector3 away = transform.position - player.position; away.y = 0f;
            if (away.magnitude < fleeDistance)
            {
                target = home + away.normalized * roamRadius;   // run to the far side of the corner
                s *= 2.2f; wait = 0f;
            }
        }
        if (wait > 0f) { wait -= Time.deltaTime; return; }

        Vector3 to = target - transform.position; to.y = 0f;
        if (to.magnitude < 0.03f)
        {
            PickTarget();
            wait = Random.Range(0.2f, 1.5f);
            return;
        }
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to.normalized), Time.deltaTime * 12f);
        transform.position += to.normalized * Mathf.Min(s * Time.deltaTime, to.magnitude);
    }
}
