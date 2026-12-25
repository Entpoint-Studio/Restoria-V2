using UnityEngine;
using DG.Tweening;

public class PedestalAnimator : MonoBehaviour
{
    [Header("Animation Settings")]
    [SerializeField] private float slideDownDistance = 2f;
    [SerializeField] private float defaultDuration = 0.5f;

    private Vector3 originalPosition;
    private bool isInitialized = false;

    private void InitializeIfNeeded()
    {
        if (!isInitialized)
        {
            originalPosition = transform.localPosition;
            isInitialized = true;
        }
    }

    private void Awake()
    {
        InitializeIfNeeded();
    }

    private void OnDestroy()
    {
        transform.DOKill();
    }

    public void AnimatePedestal(bool show, float duration = -1f)
    {
        InitializeIfNeeded();
        float animDuration = duration > 0 ? duration : defaultDuration;

        transform.DOKill();

        if (show) gameObject.SetActive(true);

        Vector3 targetPos = show
            ? originalPosition
            : originalPosition + (Vector3.down * slideDownDistance);

        transform.DOLocalMove(targetPos, animDuration)
            .SetEase(show ? Ease.OutBack : Ease.InBack)
            .OnComplete(() =>
            {
                if (!show) gameObject.SetActive(false);
            });
    }
}