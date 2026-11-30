using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Диктофон главврача Громова (кабинет главврача, глава 3).
// 3 записи. Игрок жмёт E — играет следующая запись, внизу экрана идут СУБТИТРЫ:
//   «ГРОМОВ: …» — слова на плёнке;  курсивом — мысли героя о том, что он слышит (шаги, стук, огонь).
// Работает и БЕЗ озвучки: если аудио не положено, запись «проигрывается» по субтитрам с таймингом.
// Текст всех записей уже вписан в скрипт (заполнится сам). Можно поправить в инспекторе: Records -> Lines.
//
// Повесить на корневой объект Dictaphone_Chief (из Dictaphone_Chief.fbx).
// Работает с вашей системой взаимодействия (IInteractable, PlayerInteraction).
public class ChiefDictaphone : MonoBehaviour, IInteractable
{
    [System.Serializable]
    public class SubLine
    {
        [Tooltip("Через сколько секунд от начала записи показать")] public float start;
        [Tooltip("Сколько секунд держать на экране")] public float duration = 3f;
        [Tooltip("true = мысль героя (курсивом, серым) — что он слышит на плёнке; false = слова Громова")] public bool isSound;
        [TextArea(1, 3)] public string text;
    }

    [System.Serializable]
    public class Record
    {
        public string title = "Запись";
        [Tooltip("Озвучка (необязательно). Пусто — запись идёт только субтитрами")]
        public AudioClip clip;
        public List<SubLine> lines = new List<SubLine>();
    }

    public List<Record> records = new List<Record>();

    [Header("Звуки (необязательно)")]
    public AudioClip clickSound;
    [Tooltip("Фон под запись без озвучки: шипение плёнки (зацикленный короткий звук)")]
    public AudioClip tapeHiss;

    [Header("Кнопка PLAY")]
    [Tooltip("Дочерний объект Dictaphone_PlayButton. Пусто — найдётся сам")]
    public Transform playButton;
    public float pressDepth = 0.0015f;

    [Header("События")]
    [Tooltip("Когда дослушана ПОСЛЕДНЯЯ запись (1 раз) — например, включить ключ от лифта")]
    public UnityEvent onFinished;

    [Header("Субтитры")]
    public int fontSize = 30;
    public Color speechColor = new Color(0.95f, 0.93f, 0.88f);
    public Color soundColor = new Color(0.72f, 0.74f, 0.80f);   // цвет мыслей героя

    int current;              // какая запись сейчас/следующая
    bool playing, finishedOnce;
    float t, length;
    AudioSource voice, hiss;
    Vector3 buttonUp;

    // ---------- UI ----------
    static GameObject ui; static Text uiTitle, uiLine; static Image uiBack;

    void Reset() { FillDefault(); }

    void Awake()
    {
        if (records == null || records.Count == 0) FillDefault();
        voice = gameObject.AddComponent<AudioSource>(); voice.playOnAwake = false; voice.spatialBlend = 1f; voice.minDistance = 0.6f; voice.maxDistance = 8f;
        hiss = gameObject.AddComponent<AudioSource>(); hiss.playOnAwake = false; hiss.loop = true; hiss.spatialBlend = 1f; hiss.volume = 0.35f;
        if (playButton == null) playButton = transform.Find("Dictaphone_PlayButton");
        if (playButton != null) buttonUp = playButton.localPosition;
        if (!GetComponentInChildren<Collider>()) gameObject.AddComponent<BoxCollider>();
    }

    public string GetPrompt()
    {
        if (playing) return "Остановить запись";
        return $"Включить диктофон ({records[current].title})";
    }

    public void Interact(PlayerInteraction player)
    {
        if (clickSound != null) voice.PlayOneShot(clickSound);
        if (playing) Stop(false); else Play();
    }

    void Play()
    {
        var r = records[current];
        playing = true; t = 0f;
        length = 0f;
        foreach (var l in r.lines) length = Mathf.Max(length, l.start + l.duration);
        if (r.clip != null) { voice.clip = r.clip; voice.Play(); length = Mathf.Max(length, r.clip.length); }
        else if (tapeHiss != null) { hiss.clip = tapeHiss; hiss.Play(); }
        if (playButton != null) playButton.localPosition = buttonUp - Vector3.up * pressDepth;
        ShowUI(true); uiTitle.text = $"ДИКТОФОН — {r.title} из {records.Count}";
    }

    void Stop(bool reachedEnd)
    {
        playing = false; voice.Stop(); hiss.Stop();
        if (playButton != null) playButton.localPosition = buttonUp;
        ShowUI(false);
        if (reachedEnd)
        {
            current++;
            if (current >= records.Count)
            {
                current = 0;
                if (!finishedOnce) { finishedOnce = true; onFinished?.Invoke(); }
            }
        }
    }

    void Update()
    {
        if (!playing) return;
        var r = records[current];
        t = (r.clip != null && voice.isPlaying) ? voice.time : t + Time.deltaTime;
        SubLine show = null;
        foreach (var l in r.lines) if (t >= l.start && t < l.start + l.duration) show = l;
        if (show == null) { uiLine.text = ""; uiBack.enabled = false; }
        else
        {
            uiBack.enabled = true;
            uiLine.fontStyle = show.isSound ? FontStyle.Italic : FontStyle.Normal;
            uiLine.color = show.isSound ? soundColor : speechColor;
            uiLine.text = show.isSound ? show.text : "ГРОМОВ: " + show.text;
        }
        if (t >= length) Stop(true);
    }

    void ShowUI(bool on)
    {
        if (ui == null) CreateUI();
        uiLine.fontSize = fontSize;
        ui.SetActive(on);
    }

    static void CreateUI()
    {
        ui = new GameObject("DictaphoneSubtitles");
        var c = ui.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 490;
        var s = ui.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f;
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var back = new GameObject("Back", typeof(RectTransform)); back.transform.SetParent(ui.transform, false);
        var br = back.GetComponent<RectTransform>(); br.anchorMin = new Vector2(0.15f, 0f); br.anchorMax = new Vector2(0.85f, 0f);
        br.pivot = new Vector2(0.5f, 0f); br.anchoredPosition = new Vector2(0, 60); br.sizeDelta = new Vector2(0, 110);
        uiBack = back.AddComponent<Image>(); uiBack.color = new Color(0, 0, 0, 0.55f);

        var line = new GameObject("Line", typeof(RectTransform)); line.transform.SetParent(back.transform, false);
        var lr = line.GetComponent<RectTransform>(); lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = new Vector2(24, 8); lr.offsetMax = new Vector2(-24, -8);
        uiLine = line.AddComponent<Text>(); uiLine.font = font; uiLine.alignment = TextAnchor.MiddleCenter; uiLine.horizontalOverflow = HorizontalWrapMode.Wrap;
        line.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);

        var title = new GameObject("Title", typeof(RectTransform)); title.transform.SetParent(ui.transform, false);
        var tr = title.GetComponent<RectTransform>(); tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0f); tr.pivot = new Vector2(0.5f, 0f);
        tr.anchoredPosition = new Vector2(0, 178); tr.sizeDelta = new Vector2(900, 34);
        uiTitle = title.AddComponent<Text>(); uiTitle.font = font; uiTitle.fontSize = 20; uiTitle.alignment = TextAnchor.MiddleCenter;
        uiTitle.color = new Color(0.85f, 0.25f, 0.2f, 0.9f);
        ui.SetActive(false);
    }

    // ---------- текст записей по умолчанию ----------
    [ContextMenu("Заполнить текст записей заново")]
    void FillDefault()
    {
        records = new List<Record>();
        var r1 = NewRecord("Запись 1");
        Add(r1, true, "Щелчок… плёнка шипит. Старая запись.", 2.8f);
        Add(r1, false, "Двадцать второе сентября, две тысячи третий.");
        Add(r1, false, "Протокол триста тринадцать, сеанс первый.");
        Add(r1, false, "Объект в ступоре, на речь не реагирует. Подаю сигнал.");
        Add(r1, true, "Стук… два раза. Как в той записке.", 3f);
        Add(r1, true, "Тишина. Он чего-то ждёт?", 2.5f);
        Add(r1, false, "…Девять секунд. Он повернул голову на звук.");
        Add(r1, false, "Он всё слышит. Сознание на месте, оно просто заперто.");
        Add(r1, true, "Щелчок. Запись кончилась.", 2f);

        var r2 = NewRecord("Запись 2");
        Add(r2, true, "Опять его голос.", 2.2f);
        Add(r2, false, "Тридцать первое октября. Галкина написала в горздрав. Четвёртого — проверка.");
        Add(r2, false, "И сегодня объект заговорил. Сказал «мама».");
        Add(r2, true, "Он замолчал… надолго.", 2.5f);
        Add(r2, false, "Он должен замолчать. Но не умереть — он мне ещё нужен.");
        Add(r2, false, "Глубокая медикаментозная кома: слышит, но сказать ничего не может.");
        Add(r2, false, "Идеальный объект.");
        Add(r2, false, "А для всех остальных… для всех остальных его больше не будет.");
        Add(r2, true, "«Объект»… Он про пациента. Про живого человека.", 3.2f);

        var r3 = NewRecord("Запись 3");
        Add(r3, true, "Шаги… ключи звенят. Он куда-то идёт ночью.", 3.5f);
        Add(r3, false, "(тихо) Третье ноября, три ноль пять. Персонал отпущен.");
        Add(r3, false, "Не бойся, Тимофей. Ты просто уснёшь.");
        Add(r3, true, "Звякнуло стекло… ампула? Он делает ему укол?", 3.2f);
        Add(r3, false, "Пульс сорок… тридцать шесть. Хорошо.");
        Add(r3, false, "Теперь ты только слушаешь.");
        Add(r3, true, "Скрип колёс… каталка. Он его куда-то увозит?", 3.2f);
        Add(r3, true, "Шаги вернулись. Что-то льётся…", 3f);
        Add(r3, false, "Розетка у кровати. Короткое замыкание. Тела никто не увидит.");
        Add(r3, true, "Спичка…", 2f);
        Add(r3, true, "Треск. Это огонь. Он поджёг палату.", 3f);
        Add(r3, true, "Дверь хлопнула. Ключ — два оборота. Он её запер.", 3.2f);
        Add(r3, true, "Опять каталка… Наверное, это главврач уходит. С ним.", 3.5f);
        Add(r3, true, "Стук… два раза. Это не Громов. Это мальчик.", 3.5f);
        Add(r3, false, "(шёпотом) …Ты же спишь.", 3f);
        Add(r3, true, "Щелчок. Он был живой. Тело не сгорело — его увезли.", 4f);
        records.Add(r1); records.Add(r2); records.Add(r3);
    }

    Record NewRecord(string title) => new Record { title = title };

    // время строки считается само: длина текста / скорость чтения, минимум 2 сек
    static void Add(Record r, bool sound, string text, float dur = -1f)
    {
        float start = 0f;
        if (r.lines.Count > 0) { var p = r.lines[r.lines.Count - 1]; start = p.start + p.duration + 0.25f; }
        if (dur < 0) dur = Mathf.Max(2.2f, text.Length / 14f + 0.8f);
        r.lines.Add(new SubLine { start = start, duration = dur, isSound = sound, text = text });
    }
}
