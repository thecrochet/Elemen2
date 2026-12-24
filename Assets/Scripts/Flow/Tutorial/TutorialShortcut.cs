using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// TutorialShortcut: what changes in the tutorial for a player who has ALREADY finished it once. One per tutorial scene.
//   first time -> nothing: no portal, the broken ball, no power (the values of the scene).
//   returning  -> the ball keeps its true look (or the shop skin) and the powers it owns,
//                 and once the intro is over a portal opens on the left. In front of it, the callout comes out of the
//                 ball ("[A] RETURN TO HUB"): press the button = straight into the HUB. Rolling past does nothing.
// "Finished once" = the wall jump saved by the celebration (ElectricitySave). NEW GAME erases it, so the portal closes again.
//
// SETUP: GameObject > Elemento > Flow > Tutorial Hub Shortcut builds it and fills every link.
// The Box Collider of this object is the zone where the callout shows (its Size X = how wide). The portal itself is a child, switched ON and OFF by this script.
// (Execution order -300: before LevelLoadout and the player read their settings.)
[DefaultExecutionOrder(-300)]
[RequireComponent(typeof(BoxCollider))]
public class TutorialShortcut : MonoBehaviour
{
    public enum TestMode { RealSave, FirstTime, Returning }

    [Header("Scene links")]
    public CC_ELEMENTO Player;
    public LevelLoadout Loadout;
    [Tooltip("The portal opens when this intro is over, so it never shows next to the logo.")]
    public IntroSequence Intro;
    [Tooltip("The portal (a StartPortal prefab), child of this object.")]
    public GameObject Portal;
    [Tooltip("Full-screen white image (the WhiteFlash of the scene). The HUB then fades in from white.")]
    public CanvasGroup WhiteScreen;

    [Header("The prompt")]
    [Tooltip("The CalloutPrompt of the scene (the same as the jump hint). Found by itself if empty.")]
    public CalloutPrompt Callout;
    [Tooltip("{button} becomes the real button of the device in use: A on a gamepad, Space on a keyboard.")]
    public string PromptText = "[{button}] RETURN TO HUB";
    [Tooltip("The button that confirms. Empty = the Jump button of the player.")]
    public InputActionReference ConfirmButton;

    [Header("Returning player: ball and powers")]
    [Tooltip("The true gold ball. Used when no shop skin is equipped.")]
    public Material TrueBall;
    [Tooltip("The skin catalog of the shop. Empty = always the gold ball.")]
    public SkinCatalog Skins;
    [Tooltip("Boss powers that work here IF the player owns them. The wall jump always works. None = no boss power in the tutorial.")]
    public PowerMask AllowedPowers = PowerMask.Fire | PowerMask.Air | PowerMask.Earth | PowerMask.Water;

    [Header("The portal opens")]
    [Tooltip("Seconds between the end of the intro and the opening.")]
    [Min(0f)] public float OpenDelay = 0.3f;
    [Min(0.01f)] public float OpenTime = 0.6f;

    [Header("Into the hub")]
    [Tooltip("Must be in the Build Settings.")]
    public string HubSceneName = "HUB";
    [Tooltip("The ball slides to the middle of the portal.")]
    [Min(0.01f)] public float GlideTime = 0.25f;
    [Tooltip("The ball goes into the portal while the screen turns white. Keep it at 0.5 or more: the music changes behind it.")]
    [Min(0.01f)] public float DiveTime = 0.6f;
    [Tooltip("How far the ball goes into the portal (world units).")]
    public float DiveDistance = 6f;
    [Tooltip("Height of the middle of the portal above this object.")]
    public float CenterHeight = 0.9f;

    [Header("Test (Editor only)")]
    [Tooltip("Real Save = like the build. First Time / Returning = pretend, without touching your save. Builds ignore this.")]
    public TestMode TestAs = TestMode.RealSave;

    private bool _open;
    private bool _inside;
    private Bounds _zone;
    private InputAction _confirm;
    private bool _leaving;

    private bool IsReturning()
    {
#if UNITY_EDITOR
        if (TestAs == TestMode.FirstTime) return false;
        if (TestAs == TestMode.Returning) return true;
#endif
        return ElectricitySave.Has();
    }

    private void Awake()
    {
        if (Portal != null) Portal.SetActive(false);

        if (Player == null || Portal == null)
        {
            Debug.LogWarning("TutorialShortcut: Player or Portal is not linked, no shortcut to the hub.", this);
            enabled = false;
            return;
        }

        if (!IsReturning())
        {
            enabled = false;
            return;
        }

        if (Callout == null) Callout = FindFirstObjectByType<CalloutPrompt>();
        if (Callout == null)
            Debug.LogWarning("TutorialShortcut: no CalloutPrompt in the scene. The portal works, but without its text.", this);

        GiveBackPowers();
    }

    // Only the values of this Play session change, before the player and the loadout read them
    private void GiveBackPowers()
    {
        Player.UseSavedPowers = true;
        Player.StartingPower = PowerUpType.None;   // the base ball, not the broken one

#if UNITY_EDITOR
        if (TestAs == TestMode.Returning) Player.CheatElectricity = true;
#endif

        if (Loadout != null) Loadout.AllowedPowers = AllowedPowers;

        BallVisuals ball = Player.GetComponentInChildren<BallVisuals>(true);
        if (ball == null) return;

        if (TrueBall != null) ball.NoPowerMaterial = TrueBall;
        ball.Skins = Skins;
    }

    private IEnumerator Start()
    {
        // (a disabled component never gets here: first-time players have no portal)
        while (Intro != null && Intro.isActiveAndEnabled && !Intro.IsOver)
            yield return null;

        for (float t = 0f; t < OpenDelay; t += Time.deltaTime)
            yield return null;

        Transform portal = Portal.transform;
        Vector3 fullSize = portal.localScale;
        portal.localScale = fullSize * 0.01f;
        Portal.SetActive(true);
        Sfx.Play(SfxType.GateCross);

        for (float t = 0f; t < OpenTime; t += Time.deltaTime)
        {
            portal.localScale = fullSize * Mathf.Max(Smooth(t / OpenTime), 0.01f);
            yield return null;
        }

        portal.localScale = fullSize;

        _zone = GetComponent<BoxCollider>().bounds;
        InputActionReference button = ConfirmButton != null ? ConfirmButton : Player.JumpAction;
        _confirm = button != null ? button.action : null;
        _open = true;
    }

    // (Runs before the player reads its buttons: the press that confirms does not make the ball jump too.)
    private void Update()
    {
        if (!_open || _leaving || Time.timeScale == 0f) return;

        bool canUse = Player.CurrentState != CharacterState.Dead && Player.CurrentState != CharacterState.Finished;
        SetInside(canUse && _zone.Contains(Player.BallCenterPosition));

        if (_inside && _confirm != null && _confirm.WasPressedThisFrame()) Enter();
    }

    private void SetInside(bool inside)
    {
        if (inside == _inside) return;

        _inside = inside;
        if (Callout == null) return;

        if (inside) Callout.Show(this, Player, _confirm, PromptText);
        else Callout.Hide(this);
    }

    private void Enter()
    {
        if (!Application.CanStreamedLevelBeLoaded(HubSceneName))
        {
            Debug.LogWarning("TutorialShortcut: the scene '" + HubSceneName + "' is not in the Build Settings.", this);
            return;
        }

        _leaving = true;
        SetInside(false);
        Sfx.Play(SfxType.MenuConfirm);
        StartCoroutine(Leave(Player));
    }

    private void OnDisable()
    {
        if (Callout != null) Callout.Hide(this);
    }

    private IEnumerator Leave(CC_ELEMENTO player)
    {
        // the controls stop. The level is NOT completed: no best time is saved.
        player.Finish();
        player.BeginScriptedExit();

        if (player.PlayerCamera != null)
        {
            player.PlayerCamera.Follow = null;
            player.PlayerCamera.LookAt = null;
        }

        Vector3 from = player.BallCenterPosition;
        Vector3 center = transform.position + Vector3.up * CenterHeight;

        for (float t = 0f; t < GlideTime; t += Time.deltaTime)
        {
            player.MoveBallCenterTo(Vector3.Lerp(from, center, Smooth(t / GlideTime)));
            yield return null;
        }

        // same exit as the end of the tutorial: white screen, the music moves on to the hub track, the hub opens out of the white
        HubFadeIn.PlayInNextScene();
        Vector3 end = center + Vector3.forward * DiveDistance;

        for (float t = 0f; t < DiveTime; t += Time.deltaTime)
        {
            float k = t / DiveTime;
            player.MoveBallCenterTo(Vector3.Lerp(center, end, k * k));
            if (WhiteScreen != null) WhiteScreen.alpha = Smooth(k);
            yield return null;
        }

        if (WhiteScreen != null) WhiteScreen.alpha = 1f;
        yield return null;   // one full white frame hides the loading

        SceneManager.LoadScene(HubSceneName);
    }

    private static float Smooth(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    private void OnDrawGizmos()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null) return;

        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(box.center, box.size);
    }
}