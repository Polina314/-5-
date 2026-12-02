using UnityEditor;
using UnityEngine;

internal sealed class FlashlightModelInstaller : AssetPostprocessor
{
    const string Folder = "Assets/Art/Flashlight/";
    const string ModelPath = Folder + "Flashlight_001.obj";
    const string TexturePath = Folder + "Flashlight_001.png";
    const string MaterialPath = Folder + "Flashlight_001.mat";
    const string PickupPath = "Assets/Prefabs/Interactive/Flashlight_Pickup.prefab";

    void OnPreprocessTexture()
    {
        if (assetPath == TexturePath)
            ((TextureImporter)assetImporter).filterMode = FilterMode.Point;
    }

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved,
        string[] movedFrom, bool didDomainReload)
    {
        if (!didDomainReload && System.Array.IndexOf(imported, ModelPath) < 0 &&
            System.Array.IndexOf(imported, TexturePath) < 0)
            return;

        EditorApplication.delayCall -= Install;
        EditorApplication.delayCall += Install;
    }

    [MenuItem("Catatonia/Установить модель фонарика")]
    static void Install()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        var source = model != null ? model.GetComponentInChildren<MeshFilter>() : null;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PickupPath);
        if (source == null || source.sharedMesh == null || texture == null || prefab == null)
        {
            Debug.LogWarning("Фонарик: не найдены модель, текстура или префаб подбора.");
            return;
        }

        var root = PrefabUtility.LoadPrefabContents(PickupPath);
        try
        {
            var pickup = root.GetComponent<PickupItem>();
            var filter = root.GetComponent<MeshFilter>();
            var renderer = root.GetComponent<MeshRenderer>();
            if (pickup == null || pickup.type != PickupItem.ItemType.Flashlight || filter == null ||
                renderer == null || filter.sharedMesh == null)
            {
                Debug.LogWarning("Фонарик: префаб подбора имеет другую структуру.");
                return;
            }

            if (filter.sharedMesh == source.sharedMesh)
                return;

            if (filter.sharedMesh.name != "Cube")
            {
                Debug.LogWarning("Фонарик: в префабе уже установлена другая модель.");
                return;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                Shader shader = Shader.Find("Standard");
                if (shader == null)
                {
                    Debug.LogError("Фонарик: не найден шейдер Standard.");
                    return;
                }
                material = new Material(shader) { mainTexture = texture };
                material.SetFloat("_Glossiness", 0.15f);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            filter.sharedMesh = source.sharedMesh;
            renderer.sharedMaterial = material;
            // InventoryUI использует тот же ID для открытия модели фонарика.
            if (pickup.itemId == "key_1")
                pickup.itemId = "flashlight";

            PrefabUtility.SaveAsPrefabAsset(root, PickupPath, out bool saved);
            if (saved)
                Debug.Log("Модель фонарика установлена.");
            else
                Debug.LogError("Фонарик: не удалось сохранить префаб подбора.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
