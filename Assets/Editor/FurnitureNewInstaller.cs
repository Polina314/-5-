using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class FurnitureNewInstaller
{
    const string Command = "Расставить новую мебель";
    const string NewPrefab = "Assets/Furniture_New_Layout/Furniture_New.prefab";
    const string OldPrefab = "Assets/Furniture_Placed.prefab";

    [MenuItem("Catatonia/" + Command)]
    static void Install()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/Cacatonia.unity")
        {
            EditorUtility.DisplayDialog(Command, "Открой Assets/Cacatonia.unity вне Play Mode.", "OK");
            return;
        }

        var roots = scene.GetRootGameObjects();
        var transforms = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
        var installed = transforms.FirstOrDefault(t => IsPrefabRoot(t, NewPrefab));
        if (installed != null)
        {
            Selection.activeGameObject = installed.gameObject;
            EditorUtility.DisplayDialog(Command, "Новая мебель уже расставлена.", "OK");
            return;
        }

        var old = transforms.Where(t => IsPrefabRoot(t, OldPrefab)).ToArray();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NewPrefab);
        if (old.Length != 1 || !old[0].gameObject.activeInHierarchy || prefab == null ||
            prefab.GetComponentsInChildren<MeshFilter>(true).Any(f => f.sharedMesh == null))
        {
            EditorUtility.DisplayDialog(Command, "Нужны активный Furniture_Placed и импортированный комплект Furniture_New.", "OK");
            return;
        }

        var oldRoot = old[0];
        var protectedObjects = FindProtected(roots, oldRoot);
        var oldMeshes = oldRoot.GetComponentsInChildren<MeshFilter>(true)
            .Where(IsFurniture).ToArray();
        var retained = roots.SelectMany(root => root.GetComponentsInChildren<MeshFilter>())
            .Where(f => IsFurniture(f) && (!f.transform.IsChildOf(oldRoot) || protectedObjects.Contains(f.transform)))
            .Select(f => new Piece(f)).ToArray();

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(Command);
        try
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(instance, Command);
            instance.transform.SetParent(oldRoot.parent, false);
            instance.transform.localPosition = oldRoot.localPosition;
            instance.transform.localRotation = oldRoot.localRotation;
            instance.transform.localScale = oldRoot.localScale;
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);

            var incoming = instance.GetComponentsInChildren<MeshFilter>()
                .Where(IsFurniture).Select(f => new Piece(f)).ToArray();
            var suppressed = new HashSet<MeshFilter>();
            // Leave existing scripted and standalone props in place, including their colliders.
            foreach (var piece in incoming)
            {
                if (!retained.Any(existing => Duplicates(piece, existing))) continue;
                suppressed.Add(piece.Filter);
                Hide(piece.Filter.GetComponent<MeshRenderer>());
            }

            foreach (var f in oldMeshes)
            {
                if (protectedObjects.Contains(f.transform)) continue;
                if (f.TryGetComponent<MeshRenderer>(out var renderer)) Hide(renderer);
                foreach (var collider in f.GetComponents<Collider>())
                    if (!collider.isTrigger) DisableCollider(collider);
            }

            int colliders = 0;
            foreach (var piece in incoming)
            {
                var filter = piece.Filter;
                if (suppressed.Contains(filter) || !filter.gameObject.activeInHierarchy) continue;
                if (filter.sharedMesh.bounds.size.sqrMagnitude < 0.02f ||
                    filter.GetComponent<Collider>() != null) continue;
                var collider = Undo.AddComponent<MeshCollider>(filter.gameObject);
                collider.sharedMesh = filter.sharedMesh;
                colliders++;
            }

            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = instance;
            Debug.Log($"Новая мебель: {incoming.Length - suppressed.Count}, скрыто совпадающих моделей: {suppressed.Count}, добавлено коллайдеров: {colliders}.", instance);
            EditorUtility.DisplayDialog(Command, "Мебель расставлена. Проверь сцену и сохрани Ctrl+S. Для отмены установки нажми Ctrl+Z.", "OK");
        }
        catch (Exception exception)
        {
            Undo.RevertAllDownToGroup(group);
            Debug.LogException(exception);
            EditorUtility.DisplayDialog(Command, "Установка отменена. Подробности в Console.", "OK");
        }
    }

    static bool IsPrefabRoot(Transform t, string path)
    {
        return PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) &&
            PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) == path;
    }

    static bool IsFurniture(MeshFilter filter)
    {
        if (filter.sharedMesh == null || !filter.TryGetComponent<MeshRenderer>(out _)) return false;
        string path = AssetDatabase.GetAssetPath(filter.sharedMesh);
        return path.StartsWith("Assets/Furniture_for_Unity/", StringComparison.Ordinal) ||
            path.StartsWith("Assets/Furniture/", StringComparison.Ordinal) ||
            path.StartsWith("Assets/Furniture_New_Layout/", StringComparison.Ordinal);
    }

    static HashSet<Transform> FindProtected(GameObject[] roots, Transform oldRoot)
    {
        var result = new HashSet<Transform>();
        foreach (var root in roots)
        {
            foreach (var component in root.GetComponentsInChildren<Component>(true))
            {
                if (component == null || component is Transform || component is MeshFilter ||
                    component is Renderer || (component is Collider collider && !collider.isTrigger)) continue;

                KeepHierarchy(component.transform, oldRoot, result);
                var property = new SerializedObject(component).GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference ||
                        property.propertyPath == "m_GameObject" ||
                        EditorUtility.IsPersistent(property.objectReferenceValue)) continue;
                    if (property.objectReferenceValue is GameObject obj) KeepHierarchy(obj.transform, oldRoot, result);
                    if (property.objectReferenceValue is Component target) KeepHierarchy(target.transform, oldRoot, result);
                }
            }
        }
        return result;
    }

    static void KeepHierarchy(Transform node, Transform root, HashSet<Transform> result)
    {
        if (node == root || !node.IsChildOf(root)) return;
        foreach (var child in node.GetComponentsInChildren<Transform>(true)) result.Add(child);
        for (var parent = node.parent; parent != root; parent = parent.parent) result.Add(parent);
    }

    struct Piece
    {
        public readonly MeshFilter Filter;
        public readonly Bounds Bounds;
        public readonly string Model;

        public Piece(MeshFilter filter)
        {
            Filter = filter;
            Bounds = filter.GetComponent<MeshRenderer>().bounds;
            Model = System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(filter.sharedMesh));
        }
    }

    static bool Duplicates(Piece a, Piece b)
    {
        Vector3 distance = a.Bounds.center - b.Bounds.center;
        if (Mathf.Abs(distance.y) > 0.7f) return false;
        if (string.Equals(a.Model, b.Model, StringComparison.OrdinalIgnoreCase))
            return distance.sqrMagnitude <= 0.8f * 0.8f;

        // A changed model can still occupy the same position as a protected object.
        return distance.sqrMagnitude < 0.4f * 0.4f && a.Bounds.Intersects(b.Bounds) &&
            a.Bounds.size.sqrMagnitude > 0.4f && b.Bounds.size.sqrMagnitude > 0.4f;
    }

    static void Hide(Renderer renderer)
    {
        if (!renderer.enabled) return;
        Undo.RecordObject(renderer, Command);
        renderer.enabled = false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
    }

    static void DisableCollider(Collider collider)
    {
        if (!collider.enabled) return;
        Undo.RecordObject(collider, Command);
        collider.enabled = false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
    }
}
