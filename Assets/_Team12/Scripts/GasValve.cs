using UnityEngine;

/// <summary>
/// Gas main shut-off valve (kitchen wall). Look at it + E once the fire has started:
/// the handle turns a quarter and GameManager records it. In this version it has no
/// effect on the fire; it is a training step.
/// </summary>
public class GasValve : MonoBehaviour, IInteractable
{
    public Transform handle;
    public float turnAngle = 90f;
    public float turnTime = 0.6f;

    public bool Closed { get; private set; }

    Quaternion startRot, endRot;
    float turnT = -1f;

    public string InteractionPrompt => Loc.T("按 E 關閉瓦斯總開關", "Press E to turn off the gas");

    public bool CanInteract(InteractionController interactor) =>
        !Closed && GameManager.Instance != null && GameManager.Instance.FireStarted;

    public void Interact(InteractionController interactor)
    {
        if (!CanInteract(interactor)) return;
        Closed = true;
        if (handle != null)
        {
            startRot = handle.localRotation;
            endRot = startRot * Quaternion.Euler(0f, turnAngle, 0f);
            turnT = 0f;
        }
        GameManager.Instance.OnGasClosed();
    }

    void Update()
    {
        if (turnT < 0f || handle == null) return;
        turnT += Time.deltaTime / Mathf.Max(0.01f, turnTime);
        handle.localRotation = Quaternion.Slerp(startRot, endRot, Mathf.SmoothStep(0f, 1f, turnT));
        if (turnT >= 1f) turnT = -1f;
    }
}
