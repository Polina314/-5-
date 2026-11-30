using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class Chapter5Finale : MonoBehaviour
{
    public GameObject doorway;
    public GameObject ward;
    public Transform entrance;
    public Transform memoryView;
    public GameObject memory;
    public GameObject watcher;
    public AudioSource monitor;
    public AudioSource fire;
    public Light monitorPulse;
    public CanvasGroup transition;
    public GameObject choicePanel;
    public Text choiceTitle;
    public Button stayButton;
    public Button leaveButton;
    public Button menuButton;

    [Header("Временные варианты финала")]
    public string stayLabel = "Остаться";
    public string leaveLabel = "Уйти";
    [TextArea] public string stayEnding = "Монитор продолжает отсчитывать удары.";
    [TextArea] public string leaveEnding = "Писк монитора стихает.";
    public UnityEvent onStay = new UnityEvent();
    public UnityEvent onLeave = new UnityEvent();

    FirstPersonController player;
    PlayerInteraction interaction;
    Flashlight flashlight;
    AudioClip pulseClip;
    int examined;
    bool entered;
    bool choosing;

    void Awake()
    {
        stayButton.GetComponentInChildren<Text>(true).text = stayLabel;
        leaveButton.GetComponentInChildren<Text>(true).text = leaveLabel;
        stayButton.onClick.AddListener(() => Finish(true));
        leaveButton.onClick.AddListener(() => Finish(false));
        menuButton.onClick.AddListener(() => SceneManager.LoadScene("MainMenu"));
    }

    [ContextMenu("Проверить главу 5 в Play Mode")]
    void Preview()
    {
        if (Application.isPlaying && !PauseMenu.IsPaused) Enter();
    }

    public void Enter()
    {
        if (entered) return;
        player = FindObjectOfType<FirstPersonController>();
        if (player == null) return;
        interaction = player.GetComponent<PlayerInteraction>();
        flashlight = player.GetComponentInChildren<Flashlight>(true);
        entered = true;
        StartCoroutine(EnterWard());
    }

    IEnumerator EnterWard()
    {
        SetPlayerControl(false);
        transition.gameObject.SetActive(true);
        yield return Fade(1f, 0.25f);
        ward.SetActive(true);
        doorway.SetActive(false);
        MovePlayer(entrance);
        pulseClip = CreatePulse();
        StartCoroutine(Pulse());
        yield return Fade(0f, 0.65f);
        transition.gameObject.SetActive(false);
        SetPlayerControl(true);
        ObjectiveUI.Instance?.SetObjective("Осмотреть палату 313");
    }


    public bool CanInspect(int index) => entered && !choosing && (examined & (1 << index)) == 0;

    public void InspectEvidence(int index, string title, string description, Sprite image)
    {
        if (!CanInspect(index)) return;
        examined |= 1 << index;
        if (NoteUI.Instance != null) NoteUI.Instance.Show(title, description, image);
        else GameManager.Instance?.ShowMessage(title + "\n" + description);
        if (examined == 15) StartCoroutine(ShowMemory());
    }

    IEnumerator ShowMemory()
    {
        yield return null;
        while (PauseMenu.IsPaused || (NoteUI.Instance != null && NoteUI.Instance.IsOpen))
            yield return null;

        SetPlayerControl(false);
        ObjectiveUI.Instance?.Clear();
        transition.gameObject.SetActive(true);
        if (flashlight != null)
        {
            flashlight.TurnOn();
            flashlight.Break(0.7f);
        }

        ScreenGlitch.Play(0.65f);
        yield return Fade(1f, 0.22f);
        MovePlayer(memoryView);
        memory.SetActive(true);
        if (fire.clip != null) fire.Play();
        yield return Fade(0f, 0.35f);
        GameManager.Instance?.ShowMessage("Громов… с диктофоном.", 3f);
        yield return new WaitForSeconds(3.5f);

        yield return Fade(1f, 0.2f);
        memory.SetActive(false);
        fire.Stop();
        watcher.SetActive(true);
        ScreenGlitch.Stop();
        if (flashlight != null) flashlight.Break(0.5f);
        yield return Fade(0f, 0.35f);
        yield return new WaitForSeconds(2.6f);
        transition.gameObject.SetActive(false);

        choosing = true;
        choicePanel.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(stayButton.gameObject);
    }

    void Finish(bool stay)
    {
        if (!choosing || !stayButton.gameObject.activeSelf) return;
        stayButton.gameObject.SetActive(false);
        leaveButton.gameObject.SetActive(false);
        menuButton.gameObject.SetActive(true);
        choiceTitle.text = stay ? stayEnding : leaveEnding;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(menuButton.gameObject);
        if (stay) onStay.Invoke();
        else
        {
            monitor.Stop();
            monitor.enabled = false;
            monitorPulse.enabled = false;
            onLeave.Invoke();
        }
    }

    IEnumerator Pulse()
    {
        while (monitor.enabled)
        {
            monitor.PlayOneShot(pulseClip);
            monitorPulse.enabled = true;
            yield return new WaitForSeconds(0.12f);
            monitorPulse.enabled = false;
            yield return new WaitForSeconds(0.96f);
        }
    }

    static AudioClip CreatePulse()
    {
        const int rate = 24000;
        float[] samples = new float[rate / 10];
        for (int i = 0; i < samples.Length; i++)
        {
            float phase = (float)i / samples.Length;
            float envelope = Mathf.Sin(Mathf.PI * phase);
            samples[i] = Mathf.Sin(2f * Mathf.PI * 860f * i / rate) * envelope * 0.4f;
        }
        AudioClip clip = AudioClip.Create("Пульс 313", samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    void SetPlayerControl(bool enabled)
    {
        player.canMove = enabled;
        if (interaction == null) return;
        interaction.enabled = enabled;
        if (!enabled && interaction.promptText != null) interaction.promptText.text = "";
    }

    void MovePlayer(Transform marker)
    {
        CharacterController controller = player.GetComponent<CharacterController>();
        controller.enabled = false;
        player.transform.SetPositionAndRotation(marker.position + Vector3.up * (player.standHeight / 2f + 0.08f), marker.rotation);
        player.cameraHolder.localRotation = Quaternion.identity;
        controller.enabled = true;
        Physics.SyncTransforms();
    }

    IEnumerator Fade(float target, float duration)
    {
        float start = transition.alpha;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            transition.alpha = Mathf.Lerp(start, target, elapsed / duration);
            yield return null;
        }
        transition.alpha = target;
    }

    void OnDestroy()
    {
        if (pulseClip != null) Destroy(pulseClip);
    }
}
