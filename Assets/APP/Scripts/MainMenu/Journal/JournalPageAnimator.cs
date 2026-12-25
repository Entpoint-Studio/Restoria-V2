using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using TMPro;
using UnityEngine.Localization;
using System;
using System.Collections.Generic;

public enum RevealStyle 
{ 
    FadeAndPop, 
    Typewriter,
    Scribble,
    HandwritingInk
}

[System.Serializable]
public class PageElement
{
    public CanvasGroup canvasGroup;
    public RevealStyle revealStyle = RevealStyle.FadeAndPop;
    public TMP_Text textComponent;
    
    [Tooltip("Set Image Type to Filled")]
    public Image imageComponent;
}

public class JournalPageAnimator : MonoBehaviour
{
    [Header("Animation Sequence")]
    [SerializeField] private float initialDelay = 0.25f;
    [SerializeField] private PageElement[] sequenceElements;
    [SerializeField] private float delayBetweenElements = 0.3f;
    [SerializeField] private float fadeDuration = 0.3f;
    [SerializeField] private bool ignoreTimeScale = true;

    [Header("Handwriting Settings")]
    [SerializeField] private float charactersPerSecond = 65f;
    [Tooltip("Caps long paragraphs so handwriting stays snappy even on existing prefabs.")]
    [SerializeField] private float maxWritingDuration = 2.2f;
    [SerializeField] private float characterFadeDuration = 0.1f;
    [SerializeField] private Vector2 penStrokeOffset = new Vector2(-3f, 2f);

    [Header("Localization")]
    [SerializeField] private TMP_Text[] uiNoteTexts;

    private LocalizedString[] currentLocalizedTexts;
    private LocalizedString.ChangeHandler[] textUpdateActions;
    private Sequence activeSequence;
    private bool isAnimating;
    private Action pendingOnComplete;

    public bool IsAnimating => isAnimating;

    private void OnDestroy()
    {
        KillActiveSequence();
        UnsubscribeLocalization();
    }

    private void KillActiveSequence()
    {
        isAnimating = false;
        pendingOnComplete = null;

        if (activeSequence != null)
        {
            activeSequence.Kill();
            activeSequence = null;
        }
        DOTween.Kill(this);
    }

    private void UnsubscribeLocalization()
    {
        if (currentLocalizedTexts == null || textUpdateActions == null) return;

        for (int i = 0; i < currentLocalizedTexts.Length; i++)
        {
            if (i < textUpdateActions.Length && currentLocalizedTexts[i] != null && textUpdateActions[i] != null)
            {
                currentLocalizedTexts[i].StringChanged -= textUpdateActions[i];
            }
        }
    }

    public void PrepareForReveal()
    {
        // Prevent accidental reset if JournalController calls PrepareForReveal AFTER PlayRevealAnimation!
        if (isAnimating) return;

        ResetElementsInternal();
    }

    private void ResetElementsInternal()
    {
        if (sequenceElements == null) return;

        foreach (var element in sequenceElements)
        {
            if (element == null || element.canvasGroup == null) continue;

            element.canvasGroup.alpha = 0f;

            switch (element.revealStyle)
            {
                case RevealStyle.FadeAndPop:
                    element.canvasGroup.transform.localScale = Vector3.one * 0.9f;
                    break;

                case RevealStyle.Typewriter:
                    element.canvasGroup.transform.localScale = Vector3.one;
                    if (element.textComponent != null)
                        element.textComponent.maxVisibleCharacters = 0;
                    break;

                case RevealStyle.HandwritingInk:
                    element.canvasGroup.transform.localScale = Vector3.one;
                    if (element.textComponent != null)
                    {
                        element.textComponent.maxVisibleCharacters = 99999;
                        SetAllCharactersAlpha(element.textComponent, 0);
                    }
                    break;

                case RevealStyle.Scribble:
                    element.canvasGroup.transform.localScale = Vector3.one;
                    if (element.imageComponent != null)
                        element.imageComponent.fillAmount = 0f;
                    break;
            }
        }
    }

    public void InjectTexts(List<ArtefactStickyNote> notesFromSSoT)
    {
        if (uiNoteTexts == null || notesFromSSoT == null) return;

        UnsubscribeLocalization();

        currentLocalizedTexts = new LocalizedString[uiNoteTexts.Length];
        textUpdateActions = new LocalizedString.ChangeHandler[uiNoteTexts.Length];

        for (int i = 0; i < uiNoteTexts.Length; i++)
        {
            if (i >= notesFromSSoT.Count || uiNoteTexts[i] == null || notesFromSSoT[i] == null)
                continue;

            int index = i;
            ArtefactStickyNote note = notesFromSSoT[index];

            // If localized, subscribe to live language updates
            if (note.LocalizedText != null && !note.LocalizedText.IsEmpty)
            {
                currentLocalizedTexts[index] = note.LocalizedText;
                textUpdateActions[index] = (val) =>
                {
                    if (uiNoteTexts[index] != null)
                    {
                        uiNoteTexts[index].text = string.IsNullOrEmpty(val) ? note.Text : val;
                        uiNoteTexts[index].ForceMeshUpdate();
                    }
                };

                currentLocalizedTexts[index].StringChanged += textUpdateActions[index];
                currentLocalizedTexts[index].RefreshString();
            }
            else
            {
                // Otherwise display the fallback text directly
                uiNoteTexts[index].text = note.Text ?? string.Empty;
                uiNoteTexts[index].ForceMeshUpdate();
            }
        }
    }

    [ContextMenu("Test Play Reveal")]
    public void TestPlayRevealInEditor()
    {
        PlayRevealAnimation(() => Debug.Log("[JournalPageAnimator] Reveal Complete!"));
    }

    public void PlayRevealAnimation(Action onComplete = null)
    {
        KillActiveSequence();
        ResetElementsInternal();

        pendingOnComplete = onComplete;
        isAnimating = true;
        activeSequence = DOTween.Sequence()
            .SetUpdate(ignoreTimeScale)
            .SetTarget(this);

        if (initialDelay > 0f)
        {
            activeSequence.AppendInterval(initialDelay);
        }

        if (sequenceElements != null)
        {
            for (int i = 0; i < sequenceElements.Length; i++)
            {
                PageElement element = sequenceElements[i];
                if (element == null || element.canvasGroup == null) continue;

                float insertTime = initialDelay + (i * delayBetweenElements);

                switch (element.revealStyle)
                {
                    case RevealStyle.FadeAndPop:
                        activeSequence.Insert(insertTime,
                            element.canvasGroup.DOFade(1f, fadeDuration));
                        activeSequence.Insert(insertTime,
                            element.canvasGroup.transform.DOScale(1f, fadeDuration).SetEase(Ease.OutBack));
                        break;

                    case RevealStyle.Typewriter:
                        activeSequence.Insert(insertTime,
                            element.canvasGroup.DOFade(1f, fadeDuration));

                        if (element.textComponent != null)
                        {
                            TMP_Text txt = element.textComponent;
                            float writeDuration = GetWritingDuration(txt);
                            float progress = 0f;

                            activeSequence.Insert(insertTime,
                                DOTween.To(() => progress, x =>
                                {
                                    progress = x;
                                    if (txt != null)
                                    {
                                        txt.ForceMeshUpdate();
                                        int total = txt.textInfo.characterCount;
                                        txt.maxVisibleCharacters = Mathf.CeilToInt(total * progress);
                                    }
                                }, 1f, writeDuration).SetEase(Ease.Linear));
                        }
                        break;

                    case RevealStyle.HandwritingInk:
                        // Note card fades in quickly while characters write smoothly in ink
                        activeSequence.Insert(insertTime,
                            element.canvasGroup.DOFade(1f, fadeDuration * 0.5f));

                        if (element.textComponent != null)
                        {
                            activeSequence.Insert(insertTime,
                                CreateHandwritingTween(element.textComponent));
                        }
                        break;

                    case RevealStyle.Scribble:
                        activeSequence.Insert(insertTime,
                            element.canvasGroup.DOFade(1f, fadeDuration));

                        if (element.imageComponent != null)
                        {
                            activeSequence.Insert(insertTime,
                                element.imageComponent.DOFillAmount(1f, fadeDuration * 1.5f).SetEase(Ease.InOutQuad));
                        }
                        break;
                }
            }
        }

        activeSequence.OnComplete(() =>
        {
            isAnimating = false;
            activeSequence = null;
            Action callback = pendingOnComplete;
            pendingOnComplete = null;
            callback?.Invoke();
        });
    }

    public void SkipReveal()
    {
        if (!isAnimating && pendingOnComplete == null) return;

        Action callback = pendingOnComplete;
        pendingOnComplete = null;

        ShowInstant();
        callback?.Invoke();
    }

    private float GetWritingDuration(TMP_Text textComp)
    {
        textComp.ForceMeshUpdate();
        int count = Mathf.Max(textComp.textInfo.characterCount, textComp.text != null ? textComp.text.Length : 10);
        float rawDuration = count / Mathf.Max(1f, charactersPerSecond);
        float cap = maxWritingDuration > 0.3f ? maxWritingDuration : 2.2f;
        return Mathf.Clamp(rawDuration, 0.3f, cap);
    }

    private Tween CreateHandwritingTween(TMP_Text textComp)
    {
        float progress = 0f;
        TMP_MeshInfo[] cachedMeshInfo = null;
        float totalDuration = GetWritingDuration(textComp) + characterFadeDuration;

        return DOTween.To(() => progress, x =>
        {
            progress = x;
            if (textComp == null) return;

            TMP_TextInfo textInfo = textComp.textInfo;
            int charCount = textInfo.characterCount;
            if (charCount == 0) return;

            if (cachedMeshInfo == null || cachedMeshInfo.Length != textInfo.meshInfo.Length)
            {
                textComp.ForceMeshUpdate();
                cachedMeshInfo = textInfo.CopyMeshInfoVertexData();
            }

            float currentTime = progress * totalDuration;
            float charInterval = Mathf.Max(0.005f, (totalDuration - characterFadeDuration) / Mathf.Max(1, charCount));

            for (int c = 0; c < charCount; c++)
            {
                TMP_CharacterInfo charInfo = textInfo.characterInfo[c];
                if (!charInfo.isVisible) continue;

                int matIndex = charInfo.materialReferenceIndex;
                int vertIndex = charInfo.vertexIndex;

                Vector3[] sourceVerts = cachedMeshInfo[matIndex].vertices;
                Vector3[] destVerts = textInfo.meshInfo[matIndex].vertices;
                Color32[] destColors = textInfo.meshInfo[matIndex].colors32;

                float charStart = c * charInterval;

                // Stagger left vertices (0,1) slightly ahead of right vertices (2,3) for horizontal stroke wipe
                for (int v = 0; v < 4; v++)
                {
                    float vertexDelay = (v >= 2) ? characterFadeDuration * 0.35f : 0f;
                    float t = Mathf.Clamp01((currentTime - (charStart + vertexDelay)) / Mathf.Max(0.01f, characterFadeDuration));
                    float eased = 1f - Mathf.Pow(1f - t, 3f);

                    destVerts[vertIndex + v] = sourceVerts[vertIndex + v] + (Vector3)Vector2.Lerp(penStrokeOffset, Vector2.zero, eased);
                    Color32 col = destColors[vertIndex + v];
                    col.a = (byte)Mathf.RoundToInt(255f * eased);
                    destColors[vertIndex + v] = col;
                }
            }

            for (int m = 0; m < textInfo.meshInfo.Length; m++)
            {
                textInfo.meshInfo[m].mesh.vertices = textInfo.meshInfo[m].vertices;
                textInfo.meshInfo[m].mesh.colors32 = textInfo.meshInfo[m].colors32;
                textComp.UpdateGeometry(textInfo.meshInfo[m].mesh, m);
            }
        }, 1f, totalDuration).SetEase(Ease.Linear).OnStart(() =>
        {
            if (textComp != null)
            {
                textComp.maxVisibleCharacters = 99999;
                textComp.ForceMeshUpdate();
                cachedMeshInfo = textComp.textInfo.CopyMeshInfoVertexData();
                SetAllCharactersAlpha(textComp, 0);
            }
        });
    }

    private void SetAllCharactersAlpha(TMP_Text textComp, byte alpha)
    {
        textComp.ForceMeshUpdate();
        TMP_TextInfo textInfo = textComp.textInfo;

        for (int i = 0; i < textInfo.characterCount; i++)
        {
            TMP_CharacterInfo charInfo = textInfo.characterInfo[i];
            if (!charInfo.isVisible) continue;

            Color32[] colors = textInfo.meshInfo[charInfo.materialReferenceIndex].colors32;
            int vertIndex = charInfo.vertexIndex;
            for (int v = 0; v < 4; v++)
            {
                colors[vertIndex + v].a = alpha;
            }
        }
        textComp.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
    }

    public void ShowInstant()
    {
        KillActiveSequence();

        if (sequenceElements == null) return;

        for (int i = 0; i < sequenceElements.Length; i++)
        {
            PageElement element = sequenceElements[i];
            if (element == null || element.canvasGroup == null) continue;

            element.canvasGroup.alpha = 1f;
            element.canvasGroup.transform.localScale = Vector3.one;

            if (element.revealStyle == RevealStyle.Scribble && element.imageComponent != null)
                element.imageComponent.fillAmount = 1f;

            if ((element.revealStyle == RevealStyle.Typewriter || element.revealStyle == RevealStyle.HandwritingInk)
                && element.textComponent != null)
            {
                element.textComponent.maxVisibleCharacters = 99999;
                SetAllCharactersAlpha(element.textComponent, 255);
            }
        }
    }
}