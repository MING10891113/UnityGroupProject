using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 玩家的腳步聲：走路時一步一聲，按住 Shift 疾走時步伐比較快、比較大聲，蹲著走很小聲。
/// 依腳下地板的材質換聲音（木頭／磁磚石頭／地毯）。聲音在 Resources/Footsteps/（Kenney Impact Sounds，CC0）。
/// GameManager 會在遊戲開始時自動把這個元件加到玩家身上。
/// </summary>
public class PlayerFootsteps : MonoBehaviour
{
    [Tooltip("走路時每步間隔（秒）")] public float walkInterval = 0.5f;
    [Tooltip("疾走時每步間隔（秒）")] public float runInterval = 0.3f;
    [Tooltip("蹲著走時每步間隔（秒）")] public float crouchInterval = 0.7f;
    [Range(0f, 1f)] public float walkVolume = 0.35f;
    [Range(0f, 1f)] public float runVolume = 0.65f;
    [Range(0f, 1f)] public float crouchVolume = 0.12f;

    readonly Dictionary<string, AudioClip[]> sets = new Dictionary<string, AudioClip[]>();
    AudioSource source;
    Rigidbody body;
    Collider col;
    PlayerStamina stamina;
    PlayerCrouch crouch;
    float nextStep;
    int lastIndex = -1;

    void Start()
    {
        foreach (var kind in new[] { "wood", "concrete", "carpet" })
        {
            var list = new List<AudioClip>();
            for (int i = 0; i < 10; i++)
            {
                var c = Resources.Load<AudioClip>($"Footsteps/footstep_{kind}_{i:000}");
                if (c != null) list.Add(c);
            }
            if (list.Count > 0) sets[kind] = list.ToArray();
        }
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;   // the player's own steps: not 3D
        body = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
        stamina = GetComponent<PlayerStamina>();
        crouch = GetComponent<PlayerCrouch>();
    }

    void Update()
    {
        if (sets.Count == 0 || GameMenu.IsPaused) return;
        var gm = GameManager.Instance;
        if (gm != null && gm.State != GameManager.GameState.Playing) return;

        bool input = Mathf.Abs(Input.GetAxisRaw("Horizontal")) + Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.1f;
        Vector3 v = body != null ? body.velocity : Vector3.zero; v.y = 0f;
        if (!input || v.magnitude < 0.2f || !OnGround(out string kind)) { nextStep = Mathf.Min(nextStep, Time.time + 0.12f); return; }
        if (Time.time < nextStep) return;

        bool crouching = crouch != null && crouch.IsCrouching;
        bool running = stamina != null && stamina.IsSprinting;
        float interval = crouching ? crouchInterval : running ? runInterval : walkInterval;
        float volume = crouching ? crouchVolume : running ? runVolume : walkVolume;
        nextStep = Time.time + interval;

        var clips = sets.TryGetValue(kind, out var k) ? k : sets.ContainsKey("wood") ? sets["wood"] : null;
        if (clips == null) foreach (var s in sets.Values) { clips = s; break; }
        int idx = Random.Range(0, clips.Length);
        if (clips.Length > 1 && idx == lastIndex) idx = (idx + 1) % clips.Length;   // no same sound twice in a row
        lastIndex = idx;
        source.pitch = Random.Range(0.92f, 1.08f) * (running ? 1.05f : 1f);
        source.PlayOneShot(clips[idx], volume);
    }

    /// <summary>Standing on something? And what kind of floor it is (by its material name).</summary>
    bool OnGround(out string kind)
    {
        kind = "wood";
        Bounds b = col != null ? col.bounds : new Bounds(transform.position, Vector3.one);
        Vector3 from = new Vector3(b.center.x, b.min.y + 0.2f, b.center.z);
        foreach (var hit in Physics.RaycastAll(from, Vector3.down, 0.5f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider == col || hit.transform.IsChildOf(transform)) continue;
            var r = hit.collider.GetComponent<Renderer>();
            string n = ((r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "") + " " + hit.collider.name).ToLowerInvariant();
            if (n.Contains("carpet") || n.Contains("rug") || n.Contains("velvet")) kind = "carpet";
            else if (n.Contains("tile") || n.Contains("stone") || n.Contains("concrete") || n.Contains("slate")
                     || n.Contains("marble") || n.Contains("kitchen") || n.Contains("toilet") || n.Contains("bath")) kind = "concrete";
            return true;
        }
        return false;
    }
}
