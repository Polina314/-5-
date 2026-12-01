using System.Collections;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;
#endif

// Управляет только главой 5. Ссылки заполняет сборщик в меню Catatonia.
public sealed class Ward313Chapter : MonoBehaviour
{
    public enum EndingChoice { None, ReturnItems, Run }

    enum Stage { WaitingForDoor, DoorOpen, Exploring, Inspecting, Flashback, Encounter, Choice, Finished }

    [Header("Палата и игрок")]
    [SerializeField] internal PlayerInteraction interaction;
    [SerializeField] internal FirstPersonController player;
    [SerializeField] internal Flashlight flashlight;
    [SerializeField] internal GameObject door;
    [SerializeField] internal InteractEvent doorInteraction;
    [SerializeField] internal string doorPrompt;
    [SerializeField] internal BoxCollider exitBarrier;
    [SerializeField] internal Transform threshold, doorHinge;
    [SerializeField] internal GameObject signTarget, dustTarget;
    [SerializeField] internal Collider clockTarget, monitorTarget, headTarget;
    [SerializeField] internal Transform dustView;
    [SerializeField] internal Light redLamp, monitorGlow;
    [SerializeField] internal GameObject watcher;
    [SerializeField] internal Transform watcherLookPoint;

    [Header("Звук")]
    [SerializeField] internal AudioSource monitor, doorSound, doorwayHum;
    [SerializeField] internal AudioClip creak;

    [Header("Интерфейс")]
    [SerializeField] internal GameObject pauseBlocker, fade, choice, ring;
    [SerializeField] internal Text hint;
    [SerializeField] internal Graphic standardCrosshair;
    [SerializeField] internal Button returnButton, runButton;

    [Header("Флешбэк")]
    [Min(0f)] public float flashbackSeconds = 3f;

    public EndingChoice SelectedEnding { get; private set; }

    Stage stage;
    Transform CameraTransform => interaction.playerCamera.transform;
    bool signSeen, dustSeen, clockSeen, monitorSeen, exitThought, hintReady;
    float clockHold, monitorHold, faceHold, timeSinceInspect;
    bool monitorMuted, standardCrosshairWasEnabled;
    Coroutine heartbeat;
    AudioClip pulse, stinger, hum;

    public void EnableDoorInteraction() => doorInteraction.prompt = doorPrompt;

    public void OpenDoor()
    {
        if (stage != Stage.WaitingForDoor) return;
        stage = Stage.DoorOpen;
        StartCoroutine(SwingDoor());
        hum = CreateTone("Гул у палаты 313", 60f, 1f, true);
        doorwayHum.clip = hum;
        doorwayHum.Play();
        ObjectiveUI.Instance?.SetObjective("Войти в палату 313");
    }

    IEnumerator SwingDoor()
    {
        door.transform.SetParent(doorHinge, true);
        foreach (Collider panelCollider in door.GetComponentsInChildren<Collider>())
            panelCollider.enabled = false;
        Quaternion closed = doorHinge.rotation;
        Quaternion open = Quaternion.AngleAxis(97f, Vector3.up) * closed;
        const float duration = 0.48f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            doorHinge.rotation = Quaternion.Slerp(closed, open, Mathf.SmoothStep(0f, 1f, elapsed / duration));
            yield return null;
        }
        doorHinge.rotation = open;
    }

    void Update()
    {
        if (stage == Stage.DoorOpen)
        {
            Vector3 local = threshold.InverseTransformPoint(player.transform.position);
            if (local.z >= 0.53f && local.z <= 1.15f &&
                Mathf.Abs(local.x) <= exitBarrier.size.x * 0.5f && Mathf.Abs(local.y) <= 1.5f)
                EnterWard();
            return;
        }

        if (stage != Stage.Exploring) return;
        if (PauseMenu.IsPaused || !player.canMove || Cursor.lockState != CursorLockMode.Locked)
        {
            ShowInspectionReticle(false);
            hint.gameObject.SetActive(false);
            clockHold = monitorHold = faceHold = 0f;
            return;
        }

        CheckExitAttempt();
        AimHit(2.75f, out RaycastHit aim);
        Collider hit = aim.collider;
        bool canInspect = hit != null && aim.distance <= interaction.interactDistance &&
            ((!signSeen && hit.gameObject == signTarget) || (!dustSeen && hit.gameObject == dustTarget));
        ShowInspectionReticle(canInspect);
        CheckThought(hit == clockTarget, ref clockHold, ref clockSeen, "3:13… Опять это время");
        CheckThought(hit != null && hit.gameObject == monitorTarget.gameObject,
            ref monitorHold, ref monitorSeen, "Он жив. Все эти годы…");

        if (!signSeen || !dustSeen) return;

        timeSinceInspect += Time.deltaTime;
        if (timeSinceInspect >= 27f) hintReady = true;
        Vector3 lightPoint = headTarget.bounds.center;
        bool nearHead = Vector3.Distance(CameraTransform.position, lightPoint) <= 2.5f;
        bool aimingAtFace = nearHead && hit == headTarget && FlashlightHitsFace(lightPoint);
        faceHold = aimingAtFace ? faceHold + Time.deltaTime : 0f;
        bool showHint = nearHead && hintReady && !aimingAtFace && !canInspect;
        hint.gameObject.SetActive(showHint);
        if (showHint) hint.text = flashlight.IsOn ? "Посветить на лицо" : "[" + flashlight.toggleKey + "] Фонарик";

        if (faceHold >= 0.5f) StartCoroutine(PlayFlashback());
    }

    void EnterWard()
    {
        stage = Stage.Exploring;
        standardCrosshairWasEnabled = standardCrosshair != null && standardCrosshair.enabled;
        exitBarrier.enabled = true;
        signTarget.SetActive(true);
        dustTarget.SetActive(true);
        redLamp.gameObject.SetActive(true);
        ObjectiveUI.Instance?.SetObjective("Осмотреть палату 313");
        GameManager.Instance?.Say("…Здесь был пожар");
        pulse = CreateTone("Кардиомонитор 313", 840f, 0.105f);
        stinger = CreateTone("Монстр в проёме", 84f, 0.26f);
        StartCoroutine(FadeHum(doorwayHum));
        heartbeat = StartCoroutine(PulseMonitor());
    }

    static IEnumerator FadeHum(AudioSource source)
    {
        float volume = source.volume;
        for (float elapsed = 0f; elapsed < 1.5f && source != null; elapsed += Time.deltaTime)
        {
            source.volume = Mathf.Lerp(volume, 0f, elapsed / 1.5f);
            yield return null;
        }
        if (source != null) source.Stop();
    }

    void CheckExitAttempt()
    {
        if (exitThought) return;
        Vector3 local = threshold.InverseTransformPoint(player.transform.position);
        if (local.z > 0.95f || Mathf.Abs(local.x) > exitBarrier.size.x * 0.5f) return;
        Vector3 direction = player.transform.right * Input.GetAxisRaw("Horizontal") +
            player.transform.forward * Input.GetAxisRaw("Vertical");
        if (Vector3.Dot(direction, threshold.forward) >= -0.15f) return;
        exitThought = true;
        GameManager.Instance?.Say("Нет. Сначала надо понять, что тут случилось");
    }

    void AimHit(float range, out RaycastHit hit)
    {
        Physics.Raycast(CameraTransform.position, CameraTransform.forward, out hit,
            range, ~0, QueryTriggerInteraction.Ignore);
    }

    static void CheckThought(bool aimed, ref float hold, ref bool seen, string thought)
    {
        if (seen) return;
        hold = aimed ? hold + Time.deltaTime : 0f;
        if (hold < 0.65f) return;
        seen = true;
        GameManager.Instance?.Say(thought);
    }

    bool FlashlightHitsFace(Vector3 point)
    {
        if (!flashlight.IsOn) return false;
        Light lamp = flashlight.Lamp;
        Vector3 offset = point - lamp.transform.position;
        if (offset.sqrMagnitude > lamp.range * lamp.range) return false;
        if (lamp.type == LightType.Spot && Vector3.Angle(lamp.transform.forward, offset) > lamp.spotAngle * 0.5f)
            return false;
        return !Physics.Raycast(lamp.transform.position, offset.normalized, out RaycastHit hit, offset.magnitude,
            ~0, QueryTriggerInteraction.Ignore) || hit.collider == headTarget;
    }

    public void InspectSign()
    {
        if (stage == Stage.Exploring && !signSeen && player.canMove)
            StartCoroutine(Inspect(true));
    }

    public void InspectDust()
    {
        if (stage == Stage.Exploring && !dustSeen && player.canMove)
            StartCoroutine(Inspect(false));
    }

    IEnumerator Inspect(bool sign)
    {
        stage = Stage.Inspecting;
        LockPlayer();
        Transform camera = CameraTransform;
        Vector3 original = camera.localPosition;
        Quaternion rotation = camera.localRotation;
        Vector3 target = (sign ? signTarget : dustTarget).transform.position;
        float originalFov = interaction.playerCamera.fieldOfView;
        // При осмотре камера наезжает, а контроллер игрока остаётся на месте.
        Vector3 destination = sign ? Vector3.Lerp(camera.position, target, 0.40f) : dustView.position;
        Quaternion destinationRotation = Quaternion.LookRotation(target - destination, Vector3.up);
        yield return MoveCamera(camera, destination, destinationRotation, Mathf.Min(originalFov, 57f), 0.38f);
        GameManager.Instance?.Say(sign ? "Зимин… Тимофей?" : "Это его вещи… они были здесь");
        yield return new WaitForSeconds(1.45f);
        yield return MoveCamera(camera, camera.parent.TransformPoint(original),
            camera.parent.rotation * rotation, originalFov, 0.35f);
        camera.localPosition = original;
        camera.localRotation = rotation;
        if (sign) signSeen = true; else dustSeen = true;
        (sign ? signTarget : dustTarget).GetComponent<InteractEvent>().prompt = "";
        if (signSeen && dustSeen)
            GameManager.Instance?.Say("Я не вижу его лица…");
        ResumeExploring();
    }

    IEnumerator MoveCamera(Transform camera, Vector3 position, Quaternion rotation, float fov, float duration)
    {
        Vector3 startPosition = camera.position;
        Quaternion startRotation = camera.rotation;
        Camera view = interaction.playerCamera;
        float startFov = view.fieldOfView;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            camera.SetPositionAndRotation(Vector3.Lerp(startPosition, position, t), Quaternion.Slerp(startRotation, rotation, t));
            view.fieldOfView = Mathf.Lerp(startFov, fov, t);
            yield return null;
        }
        camera.SetPositionAndRotation(position, rotation);
        view.fieldOfView = fov;
    }

    IEnumerator PlayFlashback()
    {
        stage = Stage.Flashback;
        LockPlayer();
        ObjectiveUI.Instance?.Clear();
        fade.SetActive(true);
        yield return new WaitForSecondsRealtime(flashbackSeconds);
        fade.SetActive(false);
        yield return new WaitForSeconds(0.5f);
        GameManager.Instance?.Say("…Громов. Это был он");

        stage = Stage.Encounter;
        StopCoroutine(heartbeat);
        heartbeat = StartCoroutine(PulseMonitor());
        watcher.SetActive(true);
        if (creak != null)
        {
            doorSound.pitch = 0.60f;
            doorSound.PlayOneShot(creak, 0.7f);
        }
        Transform camera = CameraTransform;
        Transform look = player.cameraHolder;
        float pitch = Mathf.DeltaAngle(0f, look.localEulerAngles.x);
        float yaw = player.transform.eulerAngles.y;
        float wait = 0f;
        while (wait < 1.85f && !WatcherInView(camera))
        {
            yaw += Input.GetAxis("Mouse X") * player.mouseSensitivity;
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * player.mouseSensitivity,
                -player.maxLookAngle, player.maxLookAngle);
            player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            look.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            wait += Time.deltaTime;
            yield return null;
        }

        Vector3 viewDirection = watcherLookPoint.position - camera.position;
        bool turned = WatcherInView(camera);
        if (turned) PlayStinger();
        yield return MoveCamera(camera, camera.position, Quaternion.LookRotation(viewDirection, Vector3.up),
            interaction.playerCamera.fieldOfView, turned ? 0.20f : 0.95f);
        if (!turned) PlayStinger();

        monitorMuted = true;
        monitor.Stop();
        monitorGlow.enabled = false;
        Light lamp = flashlight.Lamp;
        bool keepLight = lamp.enabled;
        float flicker = 0f;
        while (flicker < 2f)
        {
            lamp.enabled = !lamp.enabled;
            float step = Random.Range(0.13f, 0.26f);
            flicker += step;
            yield return new WaitForSeconds(step);
        }
        lamp.enabled = keepLight;
        monitorMuted = false;
        ShowChoice();
    }

    bool WatcherInView(Transform camera)
    {
        Vector3 view = interaction.playerCamera.WorldToViewportPoint(watcherLookPoint.position);
        if (view.z <= 0f || view.x < 0.22f || view.x > 0.78f || view.y < 0.15f || view.y > 0.85f)
            return false;
        return !Physics.Linecast(camera.position, watcherLookPoint.position, out RaycastHit obstruction,
            ~0, QueryTriggerInteraction.Ignore) || obstruction.collider == exitBarrier;
    }

    void PlayStinger()
    {
        doorSound.pitch = 1f;
        doorSound.PlayOneShot(stinger, 0.8f);
    }

    void ShowChoice()
    {
        stage = Stage.Choice;
        choice.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ReturnItems() => Choose(EndingChoice.ReturnItems);
    public void RunAway() => Choose(EndingChoice.Run);

    void Choose(EndingChoice result)
    {
        if (stage != Stage.Choice) return;
        SelectedEnding = result;
        stage = Stage.Finished;
        returnButton.interactable = false;
        runButton.interactable = false;
        (result == EndingChoice.ReturnItems ? returnButton : runButton).image.color = new Color(0.57f, 0.34f, 0.24f);
        // Пауза снова доступна после выбора, а камера остаётся на монстре.
        pauseBlocker.SetActive(false);
    }

    void LateUpdate()
    {
        if (stage != Stage.Finished || PauseMenu.IsPaused) return;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void LockPlayer()
    {
        pauseBlocker.SetActive(true);
        player.canMove = false;
        interaction.enabled = false;
        flashlight.enabled = false;
        if (interaction.promptText != null) interaction.promptText.text = "";
        ring.SetActive(false);
        if (standardCrosshair != null) standardCrosshair.enabled = false;
        hint.gameObject.SetActive(false);
    }

    void ShowInspectionReticle(bool active)
    {
        ring.SetActive(active);
        if (standardCrosshair != null)
            standardCrosshair.enabled = standardCrosshairWasEnabled && !active;
    }

    void ResumeExploring()
    {
        stage = Stage.Exploring;
        flashlight.enabled = true;
        interaction.enabled = true;
        player.canMove = true;
        ShowInspectionReticle(false);
        pauseBlocker.SetActive(false);
    }

    IEnumerator PulseMonitor()
    {
        while (true)
        {
            while (monitorMuted) yield return null;
            bool fast = stage == Stage.Encounter || stage == Stage.Choice || stage == Stage.Finished;
            monitor.PlayOneShot(pulse, fast ? 0.85f : 0.65f);
            monitorGlow.enabled = true;
            yield return new WaitForSeconds(0.09f);
            monitorGlow.enabled = false;
            yield return new WaitForSeconds(fast ? 0.22f : 1.12f);
        }
    }

    static AudioClip CreateTone(string name, float frequency, float duration, bool loop = false)
    {
        const int sampleRate = 22050;
        float[] samples = new float[Mathf.RoundToInt(sampleRate * duration)];
        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / sampleRate;
            float envelope = loop ? 1f : Mathf.Min(1f, t / 0.012f) * (1f - t / duration);
            samples[i] = Mathf.Sin(t * 2f * Mathf.PI * frequency) * envelope * 0.34f;
        }
        var clip = AudioClip.Create(name, samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    void OnDestroy()
    {
        if (pulse != null) Destroy(pulse);
        if (stinger != null) Destroy(stinger);
        if (hum != null) Destroy(hum);
    }
}

#if UNITY_EDITOR
// В том же файле, чтобы для установки было достаточно скопировать один .cs.
public static class Ward313ChapterBuilder
{
    const string Command = "Собрать главу 5 по сценарию";
    const string Furniture = "Assets/Furniture_New_Layout/Models/";

    [MenuItem("Catatonia/" + Command)]
    static void Build()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/Cacatonia.unity")
        {
            EditorUtility.DisplayDialog("Глава 5", "Открой Assets/Cacatonia.unity в режиме редактирования.", "OK");
            return;
        }

        GameObject[] roots = scene.GetRootGameObjects();
        if (Find<Ward313Chapter>(roots) != null)
        {
            EditorUtility.DisplayDialog("Глава 5", "Глава уже собрана в этой сцене.", "OK");
            return;
        }
        if (Find<Chapter5Finale>(roots) != null)
        {
            EditorUtility.DisplayDialog("Глава 5",
                "Сцена уже содержит сборку из старого пункта «Собрать главу 5». Открой исходную Cacatonia.unity из репозитория «-5-».",
                "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(Command);
        try
        {
            var sequence = Require(Find<Door313Sequence>(roots), "Ending313");
            var legacyTriggers = Require(Find<Room313Triggers>(roots), "Room313Triggers");
            var entrance = Require(legacyTriggers.entranceTrigger, "EntranceTrigger");
            var bed = Require(legacyTriggers.bedTrigger, "BedTrigger");
            var player = Require(Find<FirstPersonController>(roots), "Player");
            var pause = Require(Find<PauseMenu>(roots), "PauseMenu");
            Require(Find<EventSystem>(roots), "EventSystem");
            var door = Require(sequence.doorObject, "Door313");
            var useDoor = Require(door.GetComponent<InteractEvent>(), "InteractEvent на Door313");
            var reference = Require(sequence.staticMonster, "монстр в финале главы 4");

            var colliders = roots.SelectMany(root => root.GetComponentsInChildren<MeshCollider>(true)).ToArray();
            var gurney = FindFurniture(colliders, "Gurney_313", bed.bounds.center);
            var nightstand = FindFurniture(colliders, "Nightstand_Burned_313", bed.bounds.center);
            var monitor = FindFurniture(colliders, "Cardio_Monitor", bed.bounds.center);
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/arial.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var chapter = ObjectAt("Глава 5 — Палата 313", legacyTriggers.transform.parent, Vector3.zero)
                .AddComponent<Ward313Chapter>();
            chapter.player = player;
            chapter.interaction = Require(player.GetComponent<PlayerInteraction>(), "PlayerInteraction");
            Require(chapter.interaction.playerCamera, "камера в PlayerInteraction");
            chapter.flashlight = Require(player.GetComponentInChildren<Flashlight>(true), "фонарик игрока");
            chapter.standardCrosshair = roots.SelectMany(root => root.GetComponentsInChildren<Graphic>(true))
                .FirstOrDefault(graphic => graphic.name == "Crosshair");
            chapter.door = door;
            chapter.doorInteraction = useDoor;
            chapter.doorPrompt = string.IsNullOrWhiteSpace(useDoor.prompt) ? "Открыть дверь 313" : useDoor.prompt;

            BuildWard(chapter, entrance.bounds, gurney.bounds, nightstand.bounds, monitor, reference, font);
            BuildUI(chapter, font);
            ConnectDoor(sequence, useDoor, chapter);
            Undo.RecordObject(pause, Command);
            pause.blockers = (pause.blockers ?? Array.Empty<GameObject>()).Append(chapter.pauseBlocker).ToArray();
            PrefabUtility.RecordPrefabInstancePropertyModifications(pause);

            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(group);
            Selection.activeGameObject = chapter.gameObject;
            Debug.Log("Глава 5 по сценарию собрана. Сохрани Cacatonia.unity (Ctrl+S).", chapter);
        }
        catch (Exception error)
        {
            Undo.RevertAllDownToGroup(group);
            Debug.LogException(error);
            EditorUtility.DisplayDialog("Глава 5", "Сборка отменена. " + error.Message, "OK");
        }
    }

    static T Find<T>(GameObject[] roots) where T : Component =>
        roots.Select(root => root.GetComponentInChildren<T>(true)).FirstOrDefault(component => component != null);

    static T Require<T>(T component, string name) where T : Object
    {
        if (component == null) throw new InvalidOperationException("Не найдено: " + name);
        return component;
    }

    static MeshCollider FindFurniture(MeshCollider[] colliders, string model, Vector3 near)
    {
        string path = Furniture + model + ".fbx";
        return Require(colliders
            .Where(collider => collider.enabled && collider.gameObject.activeInHierarchy &&
                collider.sharedMesh != null && AssetDatabase.GetAssetPath(collider.sharedMesh) == path)
            .OrderBy(collider => (collider.bounds.center - near).sqrMagnitude)
            .FirstOrDefault(), model + " в палате");
    }

    static void ConnectDoor(Door313Sequence sequence, InteractEvent useDoor, Ward313Chapter chapter)
    {
        if (sequence.wallObject != null && chapter.door.transform.IsChildOf(sequence.wallObject.transform))
            Undo.SetTransformParent(chapter.door.transform, sequence.wallObject.transform.parent, Command);

        Undo.RecordObject(useDoor, Command);
        for (int i = useDoor.onInteract.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            if (useDoor.onInteract.GetPersistentTarget(i) == chapter.door &&
                useDoor.onInteract.GetPersistentMethodName(i) == nameof(GameObject.SetActive))
                UnityEventTools.RemovePersistentListener(useDoor.onInteract, i);
        }
        useDoor.prompt = "";
        UnityEventTools.AddPersistentListener(useDoor.onInteract, chapter.OpenDoor);
        PrefabUtility.RecordPrefabInstancePropertyModifications(useDoor);

        Undo.RecordObject(sequence, Command);
        UnityEventTools.AddPersistentListener(sequence.onFinished, chapter.EnableDoorInteraction);
        PrefabUtility.RecordPrefabInstancePropertyModifications(sequence);
    }

    static void BuildWard(Ward313Chapter chapter, Bounds entrance, Bounds gurney, Bounds nightstand,
        MeshCollider monitor, GameObject watcherSource, Font font)
    {
        Transform root = chapter.transform;
        Vector3 inward = FlatDirection(gurney.center - entrance.center);
        // Проём в сцене ориентирован вдоль ближайшей оси больницы.
        inward = Mathf.Abs(inward.x) > Mathf.Abs(inward.z)
            ? Vector3.right * Mathf.Sign(inward.x)
            : Vector3.forward * Mathf.Sign(inward.z);
        chapter.threshold = ObjectAt("Порог", root, entrance.center).transform;
        chapter.threshold.rotation = Quaternion.LookRotation(inward, Vector3.up);
        Vector3 right = chapter.threshold.right;
        float width = Mathf.Abs(Vector3.Dot(right, entrance.size));
        var panel = Require(chapter.door.GetComponentInChildren<Collider>(true), "коллайдер двери 313");
        Bounds doorBounds = panel.bounds;
        float panelWidth = Mathf.Abs(Vector3.Dot(right, doorBounds.size));
        Vector3 hinge = panelWidth > 0.1f
            ? doorBounds.center + right * panelWidth * 0.5f
            : entrance.center + right * width * 0.25f;
        chapter.doorHinge = ObjectAt("Петля двери 313", root, hinge).transform;
        var barrier = ObjectAt("Ограничитель выхода", chapter.threshold, entrance.center)
            .AddComponent<BoxCollider>();
        barrier.size = new Vector3(width, entrance.size.y, 0.12f);
        barrier.enabled = false;
        chapter.exitBarrier = barrier;

        Vector3 headward = gurney.size.x > gurney.size.z ? Vector3.right : Vector3.forward;
        if (Vector3.Dot(headward, inward) < 0f) headward = -headward;
        Vector3 hipPosition = new Vector3(gurney.center.x, gurney.max.y - 0.035f, gurney.center.z);
        BuildPatient(chapter, hipPosition, headward);

        Vector3 roomCenter = Vector3.Lerp(entrance.center, gurney.center, 0.55f);
        Vector3 dust = new Vector3(nightstand.center.x, nightstand.max.y + 0.025f, nightstand.center.z);
        chapter.dustTarget = Target("Следы в пыли", root, dust, Quaternion.identity,
            new Vector3(nightstand.size.x * 0.94f, 0.055f, nightstand.size.z * 0.94f));
        SetInspection(chapter.dustTarget, "Осмотреть тумбочку", chapter.InspectDust);
        Vector3 toCenter = FlatDirection(roomCenter - dust);
        chapter.dustView = ObjectAt("Вид на тумбочку", root, dust + 0.70f * Vector3.up + 0.29f * toCenter).transform;
        chapter.dustTarget.SetActive(false);

        Vector3 signPosition = hipPosition - headward * (Mathf.Max(gurney.extents.x, gurney.extents.z) - 0.11f)
            + Vector3.up * 0.25f;
        Vector3 signInward = FlatDirection(signPosition - entrance.center);
        var plate = Plaque("Табличка пациента", root, signPosition, signInward,
            new Vector3(0.43f, 0.15f, 0.025f), "Зимин Т. Е.", font, 0.035f);
        SetInspection(plate, "Осмотреть табличку", chapter.InspectSign);
        chapter.signTarget = plate;
        plate.SetActive(false);

        Vector3 monitorCenter = monitor.bounds.center;
        Vector3 clockInward = FlatDirection(monitorCenter - entrance.center);
        Vector3 clockPosition = monitorCenter + Vector3.up * 0.91f - clockInward * 0.06f;
        chapter.clockTarget = Plaque("Часы 3:13", root, clockPosition, clockInward,
            new Vector3(0.45f, 0.20f, 0.032f), "3:13", font, 0.068f).GetComponent<Collider>();
        chapter.monitorTarget = monitor;
        chapter.monitor = Source("Писк кардиомонитора", root, monitorCenter, 0.65f, 6f);
        chapter.monitorGlow = Lamp("Импульс монитора", root,
            monitorCenter - clockInward * 0.16f, new Color(0.28f, 0.77f, 0.43f), 0.25f, 0.75f);
        chapter.monitorGlow.enabled = false;

        Vector3 lampPoint = Vector3.Lerp(entrance.center, hipPosition, 0.5f) + 0.8f * Vector3.up;
        chapter.redLamp = Lamp("Красная лампа", root, lampPoint, new Color(0.76f, 0.095f, 0.065f), 1.55f,
            Mathf.Max(2.3f, Vector3.Distance(lampPoint, chapter.headTarget.transform.position) - 0.18f));
        var flicker = chapter.redLamp.gameObject.AddComponent<FlickeringLight>();
        flicker.minIntensity = 0.65f;
        flicker.maxIntensity = 1.6f;
        flicker.minDelay = 0.22f;
        flicker.maxDelay = 0.60f;
        chapter.redLamp.gameObject.SetActive(false);

        Vector3 feet = new Vector3(entrance.center.x, gurney.min.y, entrance.center.z) - inward * 0.15f;
        chapter.watcher = Object.Instantiate(watcherSource, root, true);
        Undo.RegisterCreatedObjectUndo(chapter.watcher, Command);
        chapter.watcher.name = "Монстр в проёме";
        chapter.watcher.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(inward, Vector3.up));
        foreach (var item in chapter.watcher.GetComponentsInChildren<MonoBehaviour>(true)) item.enabled = false;
        foreach (var item in chapter.watcher.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) item.enabled = false;
        foreach (var item in chapter.watcher.GetComponentsInChildren<Collider>(true)) item.enabled = false;
        foreach (var item in chapter.watcher.GetComponentsInChildren<Animator>(true)) item.applyRootMotion = false;
        foreach (var item in chapter.watcher.GetComponentsInChildren<AudioSource>(true)) item.enabled = false;
        chapter.watcher.SetActive(true);
        var watcherBounds = ModelBounds(chapter.watcher);
        chapter.watcher.transform.position += Vector3.up * (feet.y - watcherBounds.min.y);
        chapter.watcherLookPoint = ObjectAt("Взгляд на монстра", root,
            feet + Vector3.up * (watcherBounds.size.y * 0.76f) + inward * 0.27f).transform;
        chapter.watcher.SetActive(false);
        chapter.doorSound = Source("Звук со стороны двери", root, feet + Vector3.up * 1.2f, 1f, 12f);
        chapter.creak = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/door_slam.wav");
        chapter.doorwayHum = Source("Гул ламп в проёме", root, lampPoint, 0.12f, 7f);
        chapter.doorwayHum.loop = true;
    }

    static void SetInspection(GameObject target, string prompt, UnityAction action)
    {
        var item = target.AddComponent<InteractEvent>();
        item.prompt = prompt;
        item.onlyOnce = false;
        item.onInteract = new UnityEvent();
        item.onAfterDelay = new UnityEvent();
        UnityEventTools.AddPersistentListener(item.onInteract, action);
    }

    static void BuildPatient(Ward313Chapter chapter, Vector3 hipPosition, Vector3 headward)
    {
        var asset = Require(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Boy_for_Unity/Boy.fbx"), "модель Boy.fbx");
        var patient = (GameObject)PrefabUtility.InstantiatePrefab(asset, chapter.transform);
        Undo.RegisterCreatedObjectUndo(patient, Command);
        patient.name = "Зимин Т. Е. на каталке";
        patient.transform.rotation = Quaternion.LookRotation(Vector3.down, headward);

        Transform[] bones = patient.GetComponentsInChildren<Transform>(true);
        Transform hips = Require(bones.FirstOrDefault(bone => BoneNamed(bone, "Hips")), "кость Hips модели Boy");
        Transform head = Require(bones.FirstOrDefault(bone => BoneNamed(bone, "Head")), "кость Head модели Boy");
        patient.transform.position += hipPosition - hips.position;
        // Руки лежат вдоль тела. Поворот задаётся в мировых координатах уже после укладки.
        LowerArm(bones, "Left", headward);
        LowerArm(bones, "Right", headward);
        foreach (var animator in patient.GetComponentsInChildren<Animator>(true))
        {
            animator.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        }
        foreach (var collider in patient.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(patient);
        PrefabUtility.RecordPrefabInstancePropertyModifications(patient.transform);
        var headHitbox = Target("Лицо — цель для фонарика", chapter.transform,
            head.position + 0.09f * headward + 0.075f * Vector3.up,
            Quaternion.LookRotation(headward, Vector3.up), new Vector3(0.22f, 0.22f, 0.29f));
        chapter.headTarget = headHitbox.GetComponent<Collider>();
    }

    static bool BoneNamed(Transform bone, string name) =>
        bone.name == name || bone.name.EndsWith(":" + name, StringComparison.Ordinal) ||
        bone.name.EndsWith("_" + name, StringComparison.Ordinal) || bone.name == "mixamorig" + name;

    static void LowerArm(Transform[] bones, string side, Vector3 headward)
    {
        Transform arm = bones.FirstOrDefault(bone => BoneNamed(bone, side + "Arm"));
        Transform elbow = bones.FirstOrDefault(bone => BoneNamed(bone, side + "ForeArm"));
        if (arm == null || elbow == null) return;
        Vector3 direction = (elbow.position - arm.position).normalized;
        Vector3 rest = (-headward + direction * 0.24f).normalized;
        arm.rotation = Quaternion.FromToRotation(direction, rest) * arm.rotation;
        PrefabUtility.RecordPrefabInstancePropertyModifications(arm);
    }

    static Bounds ModelBounds(GameObject model)
    {
        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) throw new InvalidOperationException("У модели нет видимой геометрии: " + model.name);
        Bounds bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    static Vector3 FlatDirection(Vector3 value)
    {
        value.y = 0f;
        return value.sqrMagnitude > 0.0001f ? value.normalized : Vector3.forward;
    }

    static GameObject Plaque(string name, Transform parent, Vector3 position, Vector3 direction, Vector3 size,
        string value, Font font, float characterSize)
    {
        var board = Target(name, parent, position, Quaternion.LookRotation(direction, Vector3.up), size);
        var surface = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(surface, Command);
        surface.name = "Основа";
        surface.transform.SetParent(board.transform, false);
        surface.transform.localScale = size;
        Object.DestroyImmediate(surface.GetComponent<Collider>());
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Burned.mat");
        if (material != null) surface.GetComponent<Renderer>().sharedMaterial = material;

        var label = ObjectAt(value, board.transform, board.transform.TransformPoint(0f, 0f, -size.z * 0.5f - 0.004f))
            .AddComponent<TextMesh>();
        label.font = font;
        label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        label.text = value;
        label.anchor = TextAnchor.MiddleCenter;
        label.fontSize = 64;
        label.characterSize = characterSize;
        label.color = new Color(0.83f, 0.77f, 0.66f);
        return board;
    }

    static GameObject Target(string name, Transform parent, Vector3 position, Quaternion rotation, Vector3 size)
    {
        var target = ObjectAt(name, parent, position);
        target.transform.rotation = rotation;
        var collider = target.AddComponent<BoxCollider>();
        collider.size = size;
        return target;
    }

    static Light Lamp(string name, Transform root, Vector3 position, Color color, float intensity, float range)
    {
        var light = ObjectAt(name, root, position).AddComponent<Light>();
        light.color = color;
        light.type = LightType.Point;
        light.renderMode = LightRenderMode.ForcePixel;
        light.intensity = intensity;
        light.range = range;
        return light;
    }

    static AudioSource Source(string name, Transform root, Vector3 position, float volume, float range)
    {
        var source = ObjectAt(name, root, position).AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 0.5f;
        source.maxDistance = range;
        source.volume = volume;
        return source;
    }

    static void BuildUI(Ward313Chapter chapter, Font font)
    {
        Transform root = chapter.transform;
        chapter.pauseBlocker = ObjectAt("Блокировка паузы", root, root.position);
        chapter.pauseBlocker.SetActive(false);

        var canvasObject = new GameObject("Интерфейс главы 5", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasObject, Command);
        canvasObject.transform.SetParent(root, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;

        Transform ui = canvasObject.transform;
        chapter.ring = Label(ui, "○", font, 24, Vector2.zero, new Vector2(38f, 38f)).gameObject;
        chapter.ring.SetActive(false);
        chapter.hint = Label(ui, "", font, 20, new Vector2(0f, -62f), new Vector2(480f, 37f));
        chapter.hint.gameObject.SetActive(false);

        var choice = UIObject("Выбор финала", ui);
        chapter.choice = choice.gameObject;
        Stretch(choice);
        chapter.returnButton = ChoiceButton(choice, "ВЕРНУТЬ ВЕЩИ", -137f, font);
        chapter.runButton = ChoiceButton(choice, "УБЕЖАТЬ", 137f, font);
        UnityEventTools.AddPersistentListener(chapter.returnButton.onClick, chapter.ReturnItems);
        UnityEventTools.AddPersistentListener(chapter.runButton.onClick, chapter.RunAway);
        chapter.choice.SetActive(false);

        var black = UIObject("Чёрный экран — флешбэк", ui);
        Stretch(black);
        var cover = black.gameObject.AddComponent<Image>();
        cover.color = Color.black;
        cover.raycastTarget = false;
        chapter.fade = black.gameObject;
        chapter.fade.SetActive(false);
    }

    static Button ChoiceButton(Transform parent, string value, float x, Font font)
    {
        var rect = UIObject(value, parent);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.19f);
        rect.anchoredPosition = new Vector2(x, 0f);
        rect.sizeDelta = new Vector2(248f, 57f);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(0.22f, 0.115f, 0.085f, 0.95f);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        var colors = button.colors;
        colors.highlightedColor = new Color(1f, 0.83f, 0.72f);
        colors.pressedColor = new Color(0.77f, 0.60f, 0.52f);
        colors.disabledColor = Color.white;
        button.colors = colors;
        Label(rect, value, font, 22, Vector2.zero, rect.sizeDelta);
        return button;
    }

    static Text Label(Transform parent, string value, Font font, int size, Vector2 at, Vector2 dimensions)
    {
        RectTransform rect = UIObject(string.IsNullOrEmpty(value) ? "Подсказка" : value, parent);
        rect.anchoredPosition = at;
        rect.sizeDelta = dimensions;
        var label = rect.gameObject.AddComponent<Text>();
        label.text = value;
        label.font = font;
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color(0.93f, 0.87f, 0.82f);
        label.raycastTarget = false;
        var shadow = rect.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(1.4f, -1.4f);
        return label;
    }

    static RectTransform UIObject(string name, Transform parent)
    {
        var item = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(item, Command);
        var rect = (RectTransform)item.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    static GameObject ObjectAt(string name, Transform parent, Vector3 position)
    {
        var item = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(item, Command);
        item.transform.SetParent(parent, false);
        item.transform.position = position;
        return item;
    }
}
#endif
