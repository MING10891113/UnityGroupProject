using UnityEngine;

/// <summary>
/// The lost cat. Before the fire it just sits where it was placed.
/// When the fire starts it runs off to one of the hide spots (teleports, so no
/// NavMesh is needed). Only then can the player find it: look at it + press E.
/// </summary>
public class CatAI : MonoBehaviour, IInteractable
{
    public enum CatState { Idle, Hidden, Found }

    public Transform[] hideSpots;

    [Header("Optional meow hint")]
    public AudioSource meowSource;
    public float minMeowInterval = 5f;
    public float maxMeowInterval = 10f;

    public CatState State { get; private set; } = CatState.Idle;

    public void OnFireStarted()
    {
        if (State != CatState.Idle) return;
        State = CatState.Hidden;

        if (hideSpots != null && hideSpots.Length > 0)
        {
            var spot = hideSpots[Random.Range(0, hideSpots.Length)];
            transform.SetPositionAndRotation(spot.position, spot.rotation);
        }

        if (meowSource != null)
            Invoke(nameof(Meow), Random.Range(minMeowInterval, maxMeowInterval));
    }

    void Meow()
    {
        if (State != CatState.Hidden) return;
        meowSource.Play();
        Invoke(nameof(Meow), Random.Range(minMeowInterval, maxMeowInterval));
    }

    public string InteractionPrompt => "按 E 抱起貓咪";

    public bool CanInteract(InteractionController interactor) => State == CatState.Hidden;

    public void Interact(InteractionController interactor)
    {
        if (State != CatState.Hidden) return;
        State = CatState.Found;
        CancelInvoke();
        gameObject.SetActive(false); // "carried" by the player
        if (GameManager.Instance != null) GameManager.Instance.OnCatFound();
    }
}
