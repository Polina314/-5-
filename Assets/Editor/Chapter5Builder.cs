using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class Chapter5Builder
{
    const string Menu = "Catatonia/Собрать главу 5";
    const string ActionName = "Собрать главу 5";

    [MenuItem(Menu)]
    static void Build()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/Cacatonia.unity")
        {
            EditorUtility.DisplayDialog("Глава 5", "Открой Assets/Cacatonia.unity в режиме редактирования.", "OK");
            return;
        }

        if (scene.GetRootGameObjects().Any(root => root.GetComponentInChildren<Chapter5Finale>(true) != null))
        {
            EditorUtility.DisplayDialog("Глава 5", "Глава 5 уже добавлена в эту сцену.", "OK");
            return;
        }

        var sequence = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Door313Sequence>(true))
            .FirstOrDefault(item => item.name == "Ending313");
        var door = sequence != null ? sequence.doorObject : null;
        var useDoor = door != null ? door.GetComponent<InteractEvent>() : null;
        var pause = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<PauseMenu>(true)).FirstOrDefault();
        if (useDoor == null || sequence.staticMonster == null || pause == null)
        {
            EditorUtility.DisplayDialog("Глава 5", "Проверь, что в сцене есть Ending313, его дверь с InteractEvent, монстр и меню паузы.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        var group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(ActionName);
        try
        {
            var finale = CreateObject("Chapter5", null, Vector3.zero).AddComponent<Chapter5Finale>();
            finale.doorway = SplitDoor(door);
            BuildWard(finale, sequence.staticMonster);
            BuildUI(finale);

            Undo.RecordObject(useDoor, ActionName);
            // Сохраняем реплику и прочие действия из главы 4. Дверь теперь исчезает под затемнением.
            for (int i = useDoor.onInteract.GetPersistentEventCount() - 1; i >= 0; i--)
            {
                if (useDoor.onInteract.GetPersistentTarget(i) == door &&
                    useDoor.onInteract.GetPersistentMethodName(i) == nameof(GameObject.SetActive))
                    UnityEventTools.RemovePersistentListener(useDoor.onInteract, i);
            }
            UnityEventTools.AddPersistentListener(useDoor.onInteract, finale.Enter);
            PrefabUtility.RecordPrefabInstancePropertyModifications(useDoor);

            Undo.RecordObject(pause, ActionName);
            pause.blockers = (pause.blockers ?? Array.Empty<GameObject>())
                .Concat(new[] { finale.transition.gameObject, finale.choicePanel }).ToArray();
            PrefabUtility.RecordPrefabInstancePropertyModifications(pause);
            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = finale.gameObject;
            Debug.Log("Глава 5 добавлена. Сохрани сцену. Для замены двери меняй дочерний Door313_Model внутри Room313Anchor.", finale);
        }
        catch (Exception)
        {
            Undo.RevertAllDownToGroup(group);
            throw;
        }
    }

    static GameObject SplitDoor(GameObject door)
    {
        var oldMesh = door.GetComponent<MeshFilter>();
        var oldRenderer = door.GetComponent<MeshRenderer>();
        Undo.RecordObject(door, ActionName);
        door.name = "Room313Anchor";
        PrefabUtility.RecordPrefabInstancePropertyModifications(door);
        if (oldMesh == null || oldRenderer == null) return door;

        // Масштаб старой двери переносим на её геометрию. Новая модель наследует единичный масштаб опоры.
        var originalScale = door.transform.localScale;
        var oldCollider = door.GetComponent<MeshCollider>();
        if (oldCollider == null) throw new InvalidOperationException("У Door313 отсутствует MeshCollider.");
        var hitbox = CreateObject("Door313_Interaction", door.transform, Vector3.zero);
        hitbox.layer = door.layer;
        hitbox.transform.localScale = originalScale;
        EditorUtility.CopySerialized(oldCollider, hitbox.AddComponent<MeshCollider>());
        Undo.DestroyObjectImmediate(oldCollider);

        var visual = CreateObject("Door313_Model", door.transform, Vector3.zero);
        visual.layer = door.layer;
        visual.transform.localScale = originalScale;
        var filter = visual.AddComponent<MeshFilter>();
        EditorUtility.CopySerialized(oldMesh, filter);
        var renderer = visual.AddComponent<MeshRenderer>();
        EditorUtility.CopySerialized(oldRenderer, renderer);
        Undo.DestroyObjectImmediate(oldRenderer);
        Undo.DestroyObjectImmediate(oldMesh);
        Undo.RecordObject(door.transform, ActionName);
        door.transform.localScale = Vector3.one;
        PrefabUtility.RecordPrefabInstancePropertyModifications(door.transform);
        return door;
    }

    static void BuildWard(Chapter5Finale finale, GameObject monsterSource)
    {
        var room = CreateObject("Палата 313", finale.transform, new Vector3(0f, 0f, 512f));
        finale.ward = room;
        var ward = room.transform;
        var ash = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Burned.mat");
        var floor = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Floor.mat");
        Block("Пол", ward, new Vector3(0f, -0.1f, 3f), new Vector3(5.8f, 0.2f, 7.2f), floor);
        Block("Потолок", ward, new Vector3(0f, 3.15f, 3f), new Vector3(5.8f, 0.3f, 7.2f), ash);
        Block("Левая стена", ward, new Vector3(-2.8f, 1.5f, 3f), new Vector3(0.2f, 3f, 7f), ash);
        Block("Правая стена", ward, new Vector3(2.8f, 1.5f, 3f), new Vector3(0.2f, 3f, 7f), ash);
        Block("Задняя стена", ward, new Vector3(0f, 1.5f, 6.5f), new Vector3(5.6f, 3f, 0.2f), ash);
        Block("Стена за проёмом", ward, new Vector3(0f, 1.5f, -0.55f), new Vector3(5.6f, 3f, 0.2f), ash);
        Block("Слева от проёма", ward, new Vector3(-1.7f, 1.5f, 0f), new Vector3(2.2f, 3f, 0.15f), ash);
        Block("Справа от проёма", ward, new Vector3(1.7f, 1.5f, 0f), new Vector3(2.2f, 3f, 0.15f), ash);
        Block("Перемычка", ward, new Vector3(0f, 2.65f, 0f), new Vector3(1.25f, 0.7f, 0.15f), ash);
        Lamp("Свет палаты", ward, new Vector3(0.2f, 2.75f, 4.45f), new Color(0.62f, 0.69f, 0.78f), 1.25f, 8f);
        Lamp("Свет в проёме", ward, new Vector3(0f, 2.5f, 0.2f), new Color(0.27f, 0.34f, 0.43f), 1.2f, 4f);

        finale.entrance = CreateObject("Вход игрока", ward, new Vector3(0f, 0f, 0.7f)).transform;
        finale.memoryView = CreateObject("Камера воспоминания", ward, new Vector3(0f, 0f, 3.5f)).transform;
        finale.memoryView.localRotation = Quaternion.Euler(0f, 180f, 0f);

        Prop("Обгоревшая кровать", ward, new Vector3(-1.2f, 0f, 4.5f), "Assets/Furniture/Models/Bed_Hospital_Burned.fbx", 2.1f, Quaternion.identity, true);
        Prop("Обгоревшая тумба", ward, new Vector3(1.65f, 0f, 4.8f), "Assets/Furniture/Models/Nightstand_Burned.fbx", 0.78f, Quaternion.identity, true);
        var patient = Prop("Зимин Т. Е.", ward, new Vector3(-1.2f, 0.66f, 4.5f), "Assets/Models/Boy_for_Unity/Boy.fbx", 1.43f, Quaternion.Euler(90f, 0f, 0f), true);
        AddEvidence(finale, patient, 0, "Зимина Т. Е.", "Без сознания. Дышит.", null);
        var gown = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/Boy_for_Unity/Materials/Gown_Fabric.mat");
        Block("Зелёная рубашка", ward, new Vector3(-1.2f, 0.84f, 4.56f), new Vector3(0.38f, 0.14f, 0.46f), gown, false);
        Block("Повязка", ward, new Vector3(-1.2f, 0.88f, 5.04f), new Vector3(0.19f, 0.07f, 0.11f), null, false);

        var monitor = Block("Монитор", ward, new Vector3(-2.1f, 1.08f, 5.7f), new Vector3(0.55f, 0.38f, 0.22f), ash);
        WorldText("Показания монитора", ward, new Vector3(-2.1f, 1.08f, 5.576f), "♥  72", 0.044f, new Color(0.45f, 1f, 0.62f));
        finale.monitorPulse = Lamp("Импульс монитора", ward, new Vector3(-2.12f, 1.13f, 5.43f), Color.green, 0.85f, 1.5f);
        finale.monitorPulse.enabled = false;
        finale.monitor = monitor.AddComponent<AudioSource>();
        finale.monitor.playOnAwake = false;
        finale.monitor.spatialBlend = 0.8f;
        finale.monitor.volume = 0.58f;

        Block("Остановившиеся часы", ward, new Vector3(0f, 2.38f, 6.36f), new Vector3(0.72f, 0.34f, 0.13f), ash, false);
        WorldText("3:13", ward, new Vector3(0f, 2.38f, 6.28f), "3:13", 0.08f, new Color(0.88f, 0.71f, 0.60f));

        Block("Полка со следами в пыли", ward, new Vector3(1.57f, 0.85f, 3.15f), new Vector3(1.55f, 0.10f, 0.75f), ash);
        AddEvidence(finale, Block("След плеера", ward, new Vector3(1.02f, 0.91f, 3.11f), new Vector3(0.22f, 0.03f, 0.13f), floor),
            1, "след плеера", "В пыли остался след от старого плеера.", null);
        AddEvidence(finale, Block("След фотографии", ward, new Vector3(1.52f, 0.91f, 3.11f), new Vector3(0.24f, 0.03f, 0.17f), floor),
            2, "след фотографии", "", "Assets/Items/Sprites/Photo_view.png");
        AddEvidence(finale, Block("След медкарты", ward, new Vector3(2.04f, 0.91f, 3.11f), new Vector3(0.26f, 0.03f, 0.23f), floor),
            3, "след медкарты", "Зимин Т. Е.", "Assets/Items/Sprites/MedCard_view.png");

        BuildMemory(finale, ward, ash);
        BuildWatcher(finale, ward, monsterSource);
        room.SetActive(false);
    }

    static void BuildMemory(Chapter5Finale finale, Transform ward, Material ash)
    {
        var memory = CreateObject("Видение Громова", ward, Vector3.zero);
        finale.memory = memory;
        var root = memory.transform;
        var doctor = CreateObject("Силуэт Громова", root, new Vector3(-0.36f, 0f, 1.15f)).transform;
        Block("Пальто", doctor, new Vector3(0f, 1.04f, 0f), new Vector3(0.55f, 1.04f, 0.32f), ash, false);
        Block("Голова", doctor, new Vector3(0f, 1.71f, 0f), new Vector3(0.23f, 0.29f, 0.22f), ash, false, PrimitiveType.Sphere);
        Block("Рука", doctor, new Vector3(0.3f, 1.27f, 0.24f), new Vector3(0.14f, 0.16f, 0.48f), ash, false);
        Block("Левая нога", doctor, new Vector3(-0.13f, 0.34f, 0f), new Vector3(0.19f, 0.68f, 0.24f), ash, false);
        Block("Правая нога", doctor, new Vector3(0.13f, 0.34f, 0f), new Vector3(0.19f, 0.68f, 0.24f), ash, false);
        Prop("Диктофон Громова", doctor, new Vector3(0.3f, 1.35f, 0.5f), "Assets/Items/Models/Dictaphone_Chief.fbx", 0.21f, Quaternion.Euler(70f, 0f, 0f), false);

        var flame = CreateObject("Огонь", root, new Vector3(0.55f, 0.05f, 1.15f));
        flame.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var particles = flame.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.82f, 0.15f, 0.015f), new Color(1f, 0.7f, 0.18f));
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.29f);
        var emission = particles.emission;
        emission.rateOverTime = 145f;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.55f;
        var material = AssetDatabase.GetBuiltinExtraResource<Material>("Default-ParticleSystem.mat");
        if (material != null) particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;

        Lamp("Отблеск огня", root, new Vector3(0.38f, 0.95f, 1f), new Color(1f, 0.25f, 0.045f), 4f, 7f);
        finale.fire = flame.AddComponent<AudioSource>();
        finale.fire.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/fire_crackle.wav");
        finale.fire.loop = true;
        finale.fire.playOnAwake = false;
        finale.fire.spatialBlend = 0.7f;
        memory.SetActive(false);
    }

    static void BuildWatcher(Chapter5Finale finale, Transform ward, GameObject source)
    {
        var watcher = Object.Instantiate(source, ward, false);
        Undo.RegisterCreatedObjectUndo(watcher, ActionName);
        watcher.name = "Монстр в проёме";
        watcher.transform.localPosition = new Vector3(0f, 0f, 0.18f);
        watcher.transform.localRotation = Quaternion.identity;
        foreach (var behaviour in watcher.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
        foreach (var agent in watcher.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) agent.enabled = false;
        foreach (var collider in watcher.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        foreach (var animator in watcher.GetComponentsInChildren<Animator>(true)) animator.applyRootMotion = false;
        watcher.SetActive(true);
        Fit(watcher, 2.12f, new Vector3(0f, 0f, 0.18f), true);
        watcher.SetActive(false);
        finale.watcher = watcher;
    }

    static void AddEvidence(Chapter5Finale finale, GameObject target, int index, string title, string text, string image)
    {
        var evidence = target.AddComponent<Chapter5Evidence>();
        evidence.finale = finale;
        evidence.index = index;
        evidence.title = title;
        evidence.image = image != null ? AssetDatabase.LoadAssetAtPath<Sprite>(image) : null;
        evidence.description = evidence.image == null && string.IsNullOrEmpty(text) ? "В пыли остался прямоугольный след." : text;
    }

    static GameObject Prop(string name, Transform parent, Vector3 position, string path, float size, Quaternion rotation, bool solid)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null) throw new InvalidOperationException("Не найден ассет " + path);

        var root = CreateObject(name, parent, position);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, root.transform);
        model.transform.localRotation = rotation;
        var bounds = Fit(model, size, Vector3.zero, false);
        if (solid)
        {
            var box = root.AddComponent<BoxCollider>();
            box.center = bounds.center - root.transform.position;
            box.size = bounds.size;
        }
        return root;
    }

    static Bounds Fit(GameObject model, float size, Vector3 bottom, bool heightOnly)
    {
        var bounds = ModelBounds(model);
        float longest = heightOnly ? bounds.size.y : Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        if (longest <= 0.001f) throw new InvalidOperationException("У модели нет размеров: " + model.name);
        model.transform.localScale *= size / longest;
        bounds = ModelBounds(model);
        var currentBottom = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        model.transform.position += model.transform.parent.TransformPoint(bottom) - currentBottom;
        return ModelBounds(model);
    }

    static Bounds ModelBounds(GameObject model)
    {
        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) throw new InvalidOperationException("У модели нет Renderer: " + model.name);
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    static GameObject Block(string name, Transform parent, Vector3 position, Vector3 size, Material material, bool solid = true, PrimitiveType type = PrimitiveType.Cube)
    {
        var block = GameObject.CreatePrimitive(type);
        Undo.RegisterCreatedObjectUndo(block, ActionName);
        block.name = name;
        block.transform.SetParent(parent, false);
        block.transform.localPosition = position;
        block.transform.localScale = size;
        if (material != null) block.GetComponent<Renderer>().sharedMaterial = material;
        if (!solid) Object.DestroyImmediate(block.GetComponent<Collider>());
        return block;
    }

    static Light Lamp(string name, Transform parent, Vector3 position, Color color, float intensity, float range)
    {
        var light = CreateObject(name, parent, position).AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.renderMode = LightRenderMode.ForcePixel;
        return light;
    }

    static void WorldText(string name, Transform parent, Vector3 position, string value, float size, Color color)
    {
        var label = CreateObject(name, parent, position).AddComponent<TextMesh>();
        var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/arial.ttf");
        if (font != null)
        {
            label.font = font;
            label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }
        label.text = value;
        label.fontSize = 64;
        label.characterSize = size;
        label.anchor = TextAnchor.MiddleCenter;
        label.color = color;
    }

    static void BuildUI(Chapter5Finale finale)
    {
        var canvas = new GameObject("Chapter5 UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvas, ActionName);
        canvas.transform.SetParent(finale.transform, false);
        var c = canvas.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 80;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;

        var fade = Overlay("Переход", canvas.transform, Color.black);
        fade.GetComponent<Image>().raycastTarget = false;
        finale.transition = fade.AddComponent<CanvasGroup>();
        finale.transition.alpha = 0f;
        finale.transition.blocksRaycasts = false;
        fade.SetActive(false);

        var choice = Overlay("Выбор", canvas.transform, new Color(0.035f, 0.025f, 0.022f, 0.94f));
        finale.choicePanel = choice;
        var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/arial.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        finale.choiceTitle = Label("Палата 313", choice.transform, new Vector2(0f, 85f), new Vector2(780f, 140f), font, 38);
        finale.stayButton = ChoiceButton("Остаться", choice.transform, -155f, font);
        finale.leaveButton = ChoiceButton("Уйти", choice.transform, 155f, font);
        finale.menuButton = ChoiceButton("В главное меню", choice.transform, 0f, font);
        finale.menuButton.gameObject.SetActive(false);
        choice.SetActive(false);
    }

    static GameObject Overlay(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        Undo.RegisterCreatedObjectUndo(go, ActionName);
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        go.GetComponent<Image>().color = color;
        return go;
    }

    static Button ChoiceButton(string title, Transform parent, float x, Font font)
    {
        var rect = UIRect(title, parent, new Vector2(x, -35f), new Vector2(258f, 62f));
        var image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(0.36f, 0.20f, 0.17f);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        Label(title, rect, Vector2.zero, rect.sizeDelta, font, 25);
        return button;
    }

    static Text Label(string value, Transform parent, Vector2 position, Vector2 size, Font font, int fontSize)
    {
        var text = UIRect("Текст", parent, position, size).gameObject.AddComponent<Text>();
        text.text = value;
        text.font = font;
        text.fontSize = fontSize;
        text.color = new Color(0.92f, 0.87f, 0.8f);
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        return text;
    }

    static RectTransform UIRect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, ActionName);
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    static GameObject CreateObject(string name, Transform parent, Vector3 position)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, ActionName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        return go;
    }
}
