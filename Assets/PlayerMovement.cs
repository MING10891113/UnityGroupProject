using UnityEngine;

/// <summary>
/// 第一人稱移動：WASD 移動、Space 跳躍、滑鼠轉動視角。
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
    public float jumpForce = 5f;
    public float mouseSensitivity = 2f;
    [Tooltip("上下看的最大角度")]
    public float maxPitch = 85f;

    /// <summary>Set every frame by PlayerStamina (sprint ×1.7, exhausted ×0.5, putting on the fire suit…).</summary>
    [HideInInspector] public float speedMultiplier = 1f;
    Vector3 knock; // short shove when the player gets hurt (fire, someone running into you)

    Rigidbody body;
    Camera cam;

    bool isGrounded;
    bool jumpQueued;
    float yaw;   // 左右（身體與攝影機共用）
    float pitch; // 上下（只有攝影機）
    Vector3 moveInput;

    void Start()
    {
        body = GetComponent<Rigidbody>();
        cam = GetComponentInChildren<Camera>();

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

        if (jumpQueued)
        {
            body.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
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
        var col = GetComponent<Collider>();
        if (col == null) return true;
        Bounds b = col.bounds;
        float r = Mathf.Min(b.extents.x, b.extents.z) * 0.6f;
        Vector3 feet = new Vector3(b.center.x, b.min.y + r - 0.08f, b.center.z);
        foreach (var hit in Physics.OverlapSphere(feet, r, ~0, QueryTriggerInteraction.Ignore))
            if (hit != col && !hit.transform.IsChildOf(transform)) return true;
        return false;
    }
}
