#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// EDITOR ONLY. Elemento > UI > Add File Slots To Title Menu
// Adds the page with the 3 save files to the title prefab (the prefab that has a TitleScreen AND a MainMenu).
// Says what it creates and asks first. It copies the look of your own lines (OPTIONS button, header, status text).
// Run it again to rebuild the page: only its own page (FilesPage) is replaced, so your changes inside it are lost.
public static class ElementoFileSlotsBuilder
{
    private const string PageName = "FilesPage";

    // canvas 1920 x 1080, from the centre. The frame of the title is about 1256 x 642: everything stays inside.
    private const float FileWidth = 1180f;
    private const float SmallWidth = 280f;

    [MenuItem("Elemento/UI/Add File Slots To Title Menu")]
    private static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("File slots", "Stop Play mode first.", "OK");
            return;
        }

        string path = FindTitlePrefab();
        if (path == null)
        {
            EditorUtility.DisplayDialog("File slots", "No prefab with a TitleScreen and a MainMenu was found. Nothing was changed.", "OK");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(path);

        try
        {
            MainMenu menu = root.GetComponentInChildren<MainMenu>(true);

            if (menu.MainPage == null || menu.OptionsButton == null || menu.StatusText == null || menu.InfoText == null)
            {
                EditorUtility.DisplayDialog("File slots", "The MainMenu of " + path + " has an empty link (Main Page, Options Button, Status Text or Info Text). " +
                                            "Nothing was changed.", "OK");
                return;
            }

            Transform old = menu.MainPage.transform.parent.Find(PageName);

            string message =
                "Prefab: " + path + "\n\n" +
                "This creates inside it:\n" +
                "- " + PageName + ", next to MainPage: a title, 3 file lines, COPY / ERASE / OPTIONS / QUIT, a message line\n\n" +
                "And fills the links of the MainMenu script (Save files page).\n\n" +
                (old != null ? "The " + PageName + " already there is DELETED and built again.\n" : "") +
                "MainPage stays, hidden: it is used again if you empty the Files Page link.\n" +
                "Nothing else is changed. Ctrl+Z does not undo a prefab file: commit first.";

            if (!EditorUtility.DisplayDialog("Add the 3 file slots?", message, "Create", "Cancel")) return;

            if (old != null) Object.DestroyImmediate(old.gameObject);
            Create(menu);

            PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
            if (saved) Debug.Log("File slots: " + PageName + " added to " + path + ".", AssetDatabase.LoadAssetAtPath<GameObject>(path));
            else Debug.LogError("File slots: the prefab could not be saved.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static string FindTitlePrefab()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);

            if (prefab != null && prefab.GetComponentInChildren<TitleScreen>(true) != null
                               && prefab.GetComponentInChildren<MainMenu>(true) != null) return path;
        }

        return null;
    }

    private static void Create(MainMenu menu)
    {
        GameObject page = new GameObject(PageName, typeof(RectTransform));
        page.layer = menu.MainPage.layer;
        page.transform.SetParent(menu.MainPage.transform.parent, false);
        page.transform.SetSiblingIndex(menu.MainPage.transform.GetSiblingIndex() + 1);

        RectTransform rect = page.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        menu.FilesPage = page;
        menu.FilesTitleText = CopyText(menu.InfoText, page.transform, "FilesTitle", menu.PickTitle, 44f, 260f, 60f);

        List<Button> files = new List<Button>();
        for (int i = 0; i < SaveFile.Count; i++)
        {
            Button file = CopyButton(menu.OptionsButton, page.transform, "File" + (i + 1) + "Button",
                                     string.Format(menu.EmptyFileLine, i + 1), 0f, 160f - 90f * i, FileWidth, 34f);

            // the 3 lines start at the same place
            TMP_Text label = file.GetComponentInChildren<TMP_Text>(true);
            label.alignment = TextAlignmentOptions.Left;
            label.margin = new Vector4(30f, 0f, 10f, 0f);
            files.Add(file);
        }

        menu.FileButtons = files.ToArray();
        menu.CopyButton = CopyButton(menu.OptionsButton, page.transform, "CopyButton", "COPY", -450f, -140f, SmallWidth, 36f);
        menu.EraseButton = CopyButton(menu.OptionsButton, page.transform, "EraseButton", "ERASE", -150f, -140f, SmallWidth, 36f);
        menu.FilesOptionsButton = CopyButton(menu.OptionsButton, page.transform, "FilesOptionsButton", "OPTIONS", 150f, -140f, SmallWidth, 36f);
        menu.FilesQuitButton = CopyButton(menu.OptionsButton, page.transform, "FilesQuitButton", "QUIT", 450f, -140f, SmallWidth, 36f);
        menu.FilesStatusText = CopyText(menu.StatusText, page.transform, "FilesStatus", "", 28f, -245f, 100f);

        page.SetActive(false);   // the script shows it after PRESS START
        EditorUtility.SetDirty(menu);
    }

    private static Button CopyButton(Button model, Transform parent, string name, string text, float x, float y, float width, float size)
    {
        Button button = Object.Instantiate(model, parent, false);
        button.name = name;
        button.gameObject.SetActive(true);
        Place((RectTransform)button.transform, x, y, width, 72f);

        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        Place(label.rectTransform, 0f, 0f, width, 72f);
        label.text = text;
        label.fontSize = size;
        return button;
    }

    private static TMP_Text CopyText(TMP_Text model, Transform parent, string name, string text, float size, float y, float height)
    {
        TMP_Text copy = Object.Instantiate(model, parent, false);
        copy.name = name;
        copy.gameObject.SetActive(true);
        Place(copy.rectTransform, 0f, y, FileWidth, height);
        copy.text = text;
        copy.fontSize = size;
        return copy;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, y);
    }
}
#endif
