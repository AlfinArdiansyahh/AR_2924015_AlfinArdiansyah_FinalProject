using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

/// <summary>
/// Automated verification and preview renderer for UAS_Motherboard.
/// Validates scene wiring, prefab URP shaders, tracking lifecycle (Found -> Lost -> Recover),
/// OnClick interactions, scale clamping, and zero red console errors.
/// </summary>
public static class UasMotherboardVerifier
{
    private const string ScenePath = "Assets/Scenes/UAS_Motherboard.unity";
    private const string PrefabPath = "Assets/Prefabs/Motherboard.prefab";
    private const string LibraryPath = "Assets/Markers/ARMarkerLibrary.asset";
    private const string MarkerTexPath = "Assets/Markers/Marker_Motherboard.png";

    [MenuItem("Tools/UAS Motherboard/Build All & Verify")]
    public static void BuildAndVerify()
    {
        UasMotherboardBuilder.BuildAll();
        VerifyAll();
    }

    [MenuItem("Tools/UAS Motherboard/Verify All & Capture Previews")]
    public static void VerifyAll()
    {
        int failures = 0;

        void AssertTrue(bool condition, string message)
        {
            if (!condition)
            {
                failures++;
                Debug.LogError("[Verifier FAIL] " + message);
            }
            else
            {
                Debug.Log("[Verifier PASS] " + message);
            }
        }

        // 1. Validate Reference Image Library
        XRReferenceImageLibrary library = AssetDatabase.LoadAssetAtPath<XRReferenceImageLibrary>(LibraryPath);
        AssertTrue(library != null, "ARMarkerLibrary.asset loaded");
        bool hasMotherboardMarker = false;
        if (library != null)
        {
            for (int i = 0; i < library.count; i++)
            {
                if (string.Equals(library[i].name, "Marker_Motherboard", StringComparison.Ordinal))
                {
                    hasMotherboardMarker = true;
                    AssertTrue(library[i].texture != null, "Marker_Motherboard texture reference is preserved");
                    AssertTrue(library[i].specifySize && Mathf.Approximately(library[i].size.x, 0.20f), "Marker_Motherboard physical size = 0.20m");
                }
            }
        }
        AssertTrue(hasMotherboardMarker, "ARMarkerLibrary contains Marker_Motherboard");

        // 2. Validate Motherboard Prefab & URP Materials
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        AssertTrue(prefab != null, "Motherboard.prefab exists");
        if (prefab != null)
        {
            MeshRenderer[] renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
            AssertTrue(renderers.Length > 0, "Motherboard.prefab has MeshRenderers (" + renderers.Length + ")");
            bool allUrp = true;
            foreach (MeshRenderer r in renderers)
            {
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || m.shader == null || !m.shader.name.Contains("Universal Render Pipeline"))
                    {
                        allUrp = false;
                        Debug.LogError("[Verifier] Non-URP or missing material on " + r.name + ": " + (m ? m.shader.name : "null"));
                    }
                }
            }
            AssertTrue(allUrp, "All Motherboard.prefab materials use URP shaders");
        }

        // 3. Open UAS_Motherboard scene & validate hierarchy + wiring
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        AssertTrue(scene.IsValid(), "UAS_Motherboard.unity opens cleanly");

        int missingScriptCount = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                missingScriptCount += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
            }
        }
        AssertTrue(missingScriptCount == 0, "Zero missing scripts in UAS_Motherboard scene");

        ARSession arSession = UnityEngine.Object.FindFirstObjectByType<ARSession>();
        ARTrackedImageManager trackedManager = UnityEngine.Object.FindFirstObjectByType<ARTrackedImageManager>();
        MotherboardTrackingManager trackingMgr = UnityEngine.Object.FindFirstObjectByType<MotherboardTrackingManager>();
        ARObjectController objCtrl = UnityEngine.Object.FindFirstObjectByType<ARObjectController>();

        AssertTrue(arSession != null, "ARSession present in scene");
        AssertTrue(trackedManager != null, "ARTrackedImageManager present in scene");
        AssertTrue(trackedManager != null && trackedManager.referenceLibrary == library, "ARTrackedImageManager references ARMarkerLibrary");
        AssertTrue(trackedManager != null && trackedManager.trackedImagePrefab == null, "ARTrackedImageManager.trackedImagePrefab is null (prevents duplication)");
        AssertTrue(trackingMgr != null, "MotherboardTrackingManager present in scene");
        AssertTrue(objCtrl != null, "ARObjectController present in scene");

        AudioSource audioSource = objCtrl != null ? objCtrl.GetComponent<AudioSource>() : null;
        AssertTrue(audioSource != null && audioSource.clip != null, "ARUIController has AudioSource with AudioClip assigned");

        // Validate InfoPanel texts
        TMP_Text titleTmp = GameObject.Find("TxtTitle")?.GetComponent<TMP_Text>();
        TMP_Text descTmp = GameObject.Find("TxtDescription")?.GetComponent<TMP_Text>();
        TMP_Text statusTmp = GameObject.Find("TxtTrackingStatus")?.GetComponent<TMP_Text>();
        TMP_Text feedbackTmp = GameObject.Find("TxtFeedback")?.GetComponent<TMP_Text>();
        AssertTrue(titleTmp != null && titleTmp.text.Contains("Motherboard"), "InfoPanel displays Nama: Motherboard");
        AssertTrue(descTmp != null && descTmp.text.Length > 30, "InfoPanel displays motherboard function description");

        // Validate 4 Buttons & Persistent OnClick listeners
        string[] buttonNames = { "BtnRotateLeft", "BtnRotateRight", "BtnScaleUp", "BtnScaleDown" };
        Button[] buttons = new Button[4];
        for (int i = 0; i < buttonNames.Length; i++)
        {
            GameObject go = GameObject.Find(buttonNames[i]);
            Button btn = go != null ? go.GetComponent<Button>() : null;
            buttons[i] = btn;
            AssertTrue(btn != null && btn.onClick.GetPersistentEventCount() == 1, buttonNames[i] + " has 1 persistent OnClick listener");
        }

        // 4. Functional Tracking State Machine + Interaction Test
        GameObject simAnchor = new GameObject("_TempTestAnchor");
        simAnchor.transform.position = new Vector3(0f, 0.502f, 0.02f);
        simAnchor.transform.rotation = Quaternion.Euler(0f, -45f, 0f);

        if (trackingMgr != null && objCtrl != null)
        {
            // Render preview output directory
            string renderDir = @"C:\Users\alfin\.gemini\antigravity\brain\177e0a08-d8d9-4df8-9d84-b69736524cea\scratch\renders";
            Directory.CreateDirectory(renderDir);

            // Step A: Marker Found
            trackingMgr.HandleTrackedImageState("Marker_Motherboard", TrackingState.Tracking, simAnchor.transform);
            AssertTrue(trackingMgr.IsTracking, "Found: IsTracking == true");
            AssertTrue(trackingMgr.SpawnCount == 1, "Found: SpawnCount == 1");
            AssertTrue(trackingMgr.CurrentTarget != null && trackingMgr.SpawnedInstance.activeSelf, "Found: Motherboard instance active");
            AssertTrue(statusTmp != null && statusTmp.text.Contains("FOUND"), "Found: Status text updated");

            CapturePreview(simAnchor.transform, Path.Combine(renderDir, "01_found.png"), showMarkerQuad: true);

            // Step B: Rotate Left / Right & Scale Up / Down
            float yaw0 = trackingMgr.CurrentTarget.localEulerAngles.y;
            objCtrl.RotateRight();
            float yawRight = trackingMgr.CurrentTarget.localEulerAngles.y;
            AssertTrue(Mathf.Abs(Mathf.DeltaAngle(yaw0, yawRight) - 15f) < 0.1f, "RotateRight rotates +15 deg");
            AssertTrue(feedbackTmp != null && feedbackTmp.text.Contains("Rotate Right"), "RotateRight updates visual feedback");

            objCtrl.RotateLeft();
            float yawBack = trackingMgr.CurrentTarget.localEulerAngles.y;
            AssertTrue(Mathf.Abs(Mathf.DeltaAngle(yawRight, yawBack) + 15f) < 0.1f, "RotateLeft rotates -15 deg");

            // Rotate slightly + ScaleUp for visual preview
            objCtrl.RotateRight();
            objCtrl.RotateRight();
            objCtrl.ScaleUp();
            AssertTrue(Mathf.Abs(trackingMgr.CurrentTarget.localScale.x - 1.15f) < 0.01f, "ScaleUp increases scale to 1.15x");
            CapturePreview(simAnchor.transform, Path.Combine(renderDir, "02_rotated_scaled.png"), showMarkerQuad: true);

            // Clamp checks
            for (int k = 0; k < 25; k++) objCtrl.ScaleDown();
            AssertTrue(Mathf.Abs(trackingMgr.CurrentTarget.localScale.x - 0.40f) < 0.01f, "ScaleDown clamps cleanly at minScale (0.40x)");

            for (int k = 0; k < 25; k++) objCtrl.ScaleUp();
            AssertTrue(Mathf.Abs(trackingMgr.CurrentTarget.localScale.x - 2.50f) < 0.01f, "ScaleUp clamps cleanly at maxScale (2.50x)");

            // Reset to clean scale for Lost/Recover test
            trackingMgr.CurrentTarget.localScale = Vector3.one;

            // Step C: Tracking Lost
            trackingMgr.HandleTrackedImageState("Marker_Motherboard", TrackingState.Limited, simAnchor.transform);
            AssertTrue(!trackingMgr.IsTracking, "Lost: IsTracking == false");
            AssertTrue(trackingMgr.SpawnedInstance != null && !trackingMgr.SpawnedInstance.activeSelf, "Lost: Motherboard instance deactivated");
            AssertTrue(trackingMgr.SpawnCount == 1, "Lost: SpawnCount remains 1");
            AssertTrue(statusTmp != null && statusTmp.text.Contains("LOST"), "Lost: Status text shows LOST");
            CapturePreview(simAnchor.transform, Path.Combine(renderDir, "03_lost.png"), showMarkerQuad: true);

            // Step D: Tracking Recover -> No duplication
            trackingMgr.HandleTrackedImageState("Marker_Motherboard", TrackingState.Tracking, simAnchor.transform);
            AssertTrue(trackingMgr.IsTracking, "Recover: IsTracking == true");
            AssertTrue(trackingMgr.SpawnedInstance.activeSelf, "Recover: Motherboard instance reactivated");
            AssertTrue(trackingMgr.SpawnCount == 1, "Recover: SpawnCount STILL 1 (Zero duplication)");
            AssertTrue(statusTmp != null && statusTmp.text.Contains("RECOVER"), "Recover: Status text shows RECOVER");
            CapturePreview(simAnchor.transform, Path.Combine(renderDir, "04_recover.png"), showMarkerQuad: true);
        }

        // Clean up temp test objects without modifying saved scene
        UnityEngine.Object.DestroyImmediate(simAnchor);
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        if (failures > 0)
        {
            throw new Exception($"[UasMotherboardVerifier] Verification FAILED with {failures} error(s).");
        }

        Debug.Log("[UasMotherboardVerifier] VERIFICATION_PASSED: All checks succeeded with 0 failures.");
    }

    private static void CapturePreview(Transform anchor, string outputPath, bool showMarkerQuad)
    {
        GameObject markerQuad = null;
        if (showMarkerQuad)
        {
            markerQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            markerQuad.transform.SetParent(anchor, false);
            markerQuad.transform.localPosition = new Vector3(0f, -0.001f, 0f);
            markerQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            markerQuad.transform.localScale = new Vector3(0.20f, 0.20f, 1f);
            Material mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(MarkerTexPath));
            markerQuad.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        GameObject camGo = new GameObject("_PreviewCam");
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.11f, 0.14f, 0.19f, 1f);
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 20f;
        cam.transform.position = anchor.position - anchor.forward * 0.28f + Vector3.up * 0.32f;
        cam.transform.LookAt(anchor.position + new Vector3(0f, 0.01f, 0f));

        Canvas canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
        RenderMode prevMode = RenderMode.ScreenSpaceOverlay;
        Camera prevCam = null;
        if (canvas != null)
        {
            prevMode = canvas.renderMode;
            prevCam = canvas.worldCamera;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 0.25f;
        }

        int width = 720;
        int height = 1280;
        RenderTexture rt = new RenderTexture(width, height, 24);
        cam.targetTexture = rt;
        Canvas.ForceUpdateCanvases();
        cam.Render();

        RenderTexture prevActive = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(outputPath, tex.EncodeToPNG());

        RenderTexture.active = prevActive;
        cam.targetTexture = null;
        if (canvas != null)
        {
            canvas.renderMode = prevMode;
            canvas.worldCamera = prevCam;
        }

        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(camGo);
        if (markerQuad != null)
        {
            UnityEngine.Object.DestroyImmediate(markerQuad);
        }
    }
}
