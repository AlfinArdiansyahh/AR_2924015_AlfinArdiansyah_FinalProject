using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEditor.XR.ARSubsystems;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Simulation;

/// <summary>
/// Editor utility that configures the Motherboard marker, URP materials, Prefab,
/// XR Reference Image Library, XR Simulation Environment, and UAS_Motherboard scene.
/// </summary>
public static class UasMotherboardBuilder
{
    private const string MarkerPath = "Assets/Markers/Marker_Motherboard.png";
    private const string LibraryPath = "Assets/Markers/ARMarkerLibrary.asset";
    private const string ModelPath = "Assets/Models/Motherboard.obj";
    private const string PcbTexturePath = "Assets/Models/Textures/Motherboard_PCB.png";
    private const string MaterialsFolder = "Assets/Models/Materials";
    private const string PrefabPath = "Assets/Prefabs/Motherboard.prefab";
    private const string BaseScenePath = "Assets/Scenes/Pertemuan09_ARSetup.unity";
    private const string TargetScenePath = "Assets/Scenes/UAS_Motherboard.unity";
    private const string AudioClipPath = "Assets/audio/sfx_lonceng.wav";
    private const string DefaultSimEnvPath = "Packages/com.unity.xr.arfoundation/Assets/Prefabs/DefaultSimulationEnvironment.prefab";
    private const string CustomSimEnvPath = "Assets/XR/MotherboardSimulationEnvironment.prefab";
    private const string SimPrefsPath = "Assets/XR/UserSimulationSettings/Resources/XRSimulationPreferences.asset";
    private const string MarkerImageName = "Marker_Motherboard";

    [MenuItem("Tools/UAS Motherboard/Build All Assets & Scene")]
    public static void BuildAll()
    {
        EnsureFolder("Assets/Models");
        EnsureFolder(MaterialsFolder);
        EnsureFolder("Assets/Prefabs");
        EnsureFolder("Assets/XR");
        EnsureFolder("Assets/Scenes");

        ConfigureMarkerTextureImporter();
        Dictionary<string, Material> materials = CreateOrUpdateUrpMaterials();
        GameObject motherboardPrefab = CreateMotherboardPrefab(materials);
        XRReferenceImageLibrary library = UpdateReferenceImageLibrary();
        ConfigureSimulationEnvironment();
        BuildUasMotherboardScene(library, motherboardPrefab);
        UpdateBuildSettings();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[UasMotherboardBuilder] BuildAll completed successfully.");
    }

    private static void ConfigureMarkerTextureImporter()
    {
        TextureImporter importer = AssetImporter.GetAtPath(MarkerPath) as TextureImporter;
        if (importer == null)
        {
            throw new FileNotFoundException("Marker texture not found at " + MarkerPath);
        }

        bool changed = false;
        if (!importer.isReadable)
        {
            importer.isReadable = true;
            changed = true;
        }
        if (importer.maxTextureSize < 2048)
        {
            importer.maxTextureSize = 2048;
            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
        }
    }

    private static Dictionary<string, Material> CreateOrUpdateUrpMaterials()
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
        {
            throw new InvalidOperationException("Universal Render Pipeline/Lit shader not found.");
        }

        Texture2D pcbTex = AssetDatabase.LoadAssetAtPath<Texture2D>(PcbTexturePath);

        var specs = new (string name, Color color, float metallic, float smoothness, Texture2D tex)[]
        {
            ("PCB_Mat", new Color(0.88f, 0.92f, 0.88f, 1f), 0.0f, 0.02f, pcbTex),
            ("Metal_Silver", new Color(0.78f, 0.80f, 0.84f, 1f), 0.85f, 0.72f, null),
            ("Heatsink_Dark", new Color(0.20f, 0.22f, 0.26f, 1f), 0.72f, 0.58f, null),
            ("Plastic_Black", new Color(0.11f, 0.12f, 0.14f, 1f), 0.05f, 0.35f, null),
            ("Plastic_White", new Color(0.86f, 0.87f, 0.89f, 1f), 0.05f, 0.40f, null),
            ("Accent_Cyan", new Color(0.08f, 0.68f, 0.92f, 1f), 0.25f, 0.75f, null),
            ("Copper_Gold", new Color(0.84f, 0.58f, 0.18f, 1f), 0.88f, 0.76f, null),
            ("Blue_USB", new Color(0.10f, 0.38f, 0.86f, 1f), 0.10f, 0.45f, null),
        };

        var result = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        foreach (var spec in specs)
        {
            string matPath = $"{MaterialsFolder}/{spec.name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", spec.color);
            mat.SetFloat("_Metallic", spec.metallic);
            mat.SetFloat("_Smoothness", spec.smoothness);
            mat.SetTexture("_BaseMap", spec.tex);
            if (spec.name == "PCB_Mat")
            {
                mat.SetFloat("_SpecularHighlights", 0f);
                mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
            EditorUtility.SetDirty(mat);
            result[spec.name] = mat;
        }

        return result;
    }

    private static GameObject CreateMotherboardPrefab(Dictionary<string, Material> materials)
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (modelAsset == null)
        {
            throw new FileNotFoundException("3D Motherboard model not found at " + ModelPath);
        }

        GameObject root = new GameObject("Motherboard");
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        BoxCollider boxCollider = root.AddComponent<BoxCollider>();
        boxCollider.center = new Vector3(0f, 0.015f, 0f);
        boxCollider.size = new Vector3(0.16f, 0.03f, 0.19f);

        GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
        modelInstance.name = "Model";
        modelInstance.transform.SetParent(root.transform, false);
        modelInstance.transform.localPosition = Vector3.zero;
        modelInstance.transform.localRotation = Quaternion.identity;
        modelInstance.transform.localScale = Vector3.one * 0.18f;

        foreach (MeshRenderer renderer in modelInstance.GetComponentsInChildren<MeshRenderer>(true))
        {
            Material[] shared = renderer.sharedMaterials;
            bool updated = false;
            for (int i = 0; i < shared.Length; i++)
            {
                Material current = shared[i];
                if (current != null)
                {
                    foreach (var kvp in materials)
                    {
                        if (current.name.StartsWith(kvp.Key, StringComparison.OrdinalIgnoreCase))
                        {
                            shared[i] = kvp.Value;
                            updated = true;
                            break;
                        }
                    }
                }
            }
            if (updated)
            {
                renderer.sharedMaterials = shared;
            }
        }

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return savedPrefab;
    }

    private static XRReferenceImageLibrary UpdateReferenceImageLibrary()
    {
        XRReferenceImageLibrary library = AssetDatabase.LoadAssetAtPath<XRReferenceImageLibrary>(LibraryPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<XRReferenceImageLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
        }

        Texture2D markerTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MarkerPath);
        if (markerTex == null)
        {
            throw new FileNotFoundException("Marker texture not found at " + MarkerPath);
        }

        int existingIndex = -1;
        for (int i = 0; i < library.count; i++)
        {
            if (string.Equals(library[i].name, MarkerImageName, StringComparison.OrdinalIgnoreCase))
            {
                existingIndex = i;
                break;
            }
        }

        if (existingIndex < 0)
        {
            library.Add();
            existingIndex = library.count - 1;
        }

        library.SetName(existingIndex, MarkerImageName);
        library.SetTexture(existingIndex, markerTex, true);
        library.SetSpecifySize(existingIndex, true);
        library.SetSize(existingIndex, new Vector2(0.20f, 0.20f));

        EditorUtility.SetDirty(library);
        return library;
    }

    private static void ConfigureSimulationEnvironment()
    {
        GameObject defaultEnv = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultSimEnvPath);
        if (defaultEnv == null)
        {
            Debug.LogWarning("[UasMotherboardBuilder] DefaultSimulationEnvironment.prefab not found; skipping custom simulation env.");
            return;
        }

        GameObject envRoot = (GameObject)PrefabUtility.InstantiatePrefab(defaultEnv);
        PrefabUtility.UnpackPrefabInstance(envRoot, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        envRoot.name = "MotherboardSimulationEnvironment";

        Texture2D markerTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MarkerPath);
        SimulatedTrackedImage[] existingMarkers = envRoot.GetComponentsInChildren<SimulatedTrackedImage>(true);
        foreach (SimulatedTrackedImage marker in existingMarkers)
        {
            UnityEngine.Object.DestroyImmediate(marker.gameObject);
        }

        GameObject simMarkerGo = new GameObject("SimulatedMarker_Motherboard");
        simMarkerGo.layer = 31;
        simMarkerGo.transform.SetParent(envRoot.transform, false);
        simMarkerGo.transform.localPosition = new Vector3(0f, 0.502f, 0.02f);
        simMarkerGo.transform.localRotation = Quaternion.Euler(0f, -45f, 0f);
        simMarkerGo.transform.localScale = Vector3.one;

        SimulatedTrackedImage simMarker = simMarkerGo.AddComponent<SimulatedTrackedImage>();
        SerializedObject simMarkerSo = new SerializedObject(simMarker);
        simMarkerSo.FindProperty("m_Image").objectReferenceValue = markerTex;
        simMarkerSo.FindProperty("m_ImagePhysicalSizeMeters").vector2Value = new Vector2(0.20f, 0.20f);
        simMarkerSo.ApplyModifiedPropertiesWithoutUndo();

        GameObject savedSimEnv = PrefabUtility.SaveAsPrefabAsset(envRoot, CustomSimEnvPath);
        UnityEngine.Object.DestroyImmediate(envRoot);

        UnityEngine.Object simPrefs = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(SimPrefsPath);
        if (simPrefs != null)
        {
            SerializedObject prefsSo = new SerializedObject(simPrefs);
            SerializedProperty envProp = prefsSo.FindProperty("m_EnvironmentPrefab");
            if (envProp != null)
            {
                envProp.objectReferenceValue = savedSimEnv;
                prefsSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(simPrefs);
            }
        }
    }

    private static void BuildUasMotherboardScene(XRReferenceImageLibrary library, GameObject motherboardPrefab)
    {
        Scene scene = EditorSceneManager.OpenScene(BaseScenePath, OpenSceneMode.Single);

        // Remove unused MobileARTemplate UI/Spawner objects while keeping AR Session, XR Origin, Directional Light, EventSystem
        string[] objectsToRemove = { "UI", "Object Spawner", "GoalManager", "Coaching UI" };
        foreach (string objName in objectsToRemove)
        {
            GameObject existing = GameObject.Find(objName);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing);
            }
        }

        GameObject xrOrigin = GameObject.Find("XR Origin (AR Rig)");
        if (xrOrigin == null)
        {
            throw new InvalidOperationException("XR Origin (AR Rig) not found in base scene.");
        }

        // Remove any old ARPlaneManager / ARRaycastManager or leave ARTrackedImageManager cleanly configured
        ARTrackedImageManager trackedImageManager = xrOrigin.GetComponent<ARTrackedImageManager>();
        if (trackedImageManager == null)
        {
            trackedImageManager = xrOrigin.AddComponent<ARTrackedImageManager>();
        }

        SerializedObject managerSo = new SerializedObject(trackedImageManager);
        managerSo.FindProperty("m_SerializedLibrary").objectReferenceValue = library;
        managerSo.FindProperty("m_MaxNumberOfMovingImages").intValue = 2;
        managerSo.FindProperty("m_TrackedImagePrefab").objectReferenceValue = null;
        managerSo.ApplyModifiedPropertiesWithoutUndo();

        MotherboardTrackingManager trackingManager = xrOrigin.GetComponent<MotherboardTrackingManager>();
        if (trackingManager == null)
        {
            trackingManager = xrOrigin.AddComponent<MotherboardTrackingManager>();
        }

        // Build ARUIController + AudioSource + ARObjectController
        GameObject oldController = GameObject.Find("ARUIController");
        if (oldController != null)
        {
            UnityEngine.Object.DestroyImmediate(oldController);
        }

        GameObject uiControllerGo = new GameObject("ARUIController");
        AudioSource audioSource = uiControllerGo.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 0f;
        audioSource.volume = 0.85f;
        audioSource.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioClipPath);

        ARObjectController objectController = uiControllerGo.AddComponent<ARObjectController>();

        // Build clean responsive Canvas with InfoPanel & ControlPanel
        GameObject oldCanvas = GameObject.Find("Canvas");
        if (oldCanvas != null)
        {
            UnityEngine.Object.DestroyImmediate(oldCanvas);
        }

        GameObject canvasGo = new GameObject("Canvas");
        canvasGo.layer = 5;
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 0;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        TMP_FontAsset defaultFont = TMP_Settings.defaultFontAsset;

        // Top InfoPanel
        GameObject infoPanel = CreatePanel(
            "InfoPanel",
            canvasGo.transform,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -40f),
            new Vector2(-80f, 340f),
            new Color(0.06f, 0.10f, 0.16f, 0.88f)
        );

        CreateTmpText(
            "TxtHeaderLabel",
            infoPanel.transform,
            defaultFont,
            "INFORMASI PERANGKAT KERAS",
            24f,
            FontStyles.Bold,
            new Color(0.35f, 0.84f, 0.98f, 1f),
            TextAlignmentOptions.Left,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(36f, -22f),
            new Vector2(-72f, 34f)
        );

        CreateTmpText(
            "TxtTitle",
            infoPanel.transform,
            defaultFont,
            "Nama: Motherboard",
            40f,
            FontStyles.Bold,
            Color.white,
            TextAlignmentOptions.Left,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(36f, -62f),
            new Vector2(-72f, 52f)
        );

        CreateTmpText(
            "TxtDescription",
            infoPanel.transform,
            defaultFont,
            "Papan sirkuit utama (mainboard) yang menghubungkan dan mengatur komunikasi antara CPU, RAM, kartu ekspansi (PCIe), penyimpanan, serta perangkat I/O komputer.",
            26f,
            FontStyles.Normal,
            new Color(0.86f, 0.91f, 0.96f, 1f),
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(36f, -124f),
            new Vector2(-72f, 130f)
        );

        // Tracking Status Badge + Text inside InfoPanel bottom
        GameObject statusRow = CreatePanel(
            "TrackingStatusBar",
            infoPanel.transform,
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(0f, 20f),
            new Vector2(-64f, 52f),
            new Color(0.11f, 0.17f, 0.25f, 0.95f)
        );

        GameObject badgeGo = new GameObject("TrackingStatusBadge");
        badgeGo.layer = 5;
        badgeGo.transform.SetParent(statusRow.transform, false);
        RectTransform badgeRect = badgeGo.AddComponent<RectTransform>();
        badgeRect.anchorMin = new Vector2(0f, 0.5f);
        badgeRect.anchorMax = new Vector2(0f, 0.5f);
        badgeRect.pivot = new Vector2(0f, 0.5f);
        badgeRect.anchoredPosition = new Vector2(16f, 0f);
        badgeRect.sizeDelta = new Vector2(22f, 22f);
        Image badgeImage = badgeGo.AddComponent<Image>();
        badgeImage.color = new Color(0.95f, 0.72f, 0.15f, 1f);

        TMP_Text trackingStatusText = CreateTmpText(
            "TxtTrackingStatus",
            statusRow.transform,
            defaultFont,
            "Status: Mencari Marker Motherboard...",
            24f,
            FontStyles.Bold,
            Color.white,
            TextAlignmentOptions.Left,
            new Vector2(0f, 0.5f),
            new Vector2(1f, 0.5f),
            new Vector2(52f, 0f),
            new Vector2(-72f, 40f)
        );

        // Bottom ControlPanel
        GameObject controlPanel = CreatePanel(
            "ControlPanel",
            canvasGo.transform,
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(0f, 44f),
            new Vector2(-80f, 270f),
            new Color(0.06f, 0.10f, 0.16f, 0.88f)
        );

        GameObject feedbackBanner = CreatePanel(
            "FeedbackBanner",
            controlPanel.transform,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -20f),
            new Vector2(-48f, 56f),
            new Color(0.10f, 0.16f, 0.24f, 0.88f)
        );
        Image feedbackHighlight = feedbackBanner.GetComponent<Image>();

        TMP_Text feedbackText = CreateTmpText(
            "TxtFeedback",
            feedbackBanner.transform,
            defaultFont,
            "Feedback: Gunakan tombol untuk memutar atau mengubah skala",
            23f,
            FontStyles.Bold,
            new Color(0.84f, 0.96f, 0.92f, 1f),
            TextAlignmentOptions.Center,
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            new Vector2(-24f, -8f)
        );

        // Button Row Container
        GameObject buttonRow = new GameObject("ButtonRow");
        buttonRow.layer = 5;
        buttonRow.transform.SetParent(controlPanel.transform, false);
        RectTransform rowRect = buttonRow.AddComponent<RectTransform>();
        rowRect.anchorMin = new Vector2(0f, 0f);
        rowRect.anchorMax = new Vector2(1f, 0f);
        rowRect.pivot = new Vector2(0.5f, 0f);
        rowRect.anchoredPosition = new Vector2(0f, 24f);
        rowRect.sizeDelta = new Vector2(-48f, 150f);

        HorizontalLayoutGroup hlg = buttonRow.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 18f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        Button btnRotateLeft = CreateControlButton(
            "BtnRotateLeft",
            "Rotate\nLeft",
            buttonRow.transform,
            defaultFont,
            new Color(0.14f, 0.45f, 0.78f, 1f)
        );
        Button btnRotateRight = CreateControlButton(
            "BtnRotateRight",
            "Rotate\nRight",
            buttonRow.transform,
            defaultFont,
            new Color(0.14f, 0.45f, 0.78f, 1f)
        );
        Button btnScaleUp = CreateControlButton(
            "BtnScaleUp",
            "Scale\nUp (+)",
            buttonRow.transform,
            defaultFont,
            new Color(0.12f, 0.58f, 0.44f, 1f)
        );
        Button btnScaleDown = CreateControlButton(
            "BtnScaleDown",
            "Scale\nDown (-)",
            buttonRow.transform,
            defaultFont,
            new Color(0.76f, 0.42f, 0.14f, 1f)
        );

        // Wire persistent OnClick events so they show in Inspector
        UnityEventTools.AddVoidPersistentListener(btnRotateLeft.onClick, objectController.RotateLeft);
        UnityEventTools.AddVoidPersistentListener(btnRotateRight.onClick, objectController.RotateRight);
        UnityEventTools.AddVoidPersistentListener(btnScaleUp.onClick, objectController.ScaleUp);
        UnityEventTools.AddVoidPersistentListener(btnScaleDown.onClick, objectController.ScaleDown);

        // Wire TrackingManager & ARObjectController
        trackingManager.Configure(trackedImageManager, motherboardPrefab, MarkerImageName, trackingStatusText, badgeImage);
        objectController.Configure(trackingManager, audioSource, feedbackText, feedbackHighlight);

        EditorUtility.SetDirty(trackedImageManager);
        EditorUtility.SetDirty(trackingManager);
        EditorUtility.SetDirty(objectController);
        EditorUtility.SetDirty(canvasGo);

        EditorSceneManager.SaveScene(scene, TargetScenePath);
    }

    private static GameObject CreatePanel(
        string name,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPos,
        Vector2 sizeDelta,
        Color color)
    {
        GameObject panel = new GameObject(name);
        panel.layer = 5;
        panel.transform.SetParent(parent, false);
        RectTransform rect = panel.AddComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = sizeDelta;
        Image img = panel.AddComponent<Image>();
        img.color = color;
        return panel;
    }

    private static TMP_Text CreateTmpText(
        string name,
        Transform parent,
        TMP_FontAsset font,
        string content,
        float fontSize,
        FontStyles style,
        Color color,
        TextAlignmentOptions alignment,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 anchoredPos,
        Vector2 sizeDelta)
    {
        GameObject go = new GameObject(name);
        go.layer = 5;
        go.transform.SetParent(parent, false);
        RectTransform rect = go.AddComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        if (Mathf.Approximately(anchorMin.y, anchorMax.y))
        {
            if (anchorMin.y == 1f)
            {
                rect.pivot = new Vector2(0f, 1f);
            }
            else if (anchorMin.y == 0.5f)
            {
                rect.pivot = new Vector2(0f, 0.5f);
            }
            else
            {
                rect.pivot = new Vector2(0.5f, anchorMin.y);
            }
        }
        else
        {
            rect.pivot = new Vector2(0.5f, 0.5f);
        }
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = sizeDelta;

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null)
        {
            tmp.font = font;
        }
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        return tmp;
    }

    private static Button CreateControlButton(
        string name,
        string label,
        Transform parent,
        TMP_FontAsset font,
        Color bgColor)
    {
        GameObject btnGo = new GameObject(name);
        btnGo.layer = 5;
        btnGo.transform.SetParent(parent, false);
        btnGo.AddComponent<RectTransform>();

        Image img = btnGo.AddComponent<Image>();
        img.color = bgColor;

        Button btn = btnGo.AddComponent<Button>();
        btn.targetGraphic = img;

        GameObject txtGo = new GameObject("Text (TMP)");
        txtGo.layer = 5;
        txtGo.transform.SetParent(btnGo.transform, false);
        RectTransform txtRect = txtGo.AddComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = new Vector2(8f, 8f);
        txtRect.offsetMax = new Vector2(-8f, -8f);

        TextMeshProUGUI tmp = txtGo.AddComponent<TextMeshProUGUI>();
        if (font != null)
        {
            tmp.font = font;
        }
        tmp.text = label;
        tmp.fontSize = 26f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.Normal;

        return btn;
    }

    private static void UpdateBuildSettings()
    {
        var scenes = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(TargetScenePath, true),
            new EditorBuildSettingsScene(BaseScenePath, false),
        };
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static void EnsureFolder(string assetPath)
    {
        if (AssetDatabase.IsValidFolder(assetPath))
            return;

        string parent = Path.GetDirectoryName(assetPath)?.Replace("\\", "/");
        string name = Path.GetFileName(assetPath);
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
        {
            EnsureFolder(parent);
        }
        AssetDatabase.CreateFolder(parent, name);
    }
}
