using System;
using System.Collections;
using UnityEngine;

public class CutsceneManager_3D : MonoBehaviour
{
    public static CutsceneManager_3D Instance;

    [Header("Behavior Profile")]
    [SerializeField] private EnemyBehaviorProfile_3D behaviorProfile;

    [Header("Camera")]
    [SerializeField] private Camera cutsceneCamera;
    [Tooltip("Transform positioned/oriented where the camera should view the enemy after the match.")]
    [SerializeField] private Transform defaultEnemyCameraTarget;
    [Tooltip("If true, smoothly rotates toward the target position instead of copying the target's rotation.")]
    [SerializeField] private bool lookAtTargetPosition = false;
    [SerializeField] private float cameraLerpDuration = 0.75f;

    [Header("Dialogue & Input")]
    [Tooltip("Delay after match end or each line before a mouse click advances dialogue.")]
    [SerializeField] private float clickAdvanceGracePeriod = 1f;

    private Vector3 originalCameraPos;
    private Quaternion originalCameraRot;
    private bool hasSavedCameraPose = false;
    private Coroutine activeCutsceneRoutine;

    [Header("Screen Fade")]
    [SerializeField] private CanvasGroup fadeCanvasGroup;
    [SerializeField] private float fadeOutDuration = 0.35f;
    [SerializeField] private float fadeHoldDuration = 0.6f;
    [SerializeField] private float fadeInDuration = 0.35f;
    public float FadeHoldDuration => fadeHoldDuration;

    private Coroutine activeFadeRoutine;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void PlayPostMatchCutscene(GameManager.MatchEndReason reason, Action onComplete)
    {
        StopActiveCutscene();

        int playerWins = GameManager.Instance != null ? GameManager.Instance.PlayerWins : 0;
        int mistakes = RuleManager_3D.Instance != null ? RuleManager_3D.Instance.playerMistakes : 0;

        EnemyBehaviorProfile_3D.PostMatchCutsceneRule rule = behaviorProfile != null
            ? behaviorProfile.ResolveCutscene(reason, playerWins, mistakes)
            : null;

        activeCutsceneRoutine = StartCoroutine(PlayPostMatchCutsceneRoutine(rule, onComplete));
    }

    public void StopActiveCutscene()
    {
        if (activeCutsceneRoutine != null)
        {
            StopCoroutine(activeCutsceneRoutine);
            activeCutsceneRoutine = null;
        }
    }

    public void RestoreCameraPose()
    {
        if (!hasSavedCameraPose) return;

        Camera cam = cutsceneCamera != null ? cutsceneCamera : Camera.main;
        if (cam != null)
        {
            cam.transform.position = originalCameraPos;
            cam.transform.rotation = originalCameraRot;
        }
        hasSavedCameraPose = false;
    }

    private IEnumerator PlayPostMatchCutsceneRoutine(EnemyBehaviorProfile_3D.PostMatchCutsceneRule rule, Action onComplete)
    {
        Camera cam = cutsceneCamera != null ? cutsceneCamera : Camera.main;
        Transform target = (rule != null && rule.cameraTargetOverride != null)
            ? rule.cameraTargetOverride
            : defaultEnemyCameraTarget;

        if (cam != null && !hasSavedCameraPose)
        {
            originalCameraPos = cam.transform.position;
            originalCameraRot = cam.transform.rotation;
            hasSavedCameraPose = true;
        }

        if (cam != null && target != null)
        {
            yield return StartCoroutine(LerpCameraToTargetRoutine(cam.transform, target, cameraLerpDuration));
        }

        if (rule != null && rule.steps != null && rule.steps.Count > 0)
        {
            for (int i = 0; i < rule.steps.Count; i++)
            {
                EnemyBehaviorProfile_3D.CutsceneDialogueStep step = rule.steps[i];
                if (step == null) continue;

                EnemyReactionManager_3D.Instance?.ApplyCutsceneBeat(
                    step.dialogueLine,
                    step.portraitSprite,
                    step.soundEffect,
                    step.wiggleDuration,
                    step.wiggleMagnitude
                );

                yield return StartCoroutine(WaitForMouseClickRoutine(clickAdvanceGracePeriod));
            }
        }
        else
        {
            yield return StartCoroutine(WaitForMouseClickRoutine(clickAdvanceGracePeriod));
        }

        activeCutsceneRoutine = null;
        onComplete?.Invoke();
    }

    private IEnumerator LerpCameraToTargetRoutine(Transform camTransform, Transform target, float duration)
    {
        Vector3 startPos = camTransform.position;
        Quaternion startRot = camTransform.rotation;

        if (duration <= 0f)
        {
            camTransform.position = target.position;
            camTransform.rotation = lookAtTargetPosition
                ? Quaternion.LookRotation((target.position - camTransform.position).normalized)
                : target.rotation;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (target == null) yield break;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = t * t * (3f - 2f * t);

            Vector3 desiredPos = target.position;
            Vector3 currentPos = Vector3.Lerp(startPos, desiredPos, eased);
            Quaternion desiredRot = lookAtTargetPosition
                ? Quaternion.LookRotation((desiredPos - currentPos).normalized)
                : target.rotation;

            camTransform.position = currentPos;
            camTransform.rotation = Quaternion.Slerp(startRot, desiredRot, eased);
            yield return null;
        }

        camTransform.position = target.position;
        camTransform.rotation = lookAtTargetPosition
            ? Quaternion.LookRotation((target.position - camTransform.position).normalized)
            : target.rotation;
    }

    private IEnumerator WaitForMouseClickRoutine(float gracePeriod)
    {
        if (gracePeriod > 0f)
        {
            yield return new WaitForSeconds(gracePeriod);
        }

        while (true)
        {
            bool leftClicked = UnityEngine.InputSystem.Mouse.current != null &&
                               UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame;
            bool rightClicked = UnityEngine.InputSystem.Mouse.current != null &&
                                UnityEngine.InputSystem.Mouse.current.rightButton.wasPressedThisFrame;

            if (leftClicked || rightClicked)
            {
                yield break;
            }

            yield return null;
        }
    }

    public void SetFadeAlpha(float alpha)
    {
        if (fadeCanvasGroup == null) return;
        fadeCanvasGroup.alpha = Mathf.Clamp01(alpha);
        bool blocks = fadeCanvasGroup.alpha > 0.01f;
        fadeCanvasGroup.blocksRaycasts = blocks;
    }

    public IEnumerator FadeOutRoutine(float duration = -1f)
    {
        if (fadeCanvasGroup == null) yield break;

        float targetDuration = duration >= 0f ? duration : fadeOutDuration;
        yield return StartCoroutine(FadeToAlphaRoutine(1f, targetDuration));
    }

    public IEnumerator FadeInRoutine(float duration = -1f)
    {
        if (fadeCanvasGroup == null) yield break;

        float targetDuration = duration >= 0f ? duration : fadeInDuration;
        yield return StartCoroutine(FadeToAlphaRoutine(0f, targetDuration));
    }

    private IEnumerator FadeToAlphaRoutine(float targetAlpha, float duration)
    {
        if (activeFadeRoutine != null)
        {
            StopCoroutine(activeFadeRoutine);
        }

        targetAlpha = Mathf.Clamp01(targetAlpha);
        fadeCanvasGroup.blocksRaycasts = true;

        float startAlpha = fadeCanvasGroup.alpha;
        if (duration <= 0f)
        {
            fadeCanvasGroup.alpha = targetAlpha;
            fadeCanvasGroup.blocksRaycasts = targetAlpha > 0.01f;
            activeFadeRoutine = null;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            fadeCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            yield return null;
        }

        fadeCanvasGroup.alpha = targetAlpha;
        fadeCanvasGroup.blocksRaycasts = targetAlpha > 0.01f;
        activeFadeRoutine = null;
    }
}