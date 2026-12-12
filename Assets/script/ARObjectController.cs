using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controls rotation and uniform clamped scaling of the active AR Motherboard object,
/// accompanied by non-overlapping audio and visual feedback.
/// </summary>
public class ARObjectController : MonoBehaviour
{
    [Header("Target References")]
    [SerializeField]
    private MotherboardTrackingManager trackingManager;

    [SerializeField]
    private Transform targetObject;

    [Header("Transform Settings")]
    [SerializeField]
    private float rotateStep = 15f;

    [SerializeField]
    private float scaleStep = 0.15f;

    [SerializeField]
    private float minScale = 0.4f;

    [SerializeField]
    private float maxScale = 2.5f;

    [Header("Audio & Visual Feedback")]
    [SerializeField]
    private AudioSource audioSource;

    [SerializeField]
    private TMP_Text feedbackText;

    [SerializeField]
    private Image feedbackHighlight;

    [SerializeField]
    private Color idleHighlightColor = new Color(0.10f, 0.16f, 0.24f, 0.88f);

    [SerializeField]
    private Color activeHighlightColor = new Color(0.12f, 0.62f, 0.48f, 0.96f);

    private Coroutine m_VisualFeedbackRoutine;

    /// <summary>
    /// Rotates the active Motherboard to the left around its local Y axis.
    /// </summary>
    public void RotateLeft()
    {
        Rotate(-rotateStep, "Rotate Left");
    }

    /// <summary>
    /// Rotates the active Motherboard to the right around its local Y axis.
    /// </summary>
    public void RotateRight()
    {
        Rotate(rotateStep, "Rotate Right");
    }

    /// <summary>
    /// Scales the active Motherboard up uniformly within [minScale, maxScale].
    /// </summary>
    public void ScaleUp()
    {
        ScaleBy(scaleStep, "Scale Up");
    }

    /// <summary>
    /// Scales the active Motherboard down uniformly within [minScale, maxScale].
    /// </summary>
    public void ScaleDown()
    {
        ScaleBy(-scaleStep, "Scale Down");
    }

    private void Rotate(float degrees, string actionLabel)
    {
        Transform target = GetTarget();
        if (target == null)
            return;

        target.Rotate(0f, degrees, 0f, Space.Self);
        PlayFeedback($"{actionLabel} ({degrees:+0;-0;0} deg)");
    }

    private void ScaleBy(float delta, string actionLabel)
    {
        Transform target = GetTarget();
        if (target == null)
            return;

        float current = target.localScale.x;
        float clamped = Mathf.Clamp(current + delta, minScale, maxScale);
        target.localScale = Vector3.one * clamped;
        PlayFeedback($"{actionLabel} ({clamped:F2}x)");
    }

    private Transform GetTarget()
    {
        if (trackingManager != null && trackingManager.CurrentTarget != null)
        {
            return trackingManager.CurrentTarget;
        }

        if (targetObject != null && targetObject.gameObject.activeInHierarchy)
        {
            return targetObject;
        }

        Debug.LogWarning("[ARObjectController] Target AR Motherboard belum aktif. Scan marker terlebih dahulu.");
        UpdateFeedbackText("Scan Marker Motherboard terlebih dahulu");
        return null;
    }

    private void PlayFeedback(string actionMessage)
    {
        if (audioSource != null)
        {
            audioSource.Stop();
            audioSource.Play();
        }

        UpdateFeedbackText($"Feedback: {actionMessage}");

        if (feedbackHighlight != null && gameObject.activeInHierarchy)
        {
            if (Application.isPlaying)
            {
                if (m_VisualFeedbackRoutine != null)
                {
                    StopCoroutine(m_VisualFeedbackRoutine);
                }
                m_VisualFeedbackRoutine = StartCoroutine(FlashHighlight());
            }
            else
            {
                feedbackHighlight.color = activeHighlightColor;
            }
        }
    }

    private void UpdateFeedbackText(string text)
    {
        if (feedbackText != null)
        {
            feedbackText.text = text;
        }
    }

    private IEnumerator FlashHighlight()
    {
        feedbackHighlight.color = activeHighlightColor;
        yield return new WaitForSeconds(0.25f);
        feedbackHighlight.color = idleHighlightColor;
        m_VisualFeedbackRoutine = null;
    }

    /// <summary>
    /// Configures controller references programmatically (used by scene builder and automated tests).
    /// </summary>
    public void Configure(
        MotherboardTrackingManager manager,
        AudioSource source,
        TMP_Text feedbackLabel = null,
        Image highlight = null,
        Transform fallbackTarget = null)
    {
        trackingManager = manager;
        audioSource = source;
        feedbackText = feedbackLabel;
        feedbackHighlight = highlight;
        targetObject = fallbackTarget;
    }
}
