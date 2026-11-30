using UnityEngine;

// Осмотр предмета по E с наездом камеры.
// Вешается на объект (часы, табличка, тумбочка, кардиомонитор).
// У объекта должен быть Collider.
public class InspectWithZoom : MonoBehaviour, IInteractable
{
    [Tooltip("Подсказка при наведении")]
    public string prompt = "Осмотреть";
    [Tooltip("Мысль героя при осмотре")]
    [TextArea] public string thought;
    [Tooltip("Флаг, который устанавливается после осмотра (необязательно)")]
    public string flagName;
    [Tooltip("Насколько близко наезжает камера (0 = не наезжает)")]
    public float zoomDistance = 1.5f;

    bool used;
    FirstPersonController player;
    Vector3 originalPos;
    Quaternion originalRot;

    public string GetPrompt() => used ? "" : prompt;

    public void Interact(PlayerInteraction playerInteraction)
    {
        if (used) return;
        used = true;

        player = FindObjectOfType<FirstPersonController>();
        if (player != null)
        {
            originalPos = player.transform.position;
            originalRot = player.transform.rotation;

            // Наезжаем на предмет
            Vector3 toObject = transform.position - player.transform.position;
            toObject.y = 0;
            toObject = toObject.normalized * zoomDistance;
            Vector3 targetPos = transform.position - toObject;
            targetPos.y = player.transform.position.y;

            // Плавный наезд (упрощённо — телепорт, потом можно сделать Lerp)
            player.transform.position = targetPos;
            player.transform.LookAt(transform);
        }

        // Показываем мысль
        if (!string.IsNullOrEmpty(thought))
        {
            if (GameManager.Instance != null)
                GameManager.Instance.Say(thought);
            else
                Debug.Log("[Inspect] Мысль: " + thought);
        }

        // Устанавливаем флаг
        if (!string.IsNullOrEmpty(flagName))
        {
            if (flagName == "inspectedNightstand") Room313Triggers.inspectedNightstand = true;
            if (flagName == "inspectedSign") Room313Triggers.inspectedSign = true;
        }
    }
}