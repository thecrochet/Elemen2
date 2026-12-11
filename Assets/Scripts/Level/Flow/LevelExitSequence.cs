using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

// Runs the portal exit animation: glides the ball to center, dives inward while shrinking, then fades out.
public class LevelExitSequence : MonoBehaviour
{
    public Transform PortalCenter;
    [Min(0.05f)] public float GlideTime = 0.25f;
    [Min(0.05f)] public float DiveTime = 0.6f;
    public float DiveDistance = 6f;
    [Range(0.1f, 1f)] public float EndScale = 0.35f;
    public float CameraPush = 3f;
    public bool ShowPanelDuringExit = false;
    [Min(0.2f)] public float PanelTime = 1.2f;
    public CanvasGroup FadeGroup;
    [Min(0.05f)] public float FadeTime = 0.3f;

    private bool _playing;

    public void Play(CC_ELEMENTO player)
    {
        if (_playing) return;
        _playing = true;
        StartCoroutine(Run(player));
    }

    private IEnumerator Run(CC_ELEMENTO player)
    {
        LevelManager level = LevelManager.Instance;
        Transform center = PortalCenter != null ? PortalCenter : transform;
        Vector3 inward = center.forward;
        float totalAnim = GlideTime + DiveTime;

        if (level != null)
        {
            level.HoldFinishPanel = !ShowPanelDuringExit;
            level.DelayNextLevel(totalAnim + PanelTime);
        }

        player.BeginScriptedExit();

        BallVisuals visuals = player.GetComponentInChildren<BallVisuals>();
        Transform ball = visuals != null ? visuals.BallMesh : null;
        Vector3 startScale = ball != null ? ball.localScale : Vector3.one;

        CinemachineCamera cam = player.PlayerCamera;
        Transform camTransform = null;
        Vector3 camStart = Vector3.zero;
        Vector3 camForward = Vector3.forward;

        // Detach Cinemachine follow so we can manually push the camera forward
        if (cam != null)
        {
            cam.Follow = null;
            cam.LookAt = null;
            camTransform = cam.transform;
            camStart = camTransform.position;
            camForward = camTransform.forward;
        }

        // Phase 1: ease-out glide to the center of the portal
        Vector3 glideStart = player.BallCenterPosition;
        float t = 0f;
        while (t < GlideTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / GlideTime);
            float eased = 1f - (1f - k) * (1f - k);
            player.MoveBallCenterTo(Vector3.Lerp(glideStart, center.position, eased));
            MoveCamera(camTransform, camStart, camForward, t / totalAnim);
            yield return null;
        }

        // Phase 2: ease-in dive into the portal while shrinking the ball
        Vector3 diveEnd = center.position + inward * DiveDistance;
        t = 0f;
        while (t < DiveTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / DiveTime);
            float eased = k * k;
            player.MoveBallCenterTo(Vector3.Lerp(center.position, diveEnd, eased));
            if (ball != null)
                ball.localScale = Vector3.Lerp(startScale, startScale * EndScale, eased);
            MoveCamera(camTransform, camStart, camForward, (GlideTime + t) / totalAnim);
            yield return null;
        }

        if (level != null)
            level.HoldFinishPanel = false;

        float wait = Mathf.Max(PanelTime - FadeTime, 0f);
        while (wait > 0f)
        {
            wait -= Time.deltaTime;
            yield return null;
        }

        // Fade screen to black right before the next scene loads
        if (FadeGroup != null)
        {
            t = 0f;
            while (t < FadeTime)
            {
                t += Time.deltaTime;
                FadeGroup.alpha = Mathf.Clamp01(t / FadeTime);
                yield return null;
            }
        }
    }

    private void MoveCamera(Transform camTransform, Vector3 start, Vector3 dir, float progress)
    {
        if (camTransform == null) return;
        float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress));
        camTransform.position = start + dir * (CameraPush * eased);
    }
}