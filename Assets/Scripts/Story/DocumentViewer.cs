using System;
using UnityEngine;
using UnityEngine.UI;

// Просмотр многостраничных документов на весь экран (папка «Дело 313»).
// Вешать никуда не надо: создаёт себе Canvas сам при первом открытии.
// Управление: ← → / A D / колёсико / клик по краям — листать;  E / Esc — закрыть.
// Пока открыто — игрок не ходит и не крутит камерой.
public class DocumentViewer : MonoBehaviour
{
    public static bool IsOpen => inst != null && inst.root.activeSelf;
    public static bool JustClosed => inst != null && Time.frameCount - inst.closedFrame <= 1;
    static DocumentViewer inst;

    GameObject root; Image page; Text counter, hintL, hintR;
    Sprite[] pages; int index; int openedFrame, closedFrame = -10;
    AudioClip flip; AudioSource src; Action<int> onShown;
    FirstPersonController fpc; bool fpcWas;

    public static void Show(Sprite[] pages, AudioClip flipSound, AudioSource source, Action<int> onPageShown)
    {
        if (inst == null) Create();
        inst.pages = pages; inst.flip = flipSound; inst.src = source; inst.onShown = onPageShown;
        inst.Open();
    }

    static void Create()
    {
        var go = new GameObject("DocumentViewer"); inst = go.AddComponent<DocumentViewer>();
        var canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 510;
        var sc = go.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
        inst.root = New("Root", go.transform); Stretch(inst.root);
        var dim = New("Dim", inst.root.transform); Stretch(dim); dim.AddComponent<Image>().color = new Color(0, 0, 0, 0.86f);
        var pg = New("Page", inst.root.transform); var rt = pg.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.52f); rt.sizeDelta = new Vector2(1400, 960);
        inst.page = pg.AddComponent<Image>(); inst.page.preserveAspect = true;
        inst.counter = Label("Counter", new Vector2(0.5f, 0f), new Vector2(0, 46), TextAnchor.MiddleCenter, 26);
        inst.hintL = Label("Left", new Vector2(0.06f, 0.5f), Vector2.zero, TextAnchor.MiddleCenter, 60);
        inst.hintR = Label("Right", new Vector2(0.94f, 0.5f), Vector2.zero, TextAnchor.MiddleCenter, 60);
        inst.hintL.text = "‹"; inst.hintR.text = "›";
        inst.root.SetActive(false);
    }

    static GameObject New(string n, Transform p) { var g = new GameObject(n, typeof(RectTransform)); g.transform.SetParent(p, false); return g; }
    static void Stretch(GameObject g) { var r = g.GetComponent<RectTransform>(); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    static Text Label(string n, Vector2 anchor, Vector2 pos, TextAnchor al, int size)
    {
        var g = New(n, inst.root.transform); var r = g.GetComponent<RectTransform>();
        r.anchorMin = r.anchorMax = anchor; r.anchoredPosition = pos; r.sizeDelta = new Vector2(900, 80);
        var t = g.AddComponent<Text>(); t.alignment = al; t.fontSize = size; t.color = new Color(0.82f, 0.8f, 0.74f, 0.85f);
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); return t;
    }

    void Open()
    {
        index = 0; root.SetActive(true); openedFrame = Time.frameCount;
        fpc = FindObjectOfType<FirstPersonController>(); if (fpc != null) { fpcWas = fpc.enabled; fpc.enabled = false; }
        ShowPage();
    }

    void Close() { root.SetActive(false); closedFrame = Time.frameCount; if (fpc != null) fpc.enabled = fpcWas; }

    void Turn(int d)
    {
        int n = Mathf.Clamp(index + d, 0, pages.Length - 1);
        if (n == index) return;
        index = n; if (flip != null && src != null) src.PlayOneShot(flip); ShowPage();
    }

    void ShowPage()
    {
        page.sprite = pages[index];
        counter.text = $"{index + 1} / {pages.Length}      ← →  листать      E / Esc — закрыть";
        hintL.enabled = index > 0; hintR.enabled = index < pages.Length - 1;
        onShown?.Invoke(index);
    }

    void Update()
    {
        if (!root.activeSelf || Time.frameCount <= openedFrame) return;
        if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) || Input.mouseScrollDelta.y < 0) Turn(1);
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A) || Input.mouseScrollDelta.y > 0) Turn(-1);
        if (Input.GetMouseButtonDown(0)) Turn(Input.mousePosition.x > Screen.width * 0.5f ? 1 : -1);
    }
}
