using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Events;

// A reusable "you discovered a power" celebration. One of these per portal:
//   Base (electricity) = Gold Halo      Fire  = Crystal Ring     Earth = Hex Gate (recolored)
//   Air  = Singularity                  Water = Vortex
//
// WHAT IT DOES when the ball touches its trigger (or when you call Play):
//   1) the level is completed (clock frozen, no more deaths) and the ball is taken over by this script
//   2) the ball glides to the portal and floats there (a slow bob)
//   3) the portal wakes up (it grows from nothing), the camera slowly pushes in
//   4) the climax: burst in the power's color, a white flash, the sound, a message, the power is SAVED
//   5) a short hold, then the normal exit: the ball dives into the End Portal (LevelExitSequence),
//      the finish panel shows, the next level loads. Put this trigger just before the End Portal.
//
// SAVING: "Power" is saved forever (PowerSave.Unlock). Power = None (the base electricity) saves no element,
// but it saves the base skill WALL JUMP (ElectricitySave), for every level after this one.
// "Hub Lock To Open" can open a hub lock (HubLock Id, for example "Fire") for the world it unlocks.
// Nothing is saved in Free mode (LevelLoadout).
//
// THE BIG VERSION (tutorial, and later every boss): drag a CeremonyProfile into "Profile". Steps 3 to 5 become:
//   rise (the portal wakes up) -> charge (arcs, faster and faster pulse) -> the broken shell shatters, flash, shockwave
//   -> OnClimax -> optional Wave (the level powers on from the portal outward) -> optional Reveal (the camera pulls far back)
//   -> optional Title (title card, white screen, next level). No Title = the normal exit.
//   Profile empty = the old, simple version, exactly as before.
//
// SETUP: this object needs a Box Collider (Is Trigger). It is a scene object, so its links to scene objects are safe.
// (Execution order 100: its LateUpdate runs after BallVisuals, so the pulse of the charge is not overwritten)
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(BoxCollider))]
public class PowerUnlockCeremony : MonoBehaviour
{
    [Header("What it gives")]
    [Tooltip("The power saved for good. None = the base electricity: it saves the WALL JUMP skill (no element).")]
    public PowerUpType Power = PowerUpType.None;

    [Tooltip("Optional: the Id of a HubLock to open (for example Fire). Empty = none.")]
    public string HubLockToOpen = "";

    [Tooltip("Optional message shown by the cabinet menu toast at the climax.")]
    [TextArea] public string Message = "";

    [Tooltip("On = at the climax the ball takes the look of this element (Power). Off = the ball keeps its look.")]
    public bool ShowElementLook = false;

    [Tooltip("Only with Show Element Look: after the power slate, the ball goes back to its BASE skin (with a small pop). " +
             "Use it for the boss powers: the power is owned for good, and an owned power rests in the base skin.")]
    public bool BackToBaseLook = false;

    [Header("The portal")]
    [Tooltip("The portal object, switched on and grown at the awakening. Leave it switched OFF in the scene.")]
    public GameObject PortalRoot;

    [Tooltip("Where the ball floats. Empty = the Portal Root.")]
    public Transform PortalCenter;

    [Tooltip("Moves the floating spot (x, y) from the portal center. Z is ignored: the ball stays on its plane.")]
    public Vector2 HoverOffset = Vector2.zero;

    [Header("Timing (seconds)")]
    public float GlideTime = 0.8f;
    public float AwakenTime = 1.2f;
    public float ClimaxTime = 0.8f;
    public float HoldTime = 1.0f;

    [Header("Camera")]
    [Tooltip("The camera moves this much closer during the ceremony (the gameplay distance is 32).")]
    public float CameraZoomIn = 8f;

    [Header("After the ceremony")]
    [Tooltip("The End Portal's LevelExitSequence. The ball dives into it when the ceremony is over. Empty = only the finish panel.")]
    public LevelExitSequence ExitSequence;

    [Header("Flash (optional)")]
    [Tooltip("A full-screen white Image with a CanvasGroup, alpha 0. It flashes at the climax.")]
    public CanvasGroup FlashGroup;
    public float FlashTime = 0.6f;

    [Header("The big version (needs a Profile)")]
    [Tooltip("Colors, rhythm and effects of this power. Empty = the profile of the chosen Power from 'Profile by power' below " +
             "(if that slot is empty too: the old simple ceremony, and nothing below is used).")]
    public CeremonyProfile Profile;

    [Header("Profile by power (fill once in the boss template)")]
    [Tooltip("Used only when Profile is empty: the ceremony takes the profile of its Power from these slots.\n" +
             "None = Base (electricity), Fire, Earth, Air, Water. So a boss only has to choose its Power.")]
    public CeremonyProfile BaseProfile;
    public CeremonyProfile FireProfile;
    public CeremonyProfile EarthProfile;
    public CeremonyProfile AirProfile;
    public CeremonyProfile WaterProfile;
    public CeremonyProfile AetherProfile;
    [Tooltip("Optional: the portal material of each power, put on the Portal Root's renderers at the scene start. " +
             "Empty slot = the portal keeps its own material.")]
    public Material BasePortalMaterial;
    public Material FirePortalMaterial;
    public Material EarthPortalMaterial;
    public Material AirPortalMaterial;
    public Material WaterPortalMaterial;
    public Material AetherPortalMaterial;

    [Tooltip("Fires when the ball starts to rise (the music starts to swell).")]
    public UnityEvent OnCeremonyStart;

    [Tooltip("Fires at the climax, when the shell breaks (the light director and the music listen to it).")]
    public UnityEvent OnClimax;

    [Tooltip("Optional: another portal that shrinks away while this one wakes up (the End Portal, when there is no dive into it).")]
    public Transform PortalToHide;

    [Tooltip("How close the camera comes to the ball during the charge (world units).")]
    [Min(2f)] public float CloseDistance = 15f;

    [Header("Power slate (optional, from Profile > Slate)")]
    [Tooltip("Seconds the celebration pauses right after the break, while the power slate plays: the ball stays still " +
             "in its glowing pose and the camera waits, then the wave and the reveal go on as before. " +
             "Set it to the slate profile's total time (Base: 1.45 + 3 + 0.45 = 4.9). 0 = no pause.")]
    [Min(0f)] public float SlateHold = 0f;

    [Header("Light wave (optional)")]
    public PowerOnWave Wave;
    [Tooltip("Seconds between the break and the start of the wave.")]
    [Min(0f)] public float WaveDelay = 0.35f;

    [Header("Reveal: the camera pulls far back (optional)")]
    [Tooltip("An empty object placed and turned like the far camera. Empty = the camera stays on the ball.")]
    public Transform RevealView;
    [Tooltip("Same number as the Field Of View of the Cinemachine camera.")]
    [Range(5f, 90f)] public float RevealFieldOfView = 35f;
    [Tooltip("Seconds between the break and the start of the pull-back.")]
    [Min(0f)] public float RevealDelay = 0.7f;
    [Min(0.1f)] public float RevealMoveTime = 3f;
    [Tooltip("Seconds on the whole level.")]
    [Min(0f)] public float RevealHoldTime = 1.2f;

    [Header("Auto fit (the level is measured when the scene starts)")]
    [Tooltip("On = when the scene starts, the level is measured (every renderer under the Fit Roots), then:\n" +
             "- the light wave's Reach is set so it covers the whole level from the portal,\n" +
             "- the Reveal View is placed so the whole level fits on screen with Reveal Field Of View.\n" +
             "So you can rebuild the level as often as you want. Off = Reach and Reveal View stay as you set them.\n" +
             "Right-click this component > Auto Fit Now to preview it in the editor (it moves the Reveal View).")]
    public bool AutoFit = false;
    [Tooltip("Root objects measured, by name (the Level Builder's containers).")]
    public string[] FitRoots = { "Environment", "Hazards", "Interactables", "Platforms", "Collectibles", "PROPS" };
    [Tooltip("Empty space kept around the level in the reveal shot (world units).")]
    [Min(0f)] public float FitMargin = 4f;
    [Tooltip("The light wave goes this much further than the farthest corner of the level (world units).")]
    [Min(0f)] public float WaveExtra = 40f;

    [Header("Title (optional, replaces the portal dive)")]
    public TitleCard Title;
    [Tooltip("An empty object placed and turned like the camera that looks at the title.")]
    public Transform TitleView;
    [Range(5f, 90f)] public float TitleFieldOfView = 28f;
    [Min(0.1f)] public float TitleMoveTime = 2.2f;
    [Tooltip("The title starts to light up this long before the camera arrives.")]
    [Min(0f)] public float TitleEarly = 0.7f;
    [Min(0f)] public float TitleHoldTime = 2.5f;
    [Tooltip("The screen turns white in this time, then the next level loads.")]
    [Min(0.05f)] public float WhiteOutTime = 0.5f;

    [Header("Boss defeat finale (optional, replaces the portal dive)")]
    [Tooltip("If set, plays the boss boil + ambush lunge + explosion on the wide reveal camera and opens LevelEndCard directly.")]
    public BossDefeatFinale BossFinale;
    [Tooltip("Hides gameplay HUD elements (Timer/Attempts) when the boss ceremony starts without hiding LevelEndCard.")]
    public bool HideHudDuringReveal = true;

    private const float HiddenScale = 0.0001f;   // "shrunk to nothing": on, but too small to see

    private bool _started;
    private Vector3 _portalScale = Vector3.one;

    // the big version
    private static readonly int ElectricId = Shader.PropertyToID("_Electric");
    private static readonly int SputterOnId = Shader.PropertyToID("_SputterOn");
    private static readonly int SputterSpeedId = Shader.PropertyToID("_SputterSpeed");
    private static readonly int CrackWidthId = Shader.PropertyToID("_CrackWidth");
    private static readonly int CrackColorId = Shader.PropertyToID("_CrackColor");
    private static readonly int CoreStrengthId = Shader.PropertyToID("_CoreStrength");

    private CeremonyEffects _effects;
    private PowerSlate _slate;
    private CC_ELEMENTO _player;
    private BallVisuals _ball;
    private Vector3 _ballOffset;            // from the middle of the ball we SEE to the middle the controller uses
    private Material _shell;                // our own copy of the broken ball's material, for the charge
    private bool _floating;                 // true = Update keeps the ball at _floatPoint
    private Vector3 _floatPoint;
    private float _ballScale = 1f;
    private float _flash;                   // strength of the flash right now
    private bool _whiteOut;                 // the last white: the flash no longer fades

    private CinemachineCamera _camera;      // null = no camera, or not taken over yet

    // auto fit: the level as measured at the scene start (blocks may be eaten later, so it is measured early)
    private Bounds _level;
    private bool _hasLevel;
    private Vector3 _cameraPosition;        // where the camera is, without the shake
    private float _shakeLeft;

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

#if UNITY_EDITOR
    // Only for the test window (Elemento > Power Ceremonies): it chooses the power before this script reads its values.
    // Always empty when you play the game normally. Not in a build.
    public static System.Action<PowerUnlockCeremony> EditorSetup;
#endif

    private void Awake()
    {
#if UNITY_EDITOR
        EditorSetup?.Invoke(this);
#endif

        // Profile empty: take the one of the chosen Power (and its portal material, if set)
        if (Profile == null) Profile = ProfileFor(Power);
        ApplyPortalMaterial(PortalMaterialFor(Power));

        if (PortalRoot != null)
        {
            _portalScale = PortalRoot.transform.localScale;

            // The big version keeps the portal ON from the start, only shrunk to almost nothing (invisible).
            // Switching it on in the middle of the ceremony cost a 36-55 ms frame (the culling takes in new renderers).
            if (Profile != null)
            {
                PortalRoot.SetActive(true);
                PortalRoot.transform.localScale = _portalScale * HiddenScale;
            }
            else
            {
                PortalRoot.SetActive(false);
            }
        }

        if (FlashGroup != null)
            FlashGroup.alpha = 0f;

        // the effects are created now, so nothing is created during the ceremony
        if (Profile != null && Profile.EffectsPrefab != null)
        {
            _effects = Instantiate(Profile.EffectsPrefab, transform.parent);
            _effects.SetColor(Profile.PowerColor);
        }

        // the power slate too: made now, hidden (on, but shrunk to nothing) until the break
        if (Profile != null && Profile.Slate != null && Profile.Slate.Prefab != null)
        {
            _slate = Instantiate(Profile.Slate.Prefab, transform.parent);
            _slate.Setup(Profile.Slate);
        }
    }

    // The sounds of the ceremony are read from the disk the first time they play (their "Preload Audio Data" is off):
    // that took about 9 ms in the middle of the break. Read them now, while the level loads, instead.
    private void Start()
    {
        WarnIfBossSetupLooksWrong();

        if (AutoFit) _hasLevel = MeasureLevel(out _level);

        PreloadSound(SfxType.GateCross);
        PreloadSound(SfxType.BlockBreak);
        PreloadSound(SfxType.PowerUp);
        PreloadSound(SfxType.CeremonyCharge);
        PreloadSound(SfxType.CeremonyClimax);
        PreloadSound(SfxType.PowerOnWave);
    }

    private static void PreloadSound(SfxType type)
    {
        if (Sfx.Instance == null || Sfx.Instance.Sounds == null) return;

        foreach (SfxEntry entry in Sfx.Instance.Sounds)
        {
            if (entry == null || entry.Type != type || entry.Clips == null) continue;

            foreach (AudioClip clip in entry.Clips)
            {
                if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            }
        }
    }

    private void OnDestroy()
    {
        if (_shell != null) Destroy(_shell);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.TryGetComponent(out CC_ELEMENTO player))
            Play(player);
    }

    // Can also be called by a boss script
    public void Play(CC_ELEMENTO player)
    {
        if (_started || player == null) return;

        if (LevelManager.Instance == null)
        {
            Debug.LogWarning("PowerUnlockCeremony: no LevelManager in this scene.", this);
            return;
        }

        _started = true;
        StartCoroutine(Profile != null ? RunBig(player) : Run(player));
    }

    // ------------------------------------------------------------------
    // THE BIG VERSION
    // ------------------------------------------------------------------
    private IEnumerator RunBig(CC_ELEMENTO player)
    {
        LevelManager level = LevelManager.Instance;

        if (!level.CompleteLevel())
        {
            _started = false;   // dead or already finished: try again next time
            yield break;
        }

        OnCeremonyStart?.Invoke();

        if (BossFinale != null && HideHudDuringReveal)
        {
            LevelHUD hud = FindFirstObjectByType<LevelHUD>();
            if (hud != null) hud.SetGameplayHudHidden(true);
        }

        bool reveal = RevealView != null && player.PlayerCamera != null;
        bool title = Title != null;

        // the next level waits for all of it (the exit sequence adds its own time later)
        float afterBreak = Mathf.Max(ClimaxTime + HoldTime, reveal ? RevealDelay + RevealMoveTime + RevealHoldTime : 0f);
        float slateHold = _slate != null ? SlateHold : 0f;
        float total = GlideTime + AwakenTime + Profile.ChargeTime + Profile.BreathTime + slateHold + afterBreak;
        if (title) total += TitleMoveTime + TitleHoldTime + WhiteOutTime;
        level.HoldFinishPanel = true;
        level.DelayNextLevel(total + 0.25f);

        _player = player;
        _ball = player.GetComponentInChildren<BallVisuals>();
        player.BeginScriptedExit();

        Transform center = PortalCenter != null ? PortalCenter : (PortalRoot != null ? PortalRoot.transform : transform);
        // both positions are measured from the same transform: while the ball moves, the drawn ball is a bit behind the physics
        Vector3 ballStart = player.BallCenterPosition;
        if (_ball != null && _ball.BallMesh != null && player.TryGetComponent(out CapsuleCollider capsule))
        {
            Transform body = player.transform;
            ballStart = _ball.BallMesh.position;
            _ballOffset = body.rotation * capsule.center - (ballStart - body.position);
        }

        Vector3 ballTarget = new Vector3(center.position.x + HoverOffset.x, center.position.y + HoverOffset.y, ballStart.z);
        Vector3 portalStart = PortalRoot != null ? PortalRoot.transform.position : center.position;
        Vector3 rise = Vector3.up * Profile.ChargeRise;
        Vector3 hideScale = PortalToHide != null ? PortalToHide.localScale : Vector3.one;

        // the camera is ours from now on
        TakeCamera(player.PlayerCamera);
        Vector3 gameView = _cameraPosition;
        Quaternion gameRotation = _camera != null ? _camera.transform.rotation : Quaternion.identity;
        float gameFov = _camera != null ? _camera.Lens.FieldOfView : 0f;
        Vector3 closeView = ballTarget + rise - gameRotation * Vector3.forward * CloseDistance;

        // ---------------- 1) RISE: glide to the portal, the portal wakes up ----------------
        bool awakened = false;
        float closeTime = GlideTime + AwakenTime + Profile.ChargeTime;

        for (float t = 0f; t < GlideTime + AwakenTime; t += Time.deltaTime)
        {
            PlaceBall(Vector3.Lerp(ballStart, ballTarget, Smooth(t / Mathf.Max(GlideTime, 0.01f))));

            if (t >= GlideTime && !awakened)
            {
                awakened = true;
                if (PortalRoot != null && !PortalRoot.activeSelf) PortalRoot.SetActive(true);
                Sfx.Play(SfxType.GateCross);
            }

            float wake = awakened ? Smooth((t - GlideTime) / Mathf.Max(AwakenTime, 0.01f)) : 0f;

            if (awakened && PortalRoot != null)
                PortalRoot.transform.localScale = _portalScale * Mathf.Max(wake, HiddenScale);

            if (PortalToHide != null)
                PortalToHide.localScale = hideScale * Mathf.Max(1f - wake, HiddenScale);

            MoveCamera(Vector3.Lerp(gameView, closeView, Smooth(t / closeTime)), gameRotation, gameFov);
            yield return null;
        }

        if (PortalRoot != null)
        {
            if (!PortalRoot.activeSelf) PortalRoot.SetActive(true);
            PortalRoot.transform.localScale = _portalScale;
        }

        // the other portal stays ON (switching objects on or off can cost a long frame), only shrunk to nothing
        if (PortalToHide != null) PortalToHide.localScale = hideScale * HiddenScale;

        // ---------------- 2) CHARGE: arcs, the cracks fill with light, the pulse speeds up ----------------
        BeginShellCharge();
        Sfx.Play(SfxType.CeremonyCharge);
        float pulse = 0f;

        for (float t = 0f; t < Profile.ChargeTime; t += Time.deltaTime)
        {
            float k = t / Profile.ChargeTime;
            Vector3 up = rise * Smooth(k);
            Vector3 tremble = new Vector3(Mathf.Sin(t * 71f), Mathf.Sin(t * 83f + 1f), 0f) * (Profile.Tremble * k * k);
            Vector3 ball = ballTarget + up + tremble;

            PlaceBall(ball);
            if (PortalRoot != null) PortalRoot.transform.position = portalStart + up;

            // a beat: quick up, slow down, like a heart. Faster and stronger toward the end.
            pulse += Time.deltaTime * Mathf.Lerp(Profile.PulseStart, Profile.PulseEnd, k * k);
            float beat = 1f - Mathf.Repeat(pulse, 1f);
            _ballScale = 1f + Profile.PulseAmount * beat * beat * (0.4f + 0.6f * k);

            SetShellCharge(k, beat);
            if (_effects != null)
            {
                _effects.MoveTo(ball);
                _effects.SetCharge(Mathf.Max(0.02f, k * (0.75f + 0.25f * beat)));
            }

            MoveCamera(Vector3.Lerp(gameView, closeView, Smooth((GlideTime + AwakenTime + t) / closeTime)), gameRotation, gameFov);
            yield return null;
        }

        Vector3 breakPoint = ballTarget + rise;
        PlaceBall(breakPoint);

        // the held breath: silence, the ball shrinks
        if (_effects != null) _effects.SetCharge(0f);

        for (float t = 0f; t < Profile.BreathTime; t += Time.deltaTime)
        {
            _ballScale = Mathf.Lerp(1f, 0.72f, Smooth(t / Profile.BreathTime));
            MoveCamera(closeView, gameRotation, gameFov);
            yield return null;
        }

        // ---------------- 3) BREAK FREE ----------------
        _floatPoint = breakPoint;
        _floating = true;
        BreakFree(player, breakPoint);

        // ---------------- 3b) THE POWER SLATE: everything waits, the ball stays still and glows ----------------
        float held = 0f;
        if (slateHold > 0f)
        {
            _floating = false;
            _slate.Play(breakPoint, _camera != null ? _camera.transform.rotation : gameRotation);

            for (; held < slateHold; held += Time.deltaTime)
            {
                // the new ball appears too big, then settles (the same pop as before), and stays still
                float pop = Mathf.Clamp01(held / 0.5f);
                _ballScale = 1f + Profile.BirthPop * (1f - pop) * (1f - pop);
                PlaceBall(breakPoint);
                MoveCamera(closeView, gameRotation, gameFov);
                yield return null;
            }

            _slate.Hide();
            _floating = true;
        }

        // the element look was only for the celebration: the ball rests in its base skin again
        if (ShowElementLook && BackToBaseLook)
        {
            player.SetPower(PowerUpType.None);
            if (_ball != null) _ball.RefreshSkin();
        }

        // ---------------- 4) THE MACHINE WAKES UP + 5) REVEAL ----------------
        // auto fit: the wave covers the whole level, the reveal frames it (measured at the scene start)
        if (AutoFit && _hasLevel)
        {
            if (Wave != null) Wave.Reach = ReachFrom(breakPoint);
            if (RevealView != null) FitRevealView(breakPoint.z);
        }

        bool waved = Wave == null;
        float birth = 0f;

        for (float t = 0f; t < afterBreak; t += Time.deltaTime)
        {
            if (!waved && t >= WaveDelay)
            {
                waved = true;
                Wave.Play(breakPoint);
                if (BossFinale != null) BossFinale.BeginBoil();
            }

            // the new ball appears too big, then settles
            birth = Mathf.Clamp01((t + held) / 0.5f);   // already settled if the slate played
            _ballScale = 1f + Profile.BirthPop * (1f - birth) * (1f - birth);

            if (reveal)
                Travel(closeView, gameRotation, gameFov, RevealView, RevealFieldOfView, breakPoint, (t - RevealDelay) / RevealMoveTime);
            else
                MoveCamera(closeView, gameRotation, gameFov);

            yield return null;
        }

        _ballScale = 1f;
        if (!waved)
        {
            Wave.Play(breakPoint);
            if (BossFinale != null) BossFinale.BeginBoil();
        }

        if (BossFinale != null)
        {
            _flash = 0f;
            level.HoldFinishPanel = true;
            level.DelayNextLevel(BossFinale.EstimatedTotalDuration + 1.0f);

            Quaternion camRot = _camera != null ? _camera.transform.rotation : Quaternion.identity;
            yield return BossFinale.Play(_camera, _cameraPosition, camRot, FlashGroup);

            _floating = false;
            _camera = null;
            level.HoldFinishPanel = false;
            yield break;
        }

        // ---------------- 6) THE TITLE, the white screen, the next level ----------------
        if (title)
        {
            Vector3 from = _cameraPosition;
            Quaternion fromRotation = _camera != null ? _camera.transform.rotation : Quaternion.identity;
            float fromFov = _camera != null ? _camera.Lens.FieldOfView : 0f;
            bool shown = false;

            for (float t = 0f; t < TitleMoveTime + TitleHoldTime; t += Time.deltaTime)
            {
                if (!shown && t >= TitleMoveTime - TitleEarly)
                {
                    shown = true;
                    Title.Show();
                }

                if (TitleView != null)
                    Travel(from, fromRotation, fromFov, TitleView, TitleFieldOfView, Title.transform.position, t / TitleMoveTime);

                yield return null;
            }

            _whiteOut = true;
            HubFadeIn.PlayInNextScene();

            for (float t = 0f; t < WhiteOutTime; t += Time.deltaTime)
            {
                if (FlashGroup != null) FlashGroup.alpha = Smooth(t / WhiteOutTime);
                yield return null;
            }

            if (FlashGroup != null) FlashGroup.alpha = 1f;
            yield break;   // LevelManager loads the next level now
        }

        // no title: the normal exit. The camera comes back to the ball first if it went far away.
        if (reveal)
        {
            const float backTime = 1f;
            level.DelayNextLevel(backTime + 0.5f);
            Vector3 from = _cameraPosition;
            Quaternion fromRotation = _camera.transform.rotation;
            float fromFov = _camera.Lens.FieldOfView;

            for (float t = 0f; t < backTime; t += Time.deltaTime)
            {
                float k = Smooth(t / backTime);
                MoveCamera(Vector3.Lerp(from, closeView, k), Quaternion.Slerp(fromRotation, gameRotation, k), Mathf.Lerp(fromFov, gameFov, k));
                yield return null;
            }
        }

        _floating = false;
        _camera = null;

        if (ExitSequence != null)
            ExitSequence.Play(player);
        else
            level.HoldFinishPanel = false;
    }

    // The climax: the shell flies off, the true ball appears, the power is saved
    private void BreakFree(CC_ELEMENTO player, Vector3 point)
    {
        if (_ball != null)
        {
            if (Profile.BallMaterial != null) _ball.NoPowerMaterial = Profile.BallMaterial;
        }

        if (_effects != null) _effects.Break(point);
        Sfx.Play(SfxType.BlockBreak);

        if (GameSettings.Flashes) _flash = Profile.Flash;
        _shakeLeft = Profile.ShakeTime;

        Climax(player, point);                       // sound, burst, message, SAVE, and the element look if it is ticked
        if (_ball != null) _ball.RefreshSkin();      // always: this also takes the charge material off the ball

        OnClimax?.Invoke();
    }

    // The charge changes a COPY of the ball's material, only if the ball wears the broken shell
    private void BeginShellCharge()
    {
        if (_ball == null || _ball.BallRenderer == null) return;

        Material worn = _ball.BallRenderer.sharedMaterial;
        if (worn == null || !worn.HasProperty(ElectricId) || !worn.HasProperty(CrackWidthId)) return;

        _shell = new Material(worn);
        _shellStart = new Vector4(worn.GetFloat(ElectricId), worn.GetFloat(SputterOnId), worn.GetFloat(SputterSpeedId), worn.GetFloat(CrackWidthId));
        _shellCrack = worn.GetColor(CrackColorId);
        _shellCore = worn.GetFloat(CoreStrengthId);
        _ball.BallRenderer.sharedMaterial = _shell;
    }

    private Vector4 _shellStart;   // electricity, share of the time with power, sputter speed, crack width
    private Color _shellCrack;
    private float _shellCore;

    private void SetShellCharge(float k, float beat)
    {
        if (_shell == null) return;

        float full = k * k;
        _shell.SetFloat(ElectricId, Mathf.Lerp(_shellStart.x, 1f, k));
        _shell.SetFloat(SputterOnId, Mathf.Lerp(_shellStart.y, 1f, k));
        _shell.SetFloat(SputterSpeedId, Mathf.Lerp(_shellStart.z, 24f, k));
        _shell.SetFloat(CrackWidthId, Mathf.Lerp(_shellStart.w, Profile.CrackWidth, full));
        _shell.SetFloat(CoreStrengthId, Mathf.Lerp(_shellCore, 1f, k));
        _shell.SetColor(CrackColorId, Color.Lerp(_shellCrack, Profile.CrackColor, full * (0.6f + 0.4f * beat)));
    }

    // ------------------------------------------------------------------
    // THE BIG VERSION: every frame
    // ------------------------------------------------------------------
    private void Update()
    {
        if (_floating)
            PlaceBall(_floatPoint + Vector3.up * (Mathf.Sin(Time.time * 2.5f) * 0.12f));

        if (_flash > 0f && !_whiteOut)
        {
            _flash = Mathf.MoveTowards(_flash, 0f, Profile.Flash * Time.deltaTime / Mathf.Max(FlashTime, 0.01f));
            if (FlashGroup != null) FlashGroup.alpha = _flash;
        }
    }

    // Puts the middle of the VISIBLE ball at a point
    private void PlaceBall(Vector3 point)
    {
        _player.MoveBallCenterTo(point + _ballOffset);
    }

    // after BallVisuals, which puts the normal size back every frame
    private void LateUpdate()
    {
        if (_ballScale != 1f && _ball != null)
            _ball.BallMesh.localScale *= _ballScale;
    }

    // ------------------------------------------------------------------
    // THE BIG VERSION: camera
    // ------------------------------------------------------------------
    private void TakeCamera(CinemachineCamera gameCamera)
    {
        _camera = gameCamera;
        if (_camera == null) return;

        // no target = Cinemachine uses the position we give it
        _camera.Follow = null;
        _camera.LookAt = null;
        _cameraPosition = _camera.transform.position;
    }

    // ------------------------------------------------------------------
    // PROFILE BY POWER
    // ------------------------------------------------------------------
    private CeremonyProfile ProfileFor(PowerUpType power)
    {
        switch (power)
        {
            case PowerUpType.None: return BaseProfile;
            case PowerUpType.Fire: return FireProfile;
            case PowerUpType.Earth: return EarthProfile;
            case PowerUpType.Air: return AirProfile;
            case PowerUpType.Water: return WaterProfile;
            case PowerUpType.Aether: return AetherProfile;
            default: return null;
        }
    }

    private Material PortalMaterialFor(PowerUpType power)
    {
        switch (power)
        {
            case PowerUpType.None: return BasePortalMaterial;
            case PowerUpType.Fire: return FirePortalMaterial;
            case PowerUpType.Earth: return EarthPortalMaterial;
            case PowerUpType.Air: return AirPortalMaterial;
            case PowerUpType.Water: return WaterPortalMaterial;
            case PowerUpType.Aether: return AetherPortalMaterial;
            default: return null;
        }
    }

    private void ApplyPortalMaterial(Material material)
    {
        if (material == null || PortalRoot == null) return;

        foreach (Renderer r in PortalRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            r.sharedMaterial = material;
        }
    }

    // A boss level (scene name ending with _BOSS) with a ceremony that would play the short version,
    // or give the wall jump instead of an element: say it in the Console, once, at the scene start.
    private void WarnIfBossSetupLooksWrong()
    {
        string scene = gameObject.scene.name;
        if (!scene.EndsWith("_BOSS", System.StringComparison.OrdinalIgnoreCase)) return;

        if (Profile == null)
            Debug.LogWarning("PowerUnlockCeremony (" + scene + "): no Profile for Power " + Power + ". The SHORT ceremony will play " +
                             "(no slate, no light wave, no reveal). Set Profile, or fill the '" + Power + "' slot of Profile by power.", this);

        if (Power == PowerUpType.None)
            Debug.LogWarning("PowerUnlockCeremony (" + scene + "): Power is None. This boss saves the base WALL JUMP, not an element. " +
                             "Is that on purpose? (Fire boss = Fire, Earth boss = Earth...)", this);
    }

    // ------------------------------------------------------------------
    // AUTO FIT
    // ------------------------------------------------------------------
    // The box around every renderer under the Fit Roots (particles, trails and lines are left out).
    private bool MeasureLevel(out Bounds level)
    {
        level = new Bounds();
        bool has = false;

        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            if (System.Array.IndexOf(FitRoots, root.name) < 0) continue;

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(false))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

                if (!has) { level = r.bounds; has = true; }
                else level.Encapsulate(r.bounds);
            }
        }

        if (!has) Debug.LogWarning("PowerUnlockCeremony Auto Fit: nothing found under the Fit Roots. Reach and Reveal View stay as set.", this);
        return has;
    }

    // From the wave's start point to the farthest corner of the level, plus Wave Extra
    private float ReachFrom(Vector3 origin)
    {
        float far = 0f;
        Vector3 min = _level.min, max = _level.max;

        for (int i = 0; i < 4; i++)
        {
            Vector2 corner = new Vector2((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y);
            far = Mathf.Max(far, Vector2.Distance(corner, new Vector2(origin.x, origin.y)));
        }

        return far + WaveExtra;
    }

    // Puts the Reveal View straight in front of the level, far enough for the whole level (+ margin) to fit
    private void FitRevealView(float planeZ)
    {
        Camera view = Camera.main;
        float aspect = view != null ? view.aspect : 16f / 9f;
        float tan = Mathf.Tan(RevealFieldOfView * 0.5f * Mathf.Deg2Rad);

        float halfWidth = _level.extents.x + FitMargin;
        float halfHeight = _level.extents.y + FitMargin;
        float distance = Mathf.Max(halfHeight / tan, halfWidth / (tan * aspect));

        RevealView.SetPositionAndRotation(new Vector3(_level.center.x, _level.center.y, planeZ - distance), Quaternion.identity);

        if (view != null && distance > view.farClipPlane * 0.9f)
            Debug.LogWarning("PowerUnlockCeremony Auto Fit: the reveal camera is " + distance.ToString("0") + " units away, near or past the " +
                             "camera Far Clip (" + view.farClipPlane.ToString("0") + "). Raise Reveal Field Of View or the camera's Far Clip.", this);
    }

    // Editor preview: measures the level now and moves the Reveal View (and shows the Reach in the Console)
    [ContextMenu("Auto Fit Now")]
    private void AutoFitNow()
    {
        if (!MeasureLevel(out _level)) return;
        _hasLevel = true;

        Transform center = PortalCenter != null ? PortalCenter : (PortalRoot != null ? PortalRoot.transform : transform);
        Vector3 origin = center.position;

#if UNITY_EDITOR
        if (RevealView != null) UnityEditor.Undo.RecordObject(RevealView, "Auto Fit");
#endif
        if (RevealView != null) FitRevealView(origin.z);

        Debug.Log("PowerUnlockCeremony Auto Fit: level from X " + _level.min.x.ToString("0.#") + " to " + _level.max.x.ToString("0.#") +
                  ", Y " + _level.min.y.ToString("0.#") + " to " + _level.max.y.ToString("0.#") + ". Light wave Reach in game: about " +
                  ReachFrom(origin).ToString("0") + (RevealView != null ? ". Reveal View moved to " + RevealView.position : "") + ".", this);
    }

    private void MoveCamera(Vector3 position, Quaternion rotation, float fieldOfView)
    {
        if (_camera == null) return;

        _cameraPosition = position;

        if (_shakeLeft > 0f)
        {
            _shakeLeft -= Time.deltaTime;
            float k = Mathf.Clamp01(_shakeLeft / Profile.ShakeTime);
            float power = Profile.Shake * k * k;
            position += rotation * new Vector3(Mathf.PerlinNoise(Time.time * 28f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.time * 28f) - 0.5f, 0f) * (2f * power);
        }

        _camera.transform.SetPositionAndRotation(position, rotation);
        _camera.Lens.FieldOfView = fieldOfView;
    }

    // A long move that FEELS steady: each second the view grows by the same factor (not by the same distance),
    // otherwise a pull-back from 15 to 300 units would jump away at once.
    private void Travel(Vector3 from, Quaternion fromRotation, float fromFov, Transform view, float viewFov, Vector3 focus, float progress)
    {
        float k = Smooth(progress);
        Vector3 to = view.position;

        float ratio = Mathf.Max(Vector3.Distance(to, focus), 0.1f) / Mathf.Max(Vector3.Distance(from, focus), 0.1f);
        float move = Mathf.Abs(ratio - 1f) < 0.05f ? k : (Mathf.Pow(ratio, k) - 1f) / (ratio - 1f);

        MoveCamera(Vector3.Lerp(from, to, move), Quaternion.Slerp(fromRotation, view.rotation, k), Mathf.Lerp(fromFov, viewFov, k));
    }

    // ------------------------------------------------------------------
    // THE SIMPLE VERSION (no Profile)
    // ------------------------------------------------------------------

    private IEnumerator Run(CC_ELEMENTO player)
    {
        LevelManager level = LevelManager.Instance;

        // 1) the level is done: no deaths, the clock stops, the controller handles the "finished" state
        if (!level.CompleteLevel())
        {
            _started = false;   // dead or already finished: try again next time
            yield break;
        }

        float total = GlideTime + AwakenTime + ClimaxTime + HoldTime;

        // the finish panel and the next level wait for the ceremony
        level.HoldFinishPanel = true;
        level.DelayNextLevel(total + 0.5f);

        player.BeginScriptedExit();

        Transform center = PortalCenter != null ? PortalCenter : (PortalRoot != null ? PortalRoot.transform : transform);
        Vector3 startPos = player.BallCenterPosition;
        Vector3 target = new Vector3(center.position.x + HoverOffset.x, center.position.y + HoverOffset.y, startPos.z);

        CinemachinePositionComposer composer = player.PlayerCamera != null
            ? player.PlayerCamera.GetComponent<CinemachinePositionComposer>()
            : null;
        float startDistance = composer != null ? composer.CameraDistance : 0f;

        bool awakened = false;
        bool climaxed = false;
        float t = 0f;

        while (t < total)
        {
            t += Time.deltaTime;

            // the ball: glide to the portal, then float
            if (t < GlideTime)
            {
                float k = Smooth(t / Mathf.Max(GlideTime, 0.01f));
                player.MoveBallCenterTo(Vector3.Lerp(startPos, target, k));
            }
            else
            {
                player.MoveBallCenterTo(target + Vector3.up * (Mathf.Sin(t * 5f) * 0.08f));
            }

            // 3) the portal wakes up
            if (!awakened && t >= GlideTime)
            {
                awakened = true;

                if (PortalRoot != null)
                {
                    PortalRoot.transform.localScale = _portalScale * 0.01f;
                    PortalRoot.SetActive(true);
                }

                Sfx.Play(SfxType.GateCross);
            }

            if (awakened && PortalRoot != null)
            {
                float grow = Smooth((t - GlideTime) / Mathf.Max(AwakenTime, 0.01f));
                PortalRoot.transform.localScale = _portalScale * Mathf.Max(grow, 0.01f);
            }

            // 4) the climax
            if (!climaxed && t >= GlideTime + AwakenTime)
            {
                climaxed = true;
                Climax(player, center.position);
            }

            // the camera pushes in slowly during the whole ceremony
            if (composer != null)
                composer.CameraDistance = Mathf.Lerp(startDistance, startDistance - CameraZoomIn, Smooth(t / total));

            // the flash fades out after the climax
            if (FlashGroup != null && climaxed)
            {
                float since = t - (GlideTime + AwakenTime);
                FlashGroup.alpha = 1f - Mathf.Clamp01(since / Mathf.Max(FlashTime, 0.01f));
            }

            yield return null;
        }

        if (FlashGroup != null)
            FlashGroup.alpha = 0f;

        // 5) the normal exit: dive into the End Portal, panel, next level
        if (ExitSequence != null)
            ExitSequence.Play(player);
        else
            level.HoldFinishPanel = false;
    }

    private void Climax(CC_ELEMENTO player, Vector3 portalPosition)
    {
        Sfx.Play(SfxType.CeremonyClimax);
        Vfx.PlayTinted(VfxType.PowerUpCollect, portalPosition, Quaternion.identity, Power);

        if (ShowElementLook)
            player.SetPower(Power);

        if (!string.IsNullOrEmpty(Message))
            CabinetMenu.Toast(Message);

        if (FlashGroup != null && GameSettings.Flashes && Profile == null)   // the big version flashes by itself
            FlashGroup.alpha = 1f;

        // save it (nothing is saved in Free mode)
        bool ranked = LevelLoadout.Instance == null || !LevelLoadout.Instance.IsFreeMode;

        if (!ranked) return;

        PowerSave.Unlock(Power);   // None gives no element: it is ignored there

        if (Power == PowerUpType.None)
            ElectricitySave.Unlock();   // the base electricity = wall jump, kept forever

        if (!string.IsNullOrEmpty(HubLockToOpen))
        {
            SaveFile.SetInt("HubOpen_" + HubLockToOpen, 1);   // the same key HubLock reads
            SaveFile.Save();
        }
    }

    private static float Smooth(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    private void OnDrawGizmos()
    {
        BoxCollider box = GetComponent<BoxCollider>();

        if (box != null)
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.6f);
            Gizmos.DrawWireCube(box.center, box.size);
            Gizmos.matrix = Matrix4x4.identity;
        }

        Transform c = PortalCenter != null ? PortalCenter : (PortalRoot != null ? PortalRoot.transform : null);

        if (c != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(c.position + (Vector3)HoverOffset, 0.5f);
        }
    }

    // select the ceremony to see what the two far cameras see
    private void OnDrawGizmosSelected()
    {
        DrawView(RevealView, RevealFieldOfView, Color.cyan, 60f);
        DrawView(TitleView, TitleFieldOfView, Color.white, 60f);
    }

    private static void DrawView(Transform view, float fieldOfView, Color color, float length)
    {
        if (view == null) return;

        // the Player Camera is a "physical" camera: its field of view is the height of a 21.95 x 16 sensor, fitted on the WIDTH of the screen
        float halfWidth = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * 21.95f / 16f;
        float seen = 2f * Mathf.Atan(halfWidth * 9f / 16f) * Mathf.Rad2Deg;

        Gizmos.matrix = Matrix4x4.TRS(view.position, view.rotation, Vector3.one);
        Gizmos.color = color;
        Gizmos.DrawFrustum(Vector3.zero, seen, length, 1f, 16f / 9f);
        Gizmos.matrix = Matrix4x4.identity;
    }
}