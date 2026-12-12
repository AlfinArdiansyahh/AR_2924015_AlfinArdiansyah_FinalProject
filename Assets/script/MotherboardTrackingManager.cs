using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

/// <summary>
/// Manages single-instance spawning, visibility, and recovery of the Motherboard AR prefab
/// based on ARTrackedImageManager tracking events (Found -> Lost -> Recover without duplication).
/// </summary>
public class MotherboardTrackingManager : MonoBehaviour
{
    [Header("AR Tracking References")]
    [SerializeField]
    private ARTrackedImageManager trackedImageManager;

    [SerializeField]
    private GameObject motherboardPrefab;

    [SerializeField]
    private string targetImageName = "Marker_Motherboard";

    [Header("Tracking UI Feedback (Optional)")]
    [SerializeField]
    private TMP_Text trackingStatusText;

    [SerializeField]
    private Image trackingStatusBadge;

    [SerializeField]
    private Color searchingColor = new Color(0.95f, 0.72f, 0.15f, 1f);

    [SerializeField]
    private Color trackedColor = new Color(0.18f, 0.80f, 0.44f, 1f);

    [SerializeField]
    private Color lostColor = new Color(0.91f, 0.30f, 0.24f, 1f);

    private GameObject m_MotherboardInstance;
    private bool m_WasLost;
    private Vector3 m_SavedLocalScale = Vector3.one;
    private Quaternion m_SavedLocalRotation = Quaternion.identity;

    /// <summary>
    /// Active Motherboard Transform when marker is currently tracked; null when hidden or not yet found.
    /// </summary>
    public Transform CurrentTarget =>
        (m_MotherboardInstance != null && m_MotherboardInstance.activeSelf)
            ? m_MotherboardInstance.transform
            : null;

    /// <summary>
    /// True while the target Motherboard marker is actively tracked and visible.
    /// </summary>
    public bool IsTracking => CurrentTarget != null;

    /// <summary>
    /// Total number of Motherboard prefab instantiations (remains 1 after Recover to verify no duplication).
    /// </summary>
    public int SpawnCount { get; private set; }

    /// <summary>
    /// Reference to the spawned Motherboard instance regardless of active state.
    /// </summary>
    public GameObject SpawnedInstance => m_MotherboardInstance;

    private void Awake()
    {
        if (trackedImageManager == null)
        {
            trackedImageManager = GetComponent<ARTrackedImageManager>();
        }
    }

    private void OnEnable()
    {
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.AddListener(OnTrackablesChanged);
        }

        UpdateStatusUI("Status: Mencari Marker Motherboard...", searchingColor);
    }

    private void OnDisable()
    {
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.RemoveListener(OnTrackablesChanged);
        }
    }

    private void Start()
    {
        if (trackedImageManager != null)
        {
            foreach (ARTrackedImage trackedImage in trackedImageManager.trackables)
            {
                ProcessTrackedImage(trackedImage);
            }
        }
    }

    private void OnTrackablesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> eventArgs)
    {
        foreach (ARTrackedImage addedImage in eventArgs.added)
        {
            ProcessTrackedImage(addedImage);
        }

        foreach (ARTrackedImage updatedImage in eventArgs.updated)
        {
            ProcessTrackedImage(updatedImage);
        }

        foreach (var removedPair in eventArgs.removed)
        {
            ARTrackedImage removedImage = removedPair.Value;
            if (removedImage != null && IsTargetMarker(removedImage.referenceImage.name))
            {
                HandleMarkerLostOrRemoved(detachFromParent: true);
            }
        }
    }

    private void ProcessTrackedImage(ARTrackedImage trackedImage)
    {
        if (trackedImage == null)
            return;

        if (!IsTargetMarker(trackedImage.referenceImage.name))
            return;

        HandleTrackedImageState(trackedImage.referenceImage.name, trackedImage.trackingState, trackedImage.transform);
    }

    /// <summary>
    /// Applies Found / Lost / Recover state transitions for the Motherboard prefab.
    /// Ensures at most one instance is spawned and reused without duplication on recovery.
    /// </summary>
    public void HandleTrackedImageState(string imageName, TrackingState trackingState, Transform anchorTransform)
    {
        if (!IsTargetMarker(imageName))
            return;

        if (trackingState == TrackingState.Tracking)
        {
            EnsureSingleInstance(anchorTransform);

            if (m_MotherboardInstance == null)
                return;

            bool wasInactive = !m_MotherboardInstance.activeSelf;
            if (wasInactive)
            {
                m_MotherboardInstance.SetActive(true);
            }

            if (m_WasLost)
            {
                m_WasLost = false;
                UpdateStatusUI("Status: RECOVER (Tracked - 1 Objek)", trackedColor);
            }
            else if (wasInactive || SpawnCount == 1)
            {
                UpdateStatusUI("Status: FOUND / TRACKED", trackedColor);
            }
        }
        else
        {
            HandleMarkerLostOrRemoved(detachFromParent: false);
        }
    }

    private void EnsureSingleInstance(Transform anchorTransform)
    {
        if (motherboardPrefab == null)
        {
            Debug.LogWarning("[MotherboardTrackingManager] Motherboard Prefab belum diisi pada Inspector.");
            return;
        }

        if (m_MotherboardInstance == null)
        {
            m_MotherboardInstance = Instantiate(motherboardPrefab, anchorTransform);
            m_MotherboardInstance.name = motherboardPrefab.name;
            m_SavedLocalRotation = m_MotherboardInstance.transform.localRotation;
            m_SavedLocalScale = m_MotherboardInstance.transform.localScale;
            SpawnCount++;
            m_MotherboardInstance.SetActive(false);
        }
        else if (anchorTransform != null && m_MotherboardInstance.transform.parent != anchorTransform)
        {
            // Re-attach the existing single instance rather than spawning a duplicate
            m_MotherboardInstance.transform.SetParent(anchorTransform, false);
            m_MotherboardInstance.transform.localPosition = Vector3.zero;
            m_MotherboardInstance.transform.localRotation = m_SavedLocalRotation;
            m_MotherboardInstance.transform.localScale = m_SavedLocalScale;
        }
    }

    private void HandleMarkerLostOrRemoved(bool detachFromParent)
    {
        if (m_MotherboardInstance == null)
            return;

        m_SavedLocalRotation = m_MotherboardInstance.transform.localRotation;
        m_SavedLocalScale = m_MotherboardInstance.transform.localScale;

        if (detachFromParent)
        {
            m_MotherboardInstance.transform.SetParent(transform, false);
        }

        if (m_MotherboardInstance.activeSelf)
        {
            m_MotherboardInstance.SetActive(false);
            m_WasLost = true;
            UpdateStatusUI("Status: LOST (Objek Nonaktif)", lostColor);
        }
    }

    private bool IsTargetMarker(string referenceName)
    {
        if (string.IsNullOrEmpty(targetImageName))
            return true;

        return string.Equals(referenceName, targetImageName, StringComparison.OrdinalIgnoreCase);
    }

    private void UpdateStatusUI(string message, Color badgeColor)
    {
        if (trackingStatusText != null)
        {
            trackingStatusText.text = message;
        }

        if (trackingStatusBadge != null)
        {
            trackingStatusBadge.color = badgeColor;
        }
    }

    /// <summary>
    /// Configures references programmatically (used by scene builder and automated tests).
    /// </summary>
    public void Configure(
        ARTrackedImageManager manager,
        GameObject prefab,
        string imageName,
        TMP_Text statusText = null,
        Image statusBadge = null)
    {
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.RemoveListener(OnTrackablesChanged);
        }

        trackedImageManager = manager;
        motherboardPrefab = prefab;
        targetImageName = imageName;
        trackingStatusText = statusText;
        trackingStatusBadge = statusBadge;

        if (isActiveAndEnabled && trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.AddListener(OnTrackablesChanged);
        }
    }
}
