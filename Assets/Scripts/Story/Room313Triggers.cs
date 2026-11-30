using UnityEngine;

// Триггеры и флаги для палаты 313 (глава 5).
// Вешается на пустой объект в сцене.
public class Room313Triggers : MonoBehaviour
{
    public static bool inspectedNightstand;  // осмотрел тумбочку
    public static bool inspectedSign;        // осмотрел табличку
    public static bool flashbackDone;        // флешбек уже был

    [Header("Триггеры мыслей (невидимые коллайдеры)")]
    [Tooltip("Триггер на входе в палату")]
    public Collider entranceTrigger;
    [Tooltip("Триггер у кровати (для мысли «Я не вижу его лица…»)")]
    public Collider bedTrigger;

    [Header("Мысли")]
    [TextArea] public string entranceThought = "…Здесь был пожар";
    [TextArea] public string bedThought = "Я не вижу его лица…";

    bool entranceUsed, bedUsed;

    void Start()
    {
        if (entranceTrigger != null)
        {
            entranceTrigger.isTrigger = true;
            entranceTrigger.gameObject.layer = LayerMask.NameToLayer("Default");
        }
        if (bedTrigger != null)
        {
            bedTrigger.isTrigger = true;
            bedTrigger.gameObject.layer = LayerMask.NameToLayer("Default");
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") || other.GetComponentInParent<FirstPersonController>() != null)
        {
            if (other == entranceTrigger && !entranceUsed)
            {
                entranceUsed = true;
                ShowThought(entranceThought);
            }
            if (other == bedTrigger && !bedUsed && inspectedNightstand && inspectedSign)
            {
                bedUsed = true;
                ShowThought(bedThought);
            }
        }
    }

    void ShowThought(string text)
    {
        if (GameManager.Instance != null)
            GameManager.Instance.Say(text);
        else
            Debug.Log("[Room313] Мысль: " + text);
    }

    // Сброс флагов (для тестирования)
    public static void ResetAll()
    {
        inspectedNightstand = false;
        inspectedSign = false;
        flashbackDone = false;
    }
}