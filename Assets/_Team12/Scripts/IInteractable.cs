/// <summary>
/// Anything the player can target with the interact raycast and press E on
/// (held items, the cat, light switches, doors, etc.).
/// </summary>
public interface IInteractable
{
    string InteractionPrompt { get; }
    bool CanInteract(InteractionController interactor);
    void Interact(InteractionController interactor);
}
