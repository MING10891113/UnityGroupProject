using UnityEngine;

/// <summary>
/// 第一人稱移動：WASD 移動、Space 跳躍、滑鼠轉動視角。
///
/// 重力：Unity 預設重力在放大 1.4 倍的場景裡感覺太飄，這裡額外加上 gravityScale 倍的重力，
/// 落下時再加重（fallMultiplier），跳躍高度改用 jumpHeight（公尺）直接算出起跳速度。
///
/// 碰撞體：場景裡的玩家原本是一顆半徑 0.5 的球（只到腰），頭和攝影機會穿進桌面、花盆。
/// 開始遊戲時換成從腳到頭頂的膠囊（不改場景檔，編輯器工具量比例時仍看到原本的球）。
///
/// 為了讓轉動視角不抖動：
/// - Rigidbody 鎖住旋轉（球形碰撞體不會滾動、身體不會傾斜）。
/// - 滑鼠角度只記在變數裡，攝影機在 LateUpdate 直接設定最終角度，
///   身體則在 FixedUpdate 用 MoveRotation 轉向，不和 Rigidbody 的平滑（Interpolate）互相拉扯。
/// - 上下看的角度限制在 ±85 度，不會翻過頭。
/// </summary>
public class PlayerMovement : MonoBehaviour
{
    public float moveSpeed = 5f;
    [Tooltip("跳躍高度（公尺）")]
    public float jumpHeight = 0.9f;
    [Tooltip("重力倍數（1 = Unity 預設的 9.81）")]
    public float gravityScale = 2.2f;
    [Tooltip("往下掉時再乘上的倍數，落地比較俐落")]
    public float fallMultiplier = 1.4f;
    [Tooltip("膠囊碰撞體的半徑")]
    public float bodyRadius = 0.4f;
    [Tooltip("膠囊頂端比攝影機高多少")]
    public float headClearance = 0.15f;
    public float mouseSensitivity = 2f;
    [Tooltip("上下看的最大角度")]
    public float maxPitch = 85f;

    /// <summary>Set every frame by PlayerStamina (sprint ×1.7, exhausted ×0.5, putting on the fire suit…).</summary>
    [HideInInspector] public float speedMultiplier = 1f;
    Vector3 knock; // short shove when the player gets hurt (fire, someone running into you)

    Rigidbody body;
    Camera cam;
    Collider bodyCollider;

    bool isGrounded;
    bool jumpQueued;
    float yaw;   // 左右（身體與攝影機共用）
    float pitch; // 上下（只有攝影機）
    Vector3 moveInput;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        cam = GetComponentInChildren<Camera>();
        bodyCollider = SetUpBodyCollider();
    }

    /// <summary>
    /// Replace the small sphere with a capsule from the feet to just above the camera, so the head
    /// can't go into table tops or plants. Runs in Awake, before PlayerCrouch reads the collider.
    /// </summary>
    Collider SetUpBodyCollider()
    {
        var capsule = GetComponent<CapsuleCollider>();
        if (capsule != null) return capsule;
        var sphere = GetComponent<SphereCollider>();
        if (sphere == null || cam == null) return GetComponent<Collider>();

        float scaleY = Mathf.Max(Mathf.Abs(transform.lossyScale.y), 0.0001f);
        float feet = sphere.center.y - sphere.radius;                       // local
        float head = transform.InverseTransformPoint(cam.transform.position).y + headClearance / scaleY;
        float radius = Mathf.Min(bodyRadius / Mathf.Max(Mathf.Abs(transform.lossyScale.x), 0.0001f), sphere.radius);
        float height = Mathf.Max(head - feet, radius * 2f + 0.1f);

        capsule = gameObject.AddComponent<CapsuleCollider>();
        capsule.direction = 1;
        capsule.radius = radius;
        capsule.height = height;
        capsule.center = new Vector3(sphere.center.x, feet + height * 0.5f, sphere.center.z);
        // No friction, so the player slides along walls and table edges instead of sticking to them mid-jump.
        capsule.sharedMaterial = new PhysicMaterial("PlayerBody")
        {
            dynamicFriction = 0f, staticFriction = 0f,
            frictionCombine = PhysicMaterialCombine.Minimum, bounceCombine = PhysicMaterialCombine.Minimum,
        };
        DestroyImmediate(sphere); // gone now, so GetComponent<Collider>() finds the capsule everywhere
        return capsule;
    }

    void Start()
    {
        body.freezeRotation = true; // 不讓物理把玩家轉倒或滾動
        yaw = transform.eulerAngles.y;
        if (cam != null)
        {
            pitch = cam.transform.localEulerAngles.x;
            if (pitch > 180f) pitch -= 360f;
        }
    }

    void Update()
    {
        if (GameMenu.IsPaused) return;   // Esc pause menu is open
        // 滑鼠控制左右、上下視角
        yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
        pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * mouseSensitivity, -maxPitch, maxPitch);

        // 前後左右移動（依照目前看的水平方向）
        Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
        moveInput = facing * new Vector3(Input.GetAxis("Horizontal"), 0f, Input.GetAxis("Vertical"));
        if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();

        // 跳躍
        if (Input.GetButtonDown("Jump") && isGrounded) jumpQueued = true;
    }

    void FixedUpdate()
    {
        isGrounded = CheckGround();
        body.MoveRotation(Quaternion.Euler(0f, yaw, 0f));
        float speed = moveSpeed * speedMultiplier;
        body.velocity = new Vector3(moveInput.x * speed + knock.x, body.velocity.y, moveInput.z * speed + knock.z);
        knock = Vector3.MoveTowards(knock, Vector3.zero, Time.fixedDeltaTime * 25f);

        // Extra gravity on top of Unity's own, heavier when falling.
        float extra = gravityScale - 1f;
        if (body.velocity.y < 0f && !isGrounded) extra = gravityScale * fallMultiplier - 1f;
        if (extra > 0f) body.AddForce(Physics.gravity * extra, ForceMode.Acceleration);

        if (jumpQueued)
        {
            float g = Physics.gravity.magnitude * Mathf.Max(gravityScale, 0.1f);
            var v = body.velocity;
            v.y = Mathf.Sqrt(2f * g * Mathf.Max(jumpHeight, 0f));
            body.velocity = v;
            jumpQueued = false;
        }
    }

    void LateUpdate()
    {
        // 每一幀直接設定攝影機的最終角度，轉向就會很順
        if (cam != null)
            cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    /// <summary>Push the player away (horizontal), e.g. out of a fire after getting burnt.</summary>
    public void Knockback(Vector3 direction, float speed)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;
        knock = direction.normalized * speed;
    }

    /// <summary>
    /// Move the player somewhere else instantly (e.g. from the briefing room into the restaurant)
    /// and face the given direction, looking straight ahead.
    /// </summary>
    public void TeleportTo(Vector3 position, float yawDegrees)
    {
        if (body == null) body = GetComponent<Rigidbody>();
        yaw = yawDegrees;
        pitch = 0f;
        moveInput = Vector3.zero;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        if (body != null)
        {
            body.velocity = Vector3.zero;
            body.position = position;
            body.rotation = transform.rotation;
        }
    }

    /// <summary>
    /// Standing on something? Checked every physics step with a small sphere at the feet, instead of
    /// collision enter/exit: walking from one floor piece onto the next used to fire an "exit" and
    /// left the player unable to jump.
    /// </summary>
    bool CheckGround()
    {
        var col = bodyCollider != null ? bodyCollider : GetComponent<Collider>();
        if (col == null) return true;
        Bounds b = col.bounds;
        float r = Mathf.Min(b.extents.x, b.extents.z) * 0.6f;
        Vector3 feet = new Vector3(b.center.x, b.min.y + r - 0.08f, b.center.z);
        foreach (var hit in Physics.OverlapSphere(feet, r, ~0, QueryTriggerInteraction.Ignore))
            if (hit != col && !hit.transform.IsChildOf(transform)) return true;
        return false;
    }
}
