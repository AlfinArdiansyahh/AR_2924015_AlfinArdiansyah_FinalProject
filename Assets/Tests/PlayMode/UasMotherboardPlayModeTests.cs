using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.XR.ARSubsystems;

public class UasMotherboardPlayModeTests
{
    private static object GetPropertyValue(object target, string propName)
    {
        PropertyInfo prop = target.GetType().GetProperty(propName, BindingFlags.Public | BindingFlags.Instance);
        Assert.IsNotNull(prop, $"Property {propName} not found on {target.GetType().Name}");
        return prop.GetValue(target);
    }

    private static void InvokeMethod(object target, string methodName, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance);
        Assert.IsNotNull(method, $"Method {methodName} not found on {target.GetType().Name}");
        method.Invoke(target, args);
    }

    [UnityTest]
    public IEnumerator TrackingLifecycleAndButtonInteractions_WorkWithoutErrorsOrDuplication()
    {
        LogAssert.ignoreFailingMessages = false;

        SceneManager.LoadScene("UAS_Motherboard", LoadSceneMode.Single);
        yield return null;
        yield return null;

        Type trackerType = Type.GetType("MotherboardTrackingManager, Assembly-CSharp");
        Type controllerType = Type.GetType("ARObjectController, Assembly-CSharp");
        Assert.IsNotNull(trackerType, "MotherboardTrackingManager type resolved");
        Assert.IsNotNull(controllerType, "ARObjectController type resolved");

        Component tracker = UnityEngine.Object.FindFirstObjectByType(trackerType) as Component;
        Component controller = UnityEngine.Object.FindFirstObjectByType(controllerType) as Component;
        Assert.IsNotNull(tracker, "MotherboardTrackingManager exists in scene");
        Assert.IsNotNull(controller, "ARObjectController exists in scene");

        Button btnLeft = GameObject.Find("BtnRotateLeft")?.GetComponent<Button>();
        Button btnRight = GameObject.Find("BtnRotateRight")?.GetComponent<Button>();
        Button btnScaleUp = GameObject.Find("BtnScaleUp")?.GetComponent<Button>();
        Button btnScaleDown = GameObject.Find("BtnScaleDown")?.GetComponent<Button>();
        TMP_Text statusText = GameObject.Find("TxtTrackingStatus")?.GetComponent<TMP_Text>();
        TMP_Text feedbackText = GameObject.Find("TxtFeedback")?.GetComponent<TMP_Text>();
        AudioSource audioSource = controller.GetComponent<AudioSource>();

        Assert.IsNotNull(btnLeft);
        Assert.IsNotNull(btnRight);
        Assert.IsNotNull(btnScaleUp);
        Assert.IsNotNull(btnScaleDown);
        Assert.IsNotNull(statusText);
        Assert.IsNotNull(feedbackText);
        Assert.IsNotNull(audioSource);
        Assert.IsNotNull(audioSource.clip);

        // Wait briefly in case XR Simulation discovers SimulatedMarker_Motherboard automatically;
        // if not active yet in headless batchmode, drive HandleTrackedImageState directly.
        yield return new WaitForSeconds(0.5f);

        GameObject testAnchor = new GameObject("_PlayModeMarkerAnchor");
        testAnchor.transform.position = new Vector3(0f, 0.5f, 0.5f);

        if (!(bool)GetPropertyValue(tracker, "IsTracking"))
        {
            InvokeMethod(tracker, "HandleTrackedImageState", "Marker_Motherboard", TrackingState.Tracking, testAnchor.transform);
            yield return null;
        }

        // 1. Verify Marker Found
        Assert.IsTrue((bool)GetPropertyValue(tracker, "IsTracking"), "Marker Found -> IsTracking should be true");
        Assert.AreEqual(1, (int)GetPropertyValue(tracker, "SpawnCount"), "Marker Found -> SpawnCount should be 1");
        Transform target = GetPropertyValue(tracker, "CurrentTarget") as Transform;
        Assert.IsNotNull(target, "CurrentTarget should be non-null when tracked");
        Assert.IsTrue(target.gameObject.activeSelf, "Motherboard GameObject should be active");

        // 2. Verify Rotate Right & Rotate Left via real Button.onClick.Invoke()
        float initialYaw = target.localEulerAngles.y;
        btnRight.onClick.Invoke();
        yield return null;
        float yawAfterRight = target.localEulerAngles.y;
        Assert.AreEqual(15f, Mathf.DeltaAngle(initialYaw, yawAfterRight), 0.1f, "BtnRotateRight should rotate +15 deg");
        Assert.IsTrue(feedbackText.text.Contains("Rotate Right"), "Visual feedback text should show Rotate Right");

        btnLeft.onClick.Invoke();
        yield return null;
        float yawAfterLeft = target.localEulerAngles.y;
        Assert.AreEqual(-15f, Mathf.DeltaAngle(yawAfterRight, yawAfterLeft), 0.1f, "BtnRotateLeft should rotate -15 deg");
        Assert.IsTrue(feedbackText.text.Contains("Rotate Left"), "Visual feedback text should show Rotate Left");

        // 3. Verify Scale Up & Scale Down + Clamping via real Button.onClick.Invoke()
        btnScaleUp.onClick.Invoke();
        yield return null;
        Assert.AreEqual(1.15f, target.localScale.x, 0.01f, "BtnScaleUp should scale up to 1.15x");

        for (int i = 0; i < 20; i++)
        {
            btnScaleDown.onClick.Invoke();
        }
        yield return null;
        Assert.AreEqual(0.40f, target.localScale.x, 0.01f, "BtnScaleDown should clamp at minScale 0.40x");

        for (int i = 0; i < 25; i++)
        {
            btnScaleUp.onClick.Invoke();
        }
        yield return null;
        Assert.AreEqual(2.50f, target.localScale.x, 0.01f, "BtnScaleUp should clamp at maxScale 2.50x");

        // Wait for visual highlight coroutine to settle
        yield return new WaitForSeconds(0.3f);

        // 4. Verify Tracking Lost -> Inactive
        InvokeMethod(tracker, "HandleTrackedImageState", "Marker_Motherboard", TrackingState.Limited, target.parent);
        yield return null;
        Assert.IsFalse((bool)GetPropertyValue(tracker, "IsTracking"), "Marker Lost -> IsTracking should be false");
        Assert.IsNull(GetPropertyValue(tracker, "CurrentTarget"), "Marker Lost -> CurrentTarget should be null");
        GameObject spawned = GetPropertyValue(tracker, "SpawnedInstance") as GameObject;
        Assert.IsNotNull(spawned);
        Assert.IsFalse(spawned.activeSelf, "Marker Lost -> Motherboard should be inactive");
        Assert.IsTrue(statusText.text.Contains("LOST"), "Status UI should display LOST");

        // 5. Verify Tracking Recover -> Active with ZERO duplication
        InvokeMethod(tracker, "HandleTrackedImageState", "Marker_Motherboard", TrackingState.Tracking, spawned.transform.parent);
        yield return null;
        Assert.IsTrue((bool)GetPropertyValue(tracker, "IsTracking"), "Marker Recover -> IsTracking should be true");
        Assert.IsTrue(spawned.activeSelf, "Marker Recover -> Motherboard should reactivate");
        Assert.AreEqual(1, (int)GetPropertyValue(tracker, "SpawnCount"), "Marker Recover -> SpawnCount must remain 1 (no duplication)");
        Assert.IsTrue(statusText.text.Contains("RECOVER"), "Status UI should display RECOVER");

        UnityEngine.Object.Destroy(testAnchor);
    }
}
