using UnityEngine;
using UnityEngine.Events;

// Папка «Дело. Пациент 313» в шкафу кабинета главврача (глава 3).
// Игрок смотрит на папку, жмёт E — папка открывается на весь экран, страницы листаются.
// Повесить на модель CaseFile_313. Collider добавится сам.
// Работает с вашей системой взаимодействия (IInteractable, PlayerInteraction).
public class CaseFile : MonoBehaviour, IInteractable
{
    [Tooltip("Страницы по порядку: Sprites/Дело_313/00_обложка ... 08_записка_громова (Texture Type = Sprite)")]
    public Sprite[] pages;

    public string prompt = "Открыть папку";

    [Header("Звуки (необязательно)")]
    public AudioClip openSound;
    public AudioClip pageSound;

    [Header("События")]
    [Tooltip("Первый раз открыл папку")]
    public UnityEvent onFirstOpen;
    [Tooltip("Долистал до последней страницы (записка Громова) — например, мысль героя или хлопок двери")]
    public UnityEvent onReadToEnd;

    public bool wasOpened, wasReadToEnd;
    AudioSource src;

    void Awake()
    {
        if (!GetComponentInChildren<Collider>()) gameObject.AddComponent<BoxCollider>();
        src = GetComponent<AudioSource>();
        if (src == null) { src = gameObject.AddComponent<AudioSource>(); src.playOnAwake = false; src.spatialBlend = 1f; }
    }

    public string GetPrompt() => DocumentViewer.IsOpen ? "" : prompt;

    public void Interact(PlayerInteraction player)
    {
        if (DocumentViewer.IsOpen || DocumentViewer.JustClosed || pages == null || pages.Length == 0) return;
        if (openSound != null) src.PlayOneShot(openSound);
        DocumentViewer.Show(pages, pageSound, src, OnPageShown);
        if (!wasOpened) { wasOpened = true; onFirstOpen?.Invoke(); }
    }

    void OnPageShown(int index)
    {
        if (index == pages.Length - 1 && !wasReadToEnd) { wasReadToEnd = true; onReadToEnd?.Invoke(); }
    }
}
