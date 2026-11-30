using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// Настенный календарь в сестринской. За ним спрятана записка №3.
// Игрок смотрит на календарь, жмёт E — календарь съезжает на гвозде и качается,
// из-за него выпадает спрятанный предмет (записка) и падает на пол.
// Потом записку подбирают как обычно (у неё свой скрипт записки).
//
// Повесить на корневой объект Calendar (из Calendar.fbx).
// Body и Drop Point найдутся сами (Calendar_Body и DropPoint внутри модели).
public class CalendarDrop : MonoBehaviour, IInteractable
{
    [Header("Что выпадает")]
    [Tooltip("Записка №3 (или любой предмет). Можно оставить ВЫКЛЮЧЕННОЙ в сцене — скрипт сам включит её в момент падения")]
    public GameObject hiddenItem;
    [Tooltip("Откуда выпадает. Пусто — возьмётся DropPoint из модели")]
    public Transform dropPoint;

    [Header("Календарь")]
    [Tooltip("Качающаяся часть. Пусто — найдётся Calendar_Body")]
    public Transform body;
    [Tooltip("На сколько градусов календарь в итоге перекосится на гвозде")]
    public float finalTilt = 14f;
    public float swingTime = 2.2f;

    public string prompt = "Посмотреть календарь";
    public string promptAfter = "";

    [Header("Звук (необязательно)")]
    public AudioSource audioSource;
    public AudioClip swingSound;   // шорох бумаги / скрип гвоздя
    public AudioClip dropSound;    // шлепок бумажки об пол (лучше повесить на саму записку)

    [Header("После того как выпало")]
    public UnityEvent onDropped;
    [TextArea] public string thought = "Что-то упало из-за календаря…";

    public bool used;

    void Awake()
    {
        if (body == null) body = FindDeep(transform, "Calendar_Body");
        if (dropPoint == null) dropPoint = FindDeep(transform, "DropPoint");
        if (body != null && body.GetComponent<Collider>() == null) body.gameObject.AddComponent<BoxCollider>();
        if (hiddenItem != null && hiddenItem.scene.IsValid()) hiddenItem.SetActive(false);
    }

    public string GetPrompt() => used ? promptAfter : prompt;

    public void Interact(PlayerInteraction player)
    {
        if (used) return;
        used = true;
        StartCoroutine(Swing());
    }

    IEnumerator Swing()
    {
        if (audioSource != null && swingSound != null) audioSource.PlayOneShot(swingSound);
        Quaternion start = body != null ? body.localRotation : Quaternion.identity;
        float side = Random.value < 0.5f ? -1f : 1f;
        bool dropped = false;
        for (float t = 0; t < swingTime; t += Time.deltaTime)
        {
            float k = t / swingTime;
            // съезжает на угол finalTilt и пару раз качается вокруг него, затухая
            float ang = side * (finalTilt * (1 - Mathf.Exp(-k * 6f)) + 9f * Mathf.Sin(k * 18f) * Mathf.Exp(-k * 4f));
            if (body != null) body.localRotation = start * Quaternion.AngleAxis(ang, Vector3.forward);
            if (!dropped && k > 0.12f) { dropped = true; Drop(); }
            yield return null;
        }
        if (body != null) body.localRotation = start * Quaternion.AngleAxis(side * finalTilt, Vector3.forward);
        if (!dropped) Drop();
    }

    void Drop()
    {
        if (hiddenItem == null) { onDropped?.Invoke(); return; }
        Transform p = dropPoint != null ? dropPoint : transform;
        hiddenItem.transform.SetParent(null, true);
        hiddenItem.transform.position = p.position;
        hiddenItem.SetActive(true);
        if (hiddenItem.GetComponentInChildren<Collider>() == null) hiddenItem.AddComponent<BoxCollider>();
        var rb = hiddenItem.GetComponent<Rigidbody>();
        if (rb == null) rb = hiddenItem.AddComponent<Rigidbody>();
        rb.isKinematic = false;
        rb.mass = 0.02f; rb.drag = 3f; rb.angularDrag = 2f;     // бумажка: падает медленно, кувыркается
        rb.AddForce(p.forward * 0.15f + Random.insideUnitSphere * 0.05f, ForceMode.VelocityChange);
        rb.AddTorque(Random.insideUnitSphere * 0.5f, ForceMode.VelocityChange);
        StartCoroutine(Settle(rb));
        onDropped?.Invoke();
    }

    IEnumerator Settle(Rigidbody rb)
    {
        float t = 0;
        while (t < 6f && !(t > 0.6f && rb.velocity.sqrMagnitude < 0.0004f)) { t += Time.deltaTime; yield return null; }
        if (audioSource != null && dropSound != null) audioSource.PlayOneShot(dropSound);
        rb.isKinematic = true;   // лежит на полу и больше никуда не едет — можно подбирать
    }

    static Transform FindDeep(Transform t, string n)
    {
        foreach (Transform c in t.GetComponentsInChildren<Transform>(true)) if (c.name.StartsWith(n)) return c;
        return null;
    }
}
