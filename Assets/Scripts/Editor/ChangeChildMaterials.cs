using UnityEngine;
using UnityEditor;

public class ChangeChildMaterials : EditorWindow
{
    private Material targetMaterial;

    [MenuItem("Tools/Заменить материал у дочерних объектов")]
    public static void ShowWindow()
    {
        GetWindow<ChangeChildMaterials>("Замена материала");
    }

    private void OnGUI()
    {
        GUILayout.Label("Настройки замены", EditorStyles.boldLabel);
        targetMaterial = (Material)EditorGUILayout.ObjectField("Новый материал", targetMaterial, typeof(Material), false);

        if (GUILayout.Button("Применить к выделенным префабам"))
        {
            ApplyMaterialToSelectedPrefabs();
        }
    }

    private void ApplyMaterialToSelectedPrefabs()
    {
        if (targetMaterial == null)
        {
            Debug.LogWarning("Сначала выберите новый материал!");
            return;
        }

        // Получаем все выделенные GameObject (префабы) в окне Project
        GameObject[] selectedPrefabs = Selection.GetFiltered<GameObject>(SelectionMode.Assets);

        if (selectedPrefabs.Length == 0)
        {
            Debug.LogWarning("Выделите хотя бы один префаб в окне Project!");
            return;
        }

        int changedCount = 0;

        foreach (GameObject prefab in selectedPrefabs)
        {
            string assetPath = AssetDatabase.GetAssetPath(prefab);
            if (string.IsNullOrEmpty(assetPath)) continue;

            // Загружаем содержимое префаба для безопасного редактирования
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(assetPath);

            // Получаем все Renderer внутри префаба (включая неактивные)
            Renderer[] renderers = prefabRoot.GetComponentsInChildren<Renderer>(true);

            foreach (Renderer rend in renderers)
            {
                // Пропускаем корневой объект самого префаба
                if (rend.gameObject == prefabRoot) continue;

                // Меняем все слоты материалов на выбранный
                Material[] mats = new Material[rend.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++)
                {
                    mats[i] = targetMaterial;
                }
                foreach (Renderer rent in renderers)
                {
                    if (rend.gameObject == prefabRoot) continue;

                    // Назначаем материал напрямую, а не через массив
                    rend.sharedMaterial = targetMaterial;

                    // Обязательно сообщаем Unity, что компонент изменился
                    EditorUtility.SetDirty(rent);
                    changedCount++;
                }
                changedCount++;
            }

            // Сохраняем и выгружаем префаб
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, assetPath);
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        Debug.Log($"Готово! Материал обновлен у {changedCount} дочерних объектов.");
    }
}
