using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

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
// SETUP: this object needs a Box Collider (Is Trigger). It is a scene object, so its links to scene objects are safe.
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

    private bool _started;
    private Vector3 _portalScale = Vector3.one;

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    private void Awake()
    {
        if (PortalRoot != null)
        {
            _portalScale = PortalRoot.transform.localScale;
            PortalRoot.SetActive(false);
        }

        if (FlashGroup != null)
            FlashGroup.alpha = 0f;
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
        StartCoroutine(Run(player));
    }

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
        Sfx.Play(SfxType.PowerUp);
        Vfx.PlayTinted(VfxType.PowerUpCollect, portalPosition, Quaternion.identity, Power);

        if (ShowElementLook)
            player.SetPower(Power);

        if (!string.IsNullOrEmpty(Message))
            CabinetMenu.Toast(Message);

        if (FlashGroup != null && GameSettings.Flashes)
            FlashGroup.alpha = 1f;

        // save it (nothing is saved in Free mode)
        bool ranked = LevelLoadout.Instance == null || !LevelLoadout.Instance.IsFreeMode;

        if (!ranked) return;

        PowerSave.Unlock(Power);   // None gives no element: it is ignored there

        if (Power == PowerUpType.None)
            ElectricitySave.Unlock();   // the base electricity = wall jump, kept forever

        if (!string.IsNullOrEmpty(HubLockToOpen))
        {
            PlayerPrefs.SetInt("HubOpen_" + HubLockToOpen, 1);   // the same key HubLock reads
            PlayerPrefs.Save();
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
}
