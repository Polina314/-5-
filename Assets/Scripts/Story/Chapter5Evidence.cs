using UnityEngine;

public sealed class Chapter5Evidence : MonoBehaviour, IInteractable
{
    public Chapter5Finale finale;
    [Range(0, 3)] public int index;
    public string title;
    [TextArea] public string description;
    public Sprite image;

    public string GetPrompt() => finale.CanInspect(index) ? "Осмотреть " + title : "";

    public void Interact(PlayerInteraction player)
    {
        finale.InspectEvidence(index, title, description, image);
    }
}
