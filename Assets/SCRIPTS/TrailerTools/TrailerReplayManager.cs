#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using KinematicCharacterController;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Elemento.TrailerTools
{
    [Serializable]
    public struct ReplayFrame
    {
        public Vector2 position;
        public Vector2 velocity;
        public Vector2 move;
        public bool jumpHeld;
        public bool jumpPressed;
        public bool dashHeld;
        public bool dashPressed;
        public bool groundPoundHeld;
        public bool groundPoundPressed;
        public bool runHeld;
        public bool runPressed;
        public bool gravityFlipHeld;
        public bool gravityFlipPressed;
        public bool glideHeld;
        public bool glidePressed;
        public bool clockRunning;

        // 3D & Camera fields for In-Place Clip Mode
        public Vector3 position3D;
        public Quaternion rotation;
        public Vector3 velocity3D;
        public bool hasCameraPose;
        public Vector3 camPosition;
        public Quaternion camRotation;
        public float camFov;
        public bool hasOrbitAxes;
        public float orbitHoriz;
        public float orbitVert;
    }

    [Serializable]
    public struct ReplaySnapshot
    {
        public bool valid;
        public Vector3 position3D;
        public Quaternion rotation;
        public Vector3 velocity3D;
        public int currentPower;
        public bool hasRunElectricity;
        public bool isGravityFlipped;
        public bool hasCameraPose;
        public Vector3 camPosition;
        public Quaternion camRotation;
        public float camFov;
        public bool hasOrbitAxes;
        public float orbitHoriz;
        public float orbitVert;
    }

    public struct ReplayClipInfo
    {
        public string sceneName;
        public string suffix;
        public string clipName;
        public string filePath;
        public float durationSeconds;
        public bool hasPlayer;
        public float clipStartTime;
        public float clipDuration;
    }

    public enum TimedClipPlaybackPhase
    {
        None = 0,
        WaitingStartTime = 1,
        RecordingWindow = 2,
        Finished = 3
    }

    public enum ReplayUiActionType
    {
        NavigateUp = 0,
        NavigateDown = 1,
        NavigateLeft = 2,
        NavigateRight = 3,
        Submit = 4,
        Cancel = 5
    }

    [Serializable]
    public struct ReplayUiEvent
    {
        public float UnscaledTime;
        public ReplayUiActionType ActionType;
        public string SelectedObjectName;
    }

    [Serializable]
    public class ReplayFileData
    {
        public string sceneName;
        public int slot;
        public float fixedDeltaTime;
        public int frameCount;
        public float durationSeconds;
        public bool isInPlaceClip;
        public string clipName;
        public bool HasPlayer = true;
        public float ClipStartTime = 0f;
        public float ClipDuration = 0f;
        public ReplaySnapshot startSnapshot;
        public ReplayFrame[] frames;
        public ReplayUiEvent[] UiEvents;
    }

    /// <summary>
    /// Auto-bootstrapped hybrid replay recorder and playback driver for trailer capture.
    /// Runs before KinematicCharacterSystem (-100) so replay inputs feed the active physics tick directly.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class TrailerReplayManager : MonoBehaviour
    {
        private const string ReplayFolderName = "TrailerReplays";
        private static readonly WaitForFixedUpdate WaitForEndOfFixedUpdate = new WaitForFixedUpdate();

        public static TrailerReplayManager Instance { get; private set; }
        public static event Action OnReplayFinished;

        public static int PendingRecordSlot { get; private set; }
        public static bool IsReplaying { get; private set; }
        public static bool IsInPlaceClipPlaying { get; private set; }
        public static bool IsPlayerlessClipPlaying { get; private set; }
        public static bool EndedBySceneTransition { get; private set; }
        public static TimedClipPlaybackPhase PlayerlessClipPhase { get; private set; }
        public static float PlayerlessClipRemainingSeconds { get; private set; }
        public static float CurrentPlaybackClipDuration => Instance != null ? Instance._playbackClipDuration : 0f;
        public static int PlaybackFrameIndex => Instance != null ? Instance._playbackIndex : 0;
        public static int PlaybackFrameCount => Instance != null && Instance._playbackFrames != null ? Instance._playbackFrames.Length : 0;
        public static int PlaybackUiIndex => Instance != null ? Instance._playbackUiIndex : 0;
        public static int PlaybackUiCount => Instance != null && Instance._playbackUiEvents != null ? Instance._playbackUiEvents.Length : 0;
        public static Vector2 MoveInput { get; private set; }
        public static bool JumpHeld { get; private set; }
        public static bool RunHeld { get; private set; }
        public static bool GlideHeld { get; private set; }

        [Header("Hotkeys (F5/F6: Arm S1/S2 | Shift+F5/F6: Replay S1/S2 | F7: Clip Rec/Stop | Shift+F7: Replay Clip | F8: Cancel/Stop | Shift+F8: Clear Level Records)")]
        [SerializeField] private bool EnableHotkeys = true;
        [SerializeField] private Key ClearPrefsKey = Key.F8;
        [SerializeField] private Key CancelStopKey = Key.F8;
        [SerializeField] private Key Slot1Key = Key.F5;
        [SerializeField] private Key Slot2Key = Key.F6;
        [SerializeField] private Key ClipModeKey = Key.F7;

        [Header("Playback & Feedback")]
        [SerializeField] [Min(0.0001f)] private float DriftSnapThreshold = 0.02f;
        [SerializeField] [Min(0.5f)] private float ToastDuration = 2.5f;

        private static bool s_PendingReplayActive;
        private static string s_PendingReplayScene;
        private static int s_PendingReplaySlot = 1;
        private static readonly Dictionary<string, string> s_LastClipPathByScene = new Dictionary<string, string>(StringComparer.Ordinal);
        private static string s_OverwriteClipPath;
        private static string s_OverwriteClipScene;
        private static string s_OverwriteClipDisplayName;

        private static bool s_BatchArmed;
        private static bool s_PendingJumpPressed;
        private static bool s_PendingDashPressed;
        private static bool s_PendingGroundPoundPressed;
        private static bool s_PendingFlipPressed;

        private readonly List<ReplayFrame> _recordedFrames = new List<ReplayFrame>(4096);
        private readonly List<ReplayUiEvent> _recordedUiEvents = new List<ReplayUiEvent>(128);
        private const float UiRepeatInitialDelay = 0.45f;
        private const float UiRepeatInterval = 0.15f;
        private const float UiStickDeadzone = 0.5f;

        private float _recordingUnscaledElapsed;
        private ReplayUiActionType? _heldUiDirection;
        private float _nextUiDirectionRepeatRealtime;

        private ReplayUiEvent[] _playbackUiEvents;
        private int _playbackUiIndex;
        private float _playbackUiUnscaledElapsed;

        private Key _virtualKeyHeld = Key.None;
        private int _virtualKeyFramesRemaining;
        private bool _releaseVirtualKeyInLateUpdate;

        private CC_ELEMENTO _player;
        private KinematicCharacterMotor _motor;
        private CinemachineBrain _brain;
        private Camera _renderCamera;
        private CinemachineOrbitalFollow _orbitalFollow;
        private RespawnManager _respawnManager;
        private LevelManager _levelManager;
        private string _recordingSceneName;
        private float _recordedFixedDeltaTime = 0.02f;
        private int _lastObservedAttempts;
        private bool _searchedSceneReferences;
        private bool _waitingForRespawn;
        private bool _isRecording;
        private bool _clipRecordingActive;
        private bool _clipHasPlayer = true;
        private string _clipOriginSceneName;
        private float _clipStartLevelTime;
        private float _clipPlayerlessElapsed;
        private ReplaySnapshot _clipStartSnapshot;
        private bool _reloadingScene;
        private bool _winObservedInScene;
        private bool _winHandledForAttempt;

        private bool _latchedJumpPressed;
        private bool _latchedDashPressed;
        private bool _latchedGroundPoundPressed;
        private bool _latchedFlipPressed;
        private bool _latchedRunPressed;
        private bool _latchedGlidePressed;

        private ReplayFrame[] _playbackFrames;
        private int _playbackIndex;
        private float _playbackClipDuration;
        private bool _playbackActive;
        private bool _playbackIsInPlaceClip;
        private bool _playbackIsPlayerlessClip;
        private string _playbackOriginSceneName;
        private float _timedClipStartTime;
        private float _timedClipDuration;
        private float _timedClipRemaining;
        private bool _holdNeutralAfterFinish;
        private bool _hasActiveFrame;
        private ReplayFrame _activeFrame;

        private CinemachineBrain _overriddenBrain;
        private bool _brainWasEnabled;
        private CinemachineVirtualCameraBase _overriddenVcam;
        private bool _cameraOverrideActive;
        private bool _hasPrevCamPose;
        private Vector3 _prevCamPos;
        private Quaternion _prevCamRot = Quaternion.identity;
        private float _prevCamFov = 60f;
        private bool _hasCurrCamPose;
        private Vector3 _currCamPos;
        private Quaternion _currCamRot = Quaternion.identity;
        private float _currCamFov = 60f;
        private float _lastCamFixedTime;

        private string _toastText;
        private float _toastUntilRealtime;
        private GUIContent _toastContent;
        private int _cachedBadgeSlot = -1;
        private GUIContent _badgeContent;
        private int _cachedClipBadgeTenths = -1;
        private bool _cachedClipBadgeHasOverwrite;
        private string _cachedClipBadgeOverwriteName;
        private GUIContent _clipBadgeContent;
        private string _cachedOverwriteTargetName;
        private GUIContent _overwriteBadgeContent;
        private GUIStyle _toastStyle;
        private GUIStyle _recBadgeStyle;
        private GUIStyle _targetBadgeStyle;
        private Texture2D _recBadgeBgTexture;
        private Coroutine _endOfFixedCoroutine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (!Application.isPlaying)
                return;

            EnsureInstance();
        }

        public static TrailerReplayManager EnsureInstance()
        {
            if (!Application.isPlaying)
                return null;

            if (Instance != null)
                return Instance;

            GameObject go = new GameObject("[TrailerReplayManager]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<TrailerReplayManager>();
            return Instance;
        }

        public static string ReplayDirectory => Path.Combine(Application.streamingAssetsPath, ReplayFolderName);

        public static string GetReplayPath(string sceneName, int slot = 1)
        {
            string safeScene = string.IsNullOrEmpty(sceneName) ? "UnknownScene" : sceneName;
            return Path.Combine(ReplayDirectory, string.Format(CultureInfo.InvariantCulture, "{0}_slot{1}.json", safeScene, slot));
        }

        public static bool HasReplay(string sceneName, int slot = 1)
        {
            if (string.IsNullOrEmpty(sceneName))
                return false;

            return File.Exists(GetReplayPath(sceneName, slot));
        }

        public static float GetReplayDuration(string sceneName, int slot = 1)
        {
            if (!TryLoadReplay(sceneName, slot, out ReplayFileData data))
                return 0f;

            return data.durationSeconds;
        }

        public static float GetReplayDurationFromFile(string filePath)
        {
            if (!TryLoadReplayFromFile(filePath, out ReplayFileData data))
                return 0f;

            if (data.durationSeconds > 0f)
                return data.durationSeconds;

            return data.frames != null ? data.frames.Length * Mathf.Max(0.0001f, data.fixedDeltaTime) : 0f;
        }

        public static string SanitizeClipSuffix(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            char[] invalidChars = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder(raw.Length);
            bool lastWasUnderscore = false;
            string trimmed = raw.Trim();

            for (int i = 0; i < trimmed.Length; i++)
            {
                char ch = trimmed[i];
                bool invalid = char.IsWhiteSpace(ch) || ch == '.' || ch == '/' || ch == '\\' || ch == '|' || ch == ':' || ch == ';';
                if (!invalid)
                {
                    for (int k = 0; k < invalidChars.Length; k++)
                    {
                        if (ch == invalidChars[k])
                        {
                            invalid = true;
                            break;
                        }
                    }
                }

                if (invalid)
                {
                    if (!lastWasUnderscore && sb.Length > 0)
                    {
                        sb.Append('_');
                        lastWasUnderscore = true;
                    }
                }
                else
                {
                    sb.Append(ch);
                    lastWasUnderscore = ch == '_';
                }
            }

            return sb.ToString().Trim('_');
        }

        public static string GetNextClipPath(string sceneName, out string clipDisplayName)
        {
            string safeScene = string.IsNullOrEmpty(sceneName) ? "UnknownScene" : sceneName;
            string dir = ReplayDirectory;
            int maxNum = 0;

            if (Directory.Exists(dir))
            {
                string prefix = safeScene + "_clip_";
                string[] files = Directory.GetFiles(dir, prefix + "*.json");
                for (int i = 0; i < files.Length; i++)
                {
                    string fileName = Path.GetFileNameWithoutExtension(files[i]);
                    if (!fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string suffix = fileName.Substring(prefix.Length);
                    if (int.TryParse(suffix, NumberStyles.Integer, CultureInfo.InvariantCulture, out int num) && num > maxNum)
                        maxNum = num;
                }
            }

            int nextNum = maxNum + 1;
            string nextSuffix = nextNum.ToString("D2", CultureInfo.InvariantCulture);
            string candidate = Path.Combine(dir, string.Format(CultureInfo.InvariantCulture, "{0}_clip_{1}.json", safeScene, nextSuffix));
            while (File.Exists(candidate))
            {
                nextNum++;
                nextSuffix = nextNum.ToString("D2", CultureInfo.InvariantCulture);
                candidate = Path.Combine(dir, string.Format(CultureInfo.InvariantCulture, "{0}_clip_{1}.json", safeScene, nextSuffix));
            }

            clipDisplayName = "clip_" + nextSuffix;
            return candidate;
        }

        public static List<ReplayClipInfo> GetClipFiles(string sceneName)
        {
            List<ReplayClipInfo> results = new List<ReplayClipInfo>();
            if (string.IsNullOrEmpty(sceneName) || !Directory.Exists(ReplayDirectory))
                return results;

            string prefix = sceneName + "_clip_";
            string[] files = Directory.GetFiles(ReplayDirectory, prefix + "*.json");
            for (int i = 0; i < files.Length; i++)
            {
                string filePath = files[i];
                string baseName = Path.GetFileNameWithoutExtension(filePath);
                if (!baseName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    continue;

                string suffix = baseName.Substring(prefix.Length);
                if (string.IsNullOrEmpty(suffix))
                    continue;

                float duration = GetReplayDurationFromFile(filePath);
                TryLoadReplayFromFile(filePath, out ReplayFileData fileMeta);
                bool clipHasPlayer = fileMeta == null || fileMeta.HasPlayer;
                float startTime = fileMeta != null ? Mathf.Max(0f, fileMeta.ClipStartTime) : 0f;
                float resolvedClipDuration = fileMeta != null && fileMeta.ClipDuration > 0f ? fileMeta.ClipDuration : duration;
                float clipDur = !clipHasPlayer
                    ? Mathf.Max(0.1f, resolvedClipDuration)
                    : resolvedClipDuration;

                results.Add(new ReplayClipInfo
                {
                    sceneName = sceneName,
                    suffix = suffix,
                    clipName = "clip_" + suffix,
                    filePath = filePath,
                    durationSeconds = duration,
                    hasPlayer = clipHasPlayer,
                    clipStartTime = startTime,
                    clipDuration = clipDur
                });
            }

            results.Sort((a, b) =>
            {
                bool aNum = int.TryParse(a.suffix, NumberStyles.Integer, CultureInfo.InvariantCulture, out int aIdx);
                bool bNum = int.TryParse(b.suffix, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bIdx);
                if (aNum && bNum)
                    return aIdx.CompareTo(bIdx);
                if (aNum != bNum)
                    return aNum ? -1 : 1;
                return string.Compare(a.suffix, b.suffix, StringComparison.OrdinalIgnoreCase);
            });

            return results;
        }

        public static bool TryGetLatestClipPath(string sceneName, out string filePath)
        {
            filePath = null;
            if (string.IsNullOrEmpty(sceneName))
                return false;

            if (s_LastClipPathByScene.TryGetValue(sceneName, out string remembered) && File.Exists(remembered))
            {
                filePath = remembered;
                return true;
            }

            List<ReplayClipInfo> clips = GetClipFiles(sceneName);
            if (clips.Count == 0)
                return false;

            DateTime bestTime = DateTime.MinValue;
            for (int i = 0; i < clips.Count; i++)
            {
                DateTime writeTime = File.GetLastWriteTimeUtc(clips[i].filePath);
                if (writeTime > bestTime)
                {
                    bestTime = writeTime;
                    filePath = clips[i].filePath;
                }
            }

            return !string.IsNullOrEmpty(filePath);
        }

        public static bool TryUpdateClipNameInFile(string filePath, string newClipDisplayName)
        {
            if (!TryLoadReplayFromFile(filePath, out ReplayFileData data))
                return false;

            data.isInPlaceClip = true;
            data.clipName = newClipDisplayName;
            File.WriteAllText(filePath, JsonUtility.ToJson(data, false));
            return true;
        }

        public static string CreateTimedClipFile(string sceneName, float clipStartTime = 0f, float clipDuration = 10f)
        {
            string resolvedScene = string.IsNullOrEmpty(sceneName) ? "UnknownScene" : sceneName;
            string path = GetNextClipPath(resolvedScene, out string clipName);
            float clampedStart = Mathf.Max(0f, clipStartTime);
            float clampedDur = Mathf.Max(0.1f, clipDuration);

            ReplayFileData fileData = new ReplayFileData
            {
                sceneName = resolvedScene,
                slot = 0,
                fixedDeltaTime = Time.fixedDeltaTime,
                frameCount = 0,
                durationSeconds = clampedDur,
                isInPlaceClip = true,
                clipName = clipName,
                HasPlayer = false,
                ClipStartTime = clampedStart,
                ClipDuration = clampedDur,
                frames = Array.Empty<ReplayFrame>()
            };

            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllText(path, JsonUtility.ToJson(fileData, false));
            return path;
        }

        public static bool TryUpdateTimedClipTiming(string filePath, float clipStartTime, float clipDuration)
        {
            if (!TryLoadReplayFromFile(filePath, out ReplayFileData data))
                return false;

            data.isInPlaceClip = true;
            data.HasPlayer = false;
            data.ClipStartTime = Mathf.Max(0f, clipStartTime);
            data.ClipDuration = Mathf.Max(0.1f, clipDuration);
            data.durationSeconds = data.ClipDuration;
            if (data.frames == null)
                data.frames = Array.Empty<ReplayFrame>();

            File.WriteAllText(filePath, JsonUtility.ToJson(data, false));
            return true;
        }

        public static bool ConsumeJumpPressed()
        {
            if (!s_PendingJumpPressed) return false;
            s_PendingJumpPressed = false;
            return true;
        }

        public static bool ConsumeDashPressed()
        {
            if (!s_PendingDashPressed) return false;
            s_PendingDashPressed = false;
            return true;
        }

        public static bool ConsumeGroundPoundPressed()
        {
            if (!s_PendingGroundPoundPressed) return false;
            s_PendingGroundPoundPressed = false;
            return true;
        }

        public static bool ConsumeFlipPressed()
        {
            if (!s_PendingFlipPressed) return false;
            s_PendingFlipPressed = false;
            return true;
        }

        /// <summary>
        /// Arms batch-controlled pre-roll mode so the player holds still with neutral inputs before recording begins.
        /// Safe to call outside Play Mode (sets static state only; instance creation waits for Play Mode).
        /// </summary>
        public static void ArmBatchWait()
        {
            s_BatchArmed = true;
            s_PendingReplayActive = false;
            PendingRecordSlot = 0;
            EndedBySceneTransition = false;

            if (!Application.isPlaying)
                return;

            TrailerReplayManager instance = EnsureInstance();
            if (instance != null)
                instance.EnterNeutralHoldState();
        }

        /// <summary>
        /// Starts playback from disk during an Editor batch capture session.
        /// </summary>
        public static bool BeginBatchReplay(string sceneName, int slot = 1, bool holdNeutralAfterFinish = true)
        {
            s_BatchArmed = true;
            PendingRecordSlot = 0;
            EndedBySceneTransition = false;

            if (!Application.isPlaying)
                return false;

            TrailerReplayManager instance = EnsureInstance();
            if (instance == null)
            {
                OnReplayFinished?.Invoke();
                return false;
            }

            instance.RefreshSceneReferences();

            if (!instance.StartPlaybackFromDisk(sceneName, slot, holdNeutralAfterFinish))
            {
                OnReplayFinished?.Invoke();
                return false;
            }

            return true;
        }

        /// <summary>
        /// Starts playback of an explicit in-place clip JSON file during an Editor batch capture session without reloading the scene.
        /// </summary>
        public static bool BeginBatchClipReplay(string clipFilePath, bool holdNeutralAfterFinish = true)
        {
            s_BatchArmed = true;
            PendingRecordSlot = 0;
            EndedBySceneTransition = false;

            if (!Application.isPlaying || string.IsNullOrEmpty(clipFilePath) || !File.Exists(clipFilePath))
                return false;

            TrailerReplayManager instance = EnsureInstance();
            if (instance == null)
            {
                OnReplayFinished?.Invoke();
                return false;
            }

            instance.RefreshSceneReferences();

            if (!instance.StartClipPlaybackFromFile(clipFilePath, holdNeutralAfterFinish))
            {
                OnReplayFinished?.Invoke();
                return false;
            }

            return true;
        }

        /// <summary>
        /// Resets the playerless timed capture countdown when Unity Recorder begins capturing frames cleanly.
        /// </summary>
        public static void BeginTimedCaptureCountdown()
        {
            if (Instance == null || !Instance._playbackIsPlayerlessClip || !Instance._playbackActive)
                return;

            PlayerlessClipPhase = TimedClipPlaybackPhase.RecordingWindow;
            Instance._timedClipRemaining = Instance._timedClipDuration;
            PlayerlessClipRemainingSeconds = Instance._timedClipRemaining;
            Instance._playbackUiIndex = 0;
            Instance._playbackUiUnscaledElapsed = 0f;
            Instance.FlushVirtualKeyRelease();
        }

        public static bool HasOverwriteTarget => !string.IsNullOrEmpty(s_OverwriteClipPath);

        public static void ClearClipOverwriteTarget()
        {
            s_OverwriteClipPath = null;
            s_OverwriteClipScene = null;
            s_OverwriteClipDisplayName = null;
        }

        /// <summary>
        /// Immediately plays a specific clip file inside Play Mode without batch locking or starting Unity Recorder.
        /// </summary>
        public static bool StartSingleClipPreview(string clipFilePath)
        {
            if (!Application.isPlaying || string.IsNullOrEmpty(clipFilePath) || !File.Exists(clipFilePath))
                return false;

            ClearBatchMode();
            ClearClipOverwriteTarget();
            EndedBySceneTransition = false;

            TrailerReplayManager instance = EnsureInstance();
            if (instance == null)
                return false;

            instance.RefreshSceneReferences();
            if (instance.StartClipPlaybackFromFile(clipFilePath, holdNeutralAfterFinish: false))
            {
                string fileName = Path.GetFileNameWithoutExtension(clipFilePath);
                instance.ShowToast(string.Format(CultureInfo.InvariantCulture, "Previewing clip: {0}", fileName));
                return true;
            }

            return false;
        }

        /// <summary>
        /// Arms an existing clip file so the next F7 recording saves directly over it instead of allocating a new _clip_NN file.
        /// </summary>
        public static void ArmClipOverwriteTarget(string clipFilePath, string sceneName = null, string clipDisplayName = null)
        {
            if (!Application.isPlaying || string.IsNullOrEmpty(clipFilePath))
                return;

            ClearBatchMode();

            string resolvedScene = sceneName;
            string resolvedClipName = clipDisplayName;
            if (string.IsNullOrEmpty(resolvedScene) || string.IsNullOrEmpty(resolvedClipName))
            {
                if (TryLoadReplayFromFile(clipFilePath, out ReplayFileData existing))
                {
                    if (string.IsNullOrEmpty(resolvedScene))
                        resolvedScene = existing.sceneName;
                    if (string.IsNullOrEmpty(resolvedClipName))
                        resolvedClipName = existing.clipName;
                }
            }

            if (string.IsNullOrEmpty(resolvedScene))
                resolvedScene = SceneManager.GetActiveScene().name;

            if (string.IsNullOrEmpty(resolvedClipName))
                resolvedClipName = ExtractClipDisplayName(resolvedScene, clipFilePath);

            s_OverwriteClipPath = clipFilePath;
            s_OverwriteClipScene = resolvedScene;
            s_OverwriteClipDisplayName = resolvedClipName;

            TrailerReplayManager instance = EnsureInstance();
            if (instance != null)
            {
                instance.RefreshSceneReferences();
                instance._cachedOverwriteTargetName = null;
                instance.ShowToast(string.Format(CultureInfo.InvariantCulture, "Target armed: {0} — press F7", resolvedClipName));
            }
        }

        private static string ExtractClipDisplayName(string sceneName, string clipFilePath)
        {
            string baseName = Path.GetFileNameWithoutExtension(clipFilePath);
            string scenePrefix = string.IsNullOrEmpty(sceneName) ? string.Empty : sceneName + "_";
            if (!string.IsNullOrEmpty(scenePrefix) && baseName.StartsWith(scenePrefix, StringComparison.OrdinalIgnoreCase))
                return baseName.Substring(scenePrefix.Length);
            return baseName;
        }

        /// <summary>
        /// Releases batch replay lock when the batch session stops or finishes.
        /// </summary>
        public static void ClearBatchMode()
        {
            s_BatchArmed = false;
            s_PendingReplayActive = false;
            PendingRecordSlot = 0;
            EndedBySceneTransition = false;
            IsInPlaceClipPlaying = false;
            IsPlayerlessClipPlaying = false;
            PlayerlessClipPhase = TimedClipPlaybackPhase.None;
            PlayerlessClipRemainingSeconds = 0f;
            ResetStaticInputs();

            if (Instance != null)
            {
                Instance.FlushVirtualKeyRelease();
                Instance.RestoreCameraControlAfterClip();
                Instance._clipRecordingActive = false;
                Instance._clipHasPlayer = true;
                Instance._playbackActive = false;
                Instance._playbackIsInPlaceClip = false;
                Instance._playbackIsPlayerlessClip = false;
                Instance._playbackOriginSceneName = null;
                Instance._holdNeutralAfterFinish = false;
                Instance._hasActiveFrame = false;
                Instance._playbackFrames = null;
                Instance._playbackUiEvents = null;
                Instance._playbackUiIndex = 0;
                Instance._playbackUiUnscaledElapsed = 0f;
            }
        }

        private static void ResetStaticInputs()
        {
            IsReplaying = false;
            MoveInput = Vector2.zero;
            JumpHeld = false;
            RunHeld = false;
            GlideHeld = false;
            s_PendingJumpPressed = false;
            s_PendingDashPressed = false;
            s_PendingGroundPoundPressed = false;
            s_PendingFlipPressed = false;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
            SceneManager.activeSceneChanged += HandleActiveSceneChanged;
            if (_endOfFixedCoroutine == null)
                _endOfFixedCoroutine = StartCoroutine(EndOfFixedUpdateLoop());

            // RuntimeInitializeOnLoadMethod(AfterSceneLoad) attaches after initial sceneLoaded already fired.
            OnSceneReady(SceneManager.GetActiveScene());
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
            if (_endOfFixedCoroutine != null)
            {
                StopCoroutine(_endOfFixedCoroutine);
                _endOfFixedCoroutine = null;
            }

            FlushVirtualKeyRelease();
            RestoreCameraControlAfterClip();

            if (Instance == this)
            {
                IsInPlaceClipPlaying = false;
                IsPlayerlessClipPlaying = false;
                EndedBySceneTransition = false;
                PlayerlessClipPhase = TimedClipPlaybackPhase.None;
                PlayerlessClipRemainingSeconds = 0f;
                ResetStaticInputs();
            }
        }

        private void OnDestroy()
        {
            FlushVirtualKeyRelease();
            FlushArmedAutoSaveIfPending(_recordingSceneName);
            RestoreCameraControlAfterClip();

            if (_recBadgeBgTexture != null)
            {
                Destroy(_recBadgeBgTexture);
                _recBadgeBgTexture = null;
            }

            if (Instance == this)
            {
                PendingRecordSlot = 0;
                ClearClipOverwriteTarget();
                IsInPlaceClipPlaying = false;
                IsPlayerlessClipPlaying = false;
                EndedBySceneTransition = false;
                PlayerlessClipPhase = TimedClipPlaybackPhase.None;
                PlayerlessClipRemainingSeconds = 0f;
                Instance = null;
            }
        }

        private void OnApplicationQuit()
        {
            FlushVirtualKeyRelease();
            FlushInPlaceClipOnPlayModeExit();

            PendingRecordSlot = 0;
            ClearClipOverwriteTarget();
            s_PendingReplayActive = false;
            IsInPlaceClipPlaying = false;
            IsPlayerlessClipPlaying = false;
            EndedBySceneTransition = false;
            PlayerlessClipPhase = TimedClipPlaybackPhase.None;
            PlayerlessClipRemainingSeconds = 0f;
            ResetStaticInputs();
        }

        private void HandleSceneUnloaded(Scene unloadedScene)
        {
            // Fallback: if the scene unloads immediately after End_Portal contact, save before losing the buffer.
            FlushArmedAutoSaveIfPending(unloadedScene.name);
            FlushInPlaceClipOnSceneChange(unloadedScene.name);
        }

        private void HandleActiveSceneChanged(Scene previousScene, Scene nextScene)
        {
            if (_clipRecordingActive && previousScene.name != nextScene.name)
                FlushInPlaceClipOnSceneChange(previousScene.name);

            if (HasClipChangedOriginScene(nextScene.name))
                FinishPlayback(endedBySceneTransition: true);
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            FlushArmedAutoSaveIfPending(_recordingSceneName);
            if (mode == LoadSceneMode.Single)
            {
                FlushInPlaceClipOnSceneChange(_recordingSceneName);
                if (HasClipChangedOriginScene(scene.name))
                    FinishPlayback(endedBySceneTransition: true);
            }

            OnSceneReady(scene);
        }

        private bool HasClipChangedOriginScene(string activeSceneName)
        {
            bool isClipPlayingOrHolding = (_playbackActive && (_playbackIsInPlaceClip || _playbackIsPlayerlessClip))
                || IsInPlaceClipPlaying
                || IsPlayerlessClipPlaying;
            return isClipPlayingOrHolding
                && !string.IsNullOrEmpty(_playbackOriginSceneName)
                && !string.Equals(activeSceneName, _playbackOriginSceneName, StringComparison.Ordinal);
        }

        private void OnSceneReady(Scene scene)
        {
            RestoreCameraControlAfterClip();
            _searchedSceneReferences = false;
            RefreshSceneReferences();
            ClearLatchedEdges();
            _reloadingScene = false;
            _hasActiveFrame = false;
            _playbackActive = false;
            _playbackIsInPlaceClip = false;
            _playbackIsPlayerlessClip = false;
            _playbackOriginSceneName = null;
            IsInPlaceClipPlaying = false;
            IsPlayerlessClipPlaying = false;
            PlayerlessClipPhase = TimedClipPlaybackPhase.None;
            PlayerlessClipRemainingSeconds = 0f;
            _clipRecordingActive = false;
            _clipHasPlayer = true;
            _clipOriginSceneName = null;
            _clipPlayerlessElapsed = 0f;
            _cachedClipBadgeTenths = -1;

            if (HasOverwriteTarget && !string.IsNullOrEmpty(s_OverwriteClipScene)
                && !string.Equals(scene.name, s_OverwriteClipScene, StringComparison.Ordinal))
            {
                ClearClipOverwriteTarget();
            }
            _holdNeutralAfterFinish = false;
            _waitingForRespawn = false;
            _winObservedInScene = false;
            _winHandledForAttempt = false;
            _recordingSceneName = scene.name;

            if (s_PendingReplayActive && scene.name == s_PendingReplayScene)
            {
                int slot = s_PendingReplaySlot;
                s_PendingReplayActive = false;
                PendingRecordSlot = 0;
                if (StartPlaybackFromDisk(scene.name, slot, holdNeutralAfterFinish: false))
                {
                    ShowToast(string.Format(CultureInfo.InvariantCulture, "Playing {0} (Slot {1})", scene.name, slot));
                    return;
                }
            }

            if (s_BatchArmed)
            {
                PendingRecordSlot = 0;
                EnterNeutralHoldState();
                return;
            }

            ResetStaticInputs();
            BeginFreshRecording(scene.name);
        }

        private void RefreshSceneReferences()
        {
            _searchedSceneReferences = true;
            _levelManager = LevelManager.Instance != null ? LevelManager.Instance : FindFirstObjectByType<LevelManager>();
            _respawnManager = RespawnManager.Instance != null ? RespawnManager.Instance : FindFirstObjectByType<RespawnManager>();

            if (_levelManager != null && _levelManager.Player != null)
                _player = _levelManager.Player;
            else if (_respawnManager != null && _respawnManager.Player != null)
                _player = _respawnManager.Player;
            else
                _player = FindFirstObjectByType<CC_ELEMENTO>();

            _motor = _player != null ? _player.GetComponent<KinematicCharacterMotor>() : null;
            _brain = FindFirstObjectByType<CinemachineBrain>();
            _renderCamera = ResolveRenderCamera();
            _orbitalFollow = ResolveOrbitalFollow(ResolveActiveVirtualCamera());
        }

        private Camera ResolveRenderCamera()
        {
            if (_brain == null || !_brain.gameObject.scene.IsValid())
                _brain = FindFirstObjectByType<CinemachineBrain>();

            if (_brain != null)
            {
                Camera outputCam = _brain.OutputCamera;
                if (outputCam != null)
                    return outputCam;

                Camera brainCam = _brain.GetComponent<Camera>();
                if (brainCam != null)
                    return brainCam;
            }

            return Camera.main;
        }

        private CinemachineVirtualCameraBase ResolveActiveVirtualCamera()
        {
            if (_brain != null && _brain.ActiveVirtualCamera is CinemachineVirtualCameraBase vcam && vcam != null)
                return vcam;

            if (_player != null && _player.PlayerCamera != null)
                return _player.PlayerCamera;

            return null;
        }

        private CinemachineOrbitalFollow ResolveOrbitalFollow(CinemachineVirtualCameraBase vcam)
        {
            if (vcam != null)
            {
                CinemachineOrbitalFollow orbit = vcam.GetComponent<CinemachineOrbitalFollow>();
                if (orbit != null)
                    return orbit;
            }

            if (_player != null && _player.PlayerCamera != null)
                return _player.PlayerCamera.GetComponent<CinemachineOrbitalFollow>();

            return null;
        }

        private void BeginFreshRecording(string sceneName)
        {
            _recordingSceneName = sceneName;
            _recordedFrames.Clear();
            _recordedUiEvents.Clear();
            _recordingUnscaledElapsed = 0f;
            ResetUiRecordingDirectionState();
            _recordedFixedDeltaTime = Time.fixedDeltaTime;
            _waitingForRespawn = false;
            _winObservedInScene = false;
            _winHandledForAttempt = false;
            // RespawnManager.Start() initializes Attempts to 1 after sceneLoaded; keep <= 0 until Start() runs.
            _lastObservedAttempts = _respawnManager != null ? _respawnManager.Attempts : 0;
            _isRecording = _player != null;
            ClearLatchedEdges();
        }

        private void EnterNeutralHoldState()
        {
            _isRecording = false;
            _playbackActive = false;
            _playbackIsInPlaceClip = false;
            IsInPlaceClipPlaying = false;
            _holdNeutralAfterFinish = true;
            _hasActiveFrame = false;
            _playbackFrames = null;
            _playbackIndex = 0;

            MoveInput = Vector2.zero;
            JumpHeld = false;
            RunHeld = false;
            GlideHeld = false;
            s_PendingJumpPressed = false;
            s_PendingDashPressed = false;
            s_PendingGroundPoundPressed = false;
            s_PendingFlipPressed = false;
            IsReplaying = true;
        }

        private bool StartPlaybackFromDisk(string sceneName, int slot, bool holdNeutralAfterFinish)
        {
            PendingRecordSlot = 0;

            if (!TryLoadReplay(sceneName, slot, out ReplayFileData data) || data.frames == null || data.frames.Length == 0)
            {
                Debug.LogWarning(string.Format(CultureInfo.InvariantCulture, "[TrailerReplayManager] Missing or empty replay: {0}", GetReplayPath(sceneName, slot)));
                ResetStaticInputs();
                return false;
            }

            return BeginPlaybackInternal(data, isInPlaceClip: data.isInPlaceClip, holdNeutralAfterFinish: holdNeutralAfterFinish);
        }

        private bool StartClipPlaybackFromFile(string clipFilePath, bool holdNeutralAfterFinish)
        {
            PendingRecordSlot = 0;

            if (!TryLoadReplayFromFile(clipFilePath, out ReplayFileData data))
            {
                Debug.LogWarning(string.Format(CultureInfo.InvariantCulture, "[TrailerReplayManager] Missing or empty clip file: {0}", clipFilePath));
                ResetStaticInputs();
                return false;
            }

            s_LastClipPathByScene[SceneManager.GetActiveScene().name] = clipFilePath;
            return BeginPlaybackInternal(data, isInPlaceClip: true, holdNeutralAfterFinish: holdNeutralAfterFinish);
        }

        private bool BeginPlaybackInternal(ReplayFileData data, bool isInPlaceClip, bool holdNeutralAfterFinish)
        {
            FlushVirtualKeyRelease();
            RestoreCameraControlAfterClip();

            bool isPlayerless = isInPlaceClip && !data.HasPlayer;
            EndedBySceneTransition = false;
            _isRecording = false;
            _clipRecordingActive = false;
            _clipHasPlayer = !isPlayerless;
            _holdNeutralAfterFinish = holdNeutralAfterFinish;
            _playbackIsInPlaceClip = isInPlaceClip && !isPlayerless;
            _playbackIsPlayerlessClip = isPlayerless;
            _playbackOriginSceneName = SceneManager.GetActiveScene().name;
            _hasActiveFrame = false;
            _playbackClipDuration = isInPlaceClip
                ? Mathf.Max(0f, data.ClipDuration > 0f ? data.ClipDuration : data.durationSeconds)
                : 0f;
            _playbackUiEvents = data.UiEvents;
            _playbackUiIndex = 0;
            _playbackUiUnscaledElapsed = 0f;

            if (isPlayerless)
            {
                _playbackFrames = null;
                _playbackIndex = 0;
                _playbackActive = true;
                _timedClipStartTime = Mathf.Max(0f, data.ClipStartTime);
                _timedClipDuration = Mathf.Max(0.1f, _playbackClipDuration);
                _timedClipRemaining = _timedClipDuration;

                bool waitForStart = _timedClipStartTime > Time.timeSinceLevelLoad + 0.0001f;
                PlayerlessClipPhase = waitForStart
                    ? TimedClipPlaybackPhase.WaitingStartTime
                    : TimedClipPlaybackPhase.RecordingWindow;
                PlayerlessClipRemainingSeconds = waitForStart
                    ? Mathf.Max(0f, _timedClipStartTime - Time.timeSinceLevelLoad)
                    : _timedClipRemaining;

                ResetStaticInputs();
                IsReplaying = true;
                IsInPlaceClipPlaying = false;
                IsPlayerlessClipPlaying = true;
                return true;
            }

            bool hasFrames = data.frames != null && data.frames.Length > 0;
            if (!hasFrames && (!isInPlaceClip || _playbackClipDuration <= 0f))
            {
                ResetStaticInputs();
                return false;
            }

            if (hasFrames && Mathf.Abs(Time.fixedDeltaTime - data.fixedDeltaTime) > 0.0001f && data.fixedDeltaTime > 0.0001f)
            {
                Debug.LogWarning(string.Format(
                    CultureInfo.InvariantCulture,
                    "[TrailerReplayManager] FixedDeltaTime differs from recorded ({0:F4}s vs {1:F4}s); drift snapping remains active.",
                    Time.fixedDeltaTime,
                    data.fixedDeltaTime));
            }

            _playbackFrames = hasFrames ? data.frames : Array.Empty<ReplayFrame>();
            _playbackIndex = 0;
            _playbackActive = true;
            IsPlayerlessClipPlaying = false;
            PlayerlessClipPhase = TimedClipPlaybackPhase.None;
            PlayerlessClipRemainingSeconds = 0f;

            if (_playbackIsInPlaceClip)
            {
                ReplayFrame fallbackFrame = hasFrames ? data.frames[0] : default;
                ApplyClipSnapshotAndCameraOverride(data.startSnapshot, fallbackFrame);
            }

            MoveInput = Vector2.zero;
            JumpHeld = false;
            RunHeld = false;
            GlideHeld = false;
            s_PendingJumpPressed = false;
            s_PendingDashPressed = false;
            s_PendingGroundPoundPressed = false;
            s_PendingFlipPressed = false;
            IsReplaying = true;
            IsInPlaceClipPlaying = _playbackIsInPlaceClip;
            return true;
        }

        private ReplaySnapshot CaptureCurrentSnapshot()
        {
            if (_player == null)
                return default;

            if (_motor == null)
                _motor = _player.GetComponent<KinematicCharacterMotor>();

            Camera cam = ResolveRenderCamera();
            _renderCamera = cam;
            CinemachineVirtualCameraBase activeVcam = ResolveActiveVirtualCamera();
            CinemachineOrbitalFollow orbit = ResolveOrbitalFollow(activeVcam);
            _orbitalFollow = orbit;

            ReplaySnapshot snapshot = new ReplaySnapshot
            {
                valid = true,
                position3D = _motor != null ? _motor.TransientPosition : _player.transform.position,
                rotation = _motor != null ? _motor.TransientRotation : _player.transform.rotation,
                velocity3D = _motor != null ? _motor.BaseVelocity : (Vector3)_player.ReplayVelocity,
                currentPower = (int)_player.CurrentPower,
                hasRunElectricity = _player.HasRunElectricity,
                isGravityFlipped = _player.IsGravityFlipped,
                hasCameraPose = cam != null,
                camPosition = cam != null ? cam.transform.position : Vector3.zero,
                camRotation = cam != null ? cam.transform.rotation : Quaternion.identity,
                camFov = cam != null ? cam.fieldOfView : 60f,
                hasOrbitAxes = orbit != null,
                orbitHoriz = orbit != null ? orbit.HorizontalAxis.Value : 0f,
                orbitVert = orbit != null ? orbit.VerticalAxis.Value : 0f
            };

            return snapshot;
        }

        private void ApplyClipSnapshotAndCameraOverride(ReplaySnapshot snapshot, ReplayFrame fallbackFrame)
        {
            if (_player == null)
                RefreshSceneReferences();

            _renderCamera = ResolveRenderCamera();
            _overriddenBrain = _brain != null && _brain.gameObject.scene.IsValid()
                ? _brain
                : FindFirstObjectByType<CinemachineBrain>();
            _overriddenVcam = ResolveActiveVirtualCamera();
            _orbitalFollow = ResolveOrbitalFollow(_overriddenVcam);

            if (_overriddenBrain != null)
            {
                _brainWasEnabled = _overriddenBrain.enabled;
                _overriddenBrain.enabled = false;
                _cameraOverrideActive = true;
            }
            else if (_renderCamera != null)
            {
                _brainWasEnabled = false;
                _cameraOverrideActive = true;
            }

            if (_player != null)
            {
                if (_motor == null)
                    _motor = _player.GetComponent<KinematicCharacterMotor>();

                if (snapshot.valid)
                {
                    if (_player.HasRunElectricity != snapshot.hasRunElectricity)
                        _player.SetRunElectricity(snapshot.hasRunElectricity);

                    if ((int)_player.CurrentPower != snapshot.currentPower)
                        _player.SetPower((PowerUpType)snapshot.currentPower);

                    if (_player.IsGravityFlipped != snapshot.isGravityFlipped)
                        _player.RequestGravity(snapshot.isGravityFlipped);
                }

                Vector3 startPos = snapshot.valid ? snapshot.position3D : fallbackFrame.position3D;
                Quaternion startRot = snapshot.valid ? snapshot.rotation : fallbackFrame.rotation;
                Vector3 startVel = snapshot.valid ? snapshot.velocity3D : fallbackFrame.velocity3D;

                if (startRot.x == 0f && startRot.y == 0f && startRot.z == 0f && startRot.w == 0f)
                    startRot = _player.transform.rotation;

                if (snapshot.valid || startPos != Vector3.zero)
                {
                    if (_motor != null)
                    {
                        _motor.SetPositionAndRotation(startPos, startRot, bypassInterpolation: true);
                        _motor.BaseVelocity = startVel;
                    }
                    _player.transform.SetPositionAndRotation(startPos, startRot);
                }
            }

            bool hasCam = snapshot.valid ? snapshot.hasCameraPose : fallbackFrame.hasCameraPose;
            if (hasCam)
            {
                Vector3 camPos = snapshot.valid ? snapshot.camPosition : fallbackFrame.camPosition;
                Quaternion camRot = snapshot.valid ? snapshot.camRotation : fallbackFrame.camRotation;
                float camFov = snapshot.valid ? snapshot.camFov : fallbackFrame.camFov;
                if (camFov <= 1f)
                    camFov = _renderCamera != null ? _renderCamera.fieldOfView : 60f;

                _currCamPos = camPos;
                _currCamRot = camRot;
                _currCamFov = camFov;
                _prevCamPos = camPos;
                _prevCamRot = camRot;
                _prevCamFov = camFov;
                _hasPrevCamPose = true;
                _hasCurrCamPose = true;
                _lastCamFixedTime = Time.fixedTime;

                if (_renderCamera != null)
                {
                    _renderCamera.transform.SetPositionAndRotation(camPos, camRot);
                    _renderCamera.fieldOfView = camFov;
                }

                bool hasOrbit = snapshot.valid ? snapshot.hasOrbitAxes : fallbackFrame.hasOrbitAxes;
                if (hasOrbit && _orbitalFollow != null)
                {
                    _orbitalFollow.HorizontalAxis.Value = snapshot.valid ? snapshot.orbitHoriz : fallbackFrame.orbitHoriz;
                    _orbitalFollow.VerticalAxis.Value = snapshot.valid ? snapshot.orbitVert : fallbackFrame.orbitVert;
                }

                if (_overriddenVcam != null)
                    _overriddenVcam.ForceCameraPosition(camPos, camRot);

                if (_player != null && _player.PlayerCamera != null && _player.PlayerCamera != _overriddenVcam)
                    _player.PlayerCamera.ForceCameraPosition(camPos, camRot);
            }
        }

        private void RestoreCameraControlAfterClip()
        {
            if (_cameraOverrideActive && _overriddenBrain != null)
                _overriddenBrain.enabled = _brainWasEnabled;

            if (_overriddenVcam != null)
                _overriddenVcam.PreviousStateIsValid = false;

            if (_player != null && _player.PlayerCamera != null)
                _player.PlayerCamera.PreviousStateIsValid = false;

            _cameraOverrideActive = false;
            _overriddenBrain = null;
            _overriddenVcam = null;
            _hasPrevCamPose = false;
            _hasCurrCamPose = false;
        }

        private void Update()
        {
            StepPendingVirtualKeyRelease();

            if (EnableHotkeys && !s_BatchArmed)
                PollHotkeys();

            if (_playbackActive && _playbackIsPlayerlessClip)
            {
                if (PlayerlessClipPhase == TimedClipPlaybackPhase.WaitingStartTime)
                {
                    float remainingWait = _timedClipStartTime - Time.timeSinceLevelLoad;
                    PlayerlessClipRemainingSeconds = Mathf.Max(0f, remainingWait);
                    if (remainingWait <= 0f)
                    {
                        PlayerlessClipPhase = TimedClipPlaybackPhase.RecordingWindow;
                        _timedClipRemaining = _timedClipDuration;
                        PlayerlessClipRemainingSeconds = _timedClipRemaining;
                        _playbackUiUnscaledElapsed = 0f;
                        _playbackUiIndex = 0;
                    }
                }
                else if (PlayerlessClipPhase == TimedClipPlaybackPhase.RecordingWindow)
                {
                    StepPlaybackUiEvents();

                    float dt = Time.timeScale > 0f ? Time.deltaTime : Time.unscaledDeltaTime;
                    _timedClipRemaining -= dt;
                    PlayerlessClipRemainingSeconds = Mathf.Max(0f, _timedClipRemaining);
                    if (_timedClipRemaining <= 0f || _playbackUiUnscaledElapsed >= _timedClipDuration)
                    {
                        FlushPlaybackUiEventsUpTo(_timedClipDuration);
                        if (_playbackActive)
                            FinishPlayback();
                    }
                }

                return;
            }

            if (IsReplaying)
            {
                if (_playbackActive)
                {
                    StepPlaybackUiEvents();

                    if (_playbackIsInPlaceClip && CanFinishInPlaceClipPlaybackFromUpdate())
                    {
                        if (_playbackClipDuration > 0f)
                            FlushPlaybackUiEventsUpTo(_playbackClipDuration);

                        if (_playbackActive)
                            FinishPlayback();
                        return;
                    }
                }

                // Keep LevelManager from loading the next level mid-replay or during batch post-roll.
                if (_levelManager == null)
                    _levelManager = LevelManager.Instance;

                if (_levelManager != null && _levelManager.IsFinished && (s_BatchArmed || _playbackActive))
                    _levelManager.DelayNextLevel(999f);

                return;
            }

            if ((_isRecording || _clipRecordingActive) && !_reloadingScene)
            {
                _recordingUnscaledElapsed += Time.unscaledDeltaTime;
                PollUiEventsThisFrame(_recordingUnscaledElapsed);
            }

            if (_clipRecordingActive && !_clipHasPlayer)
            {
                float dt = Time.timeScale > 0f ? Time.deltaTime : Time.unscaledDeltaTime;
                _clipPlayerlessElapsed += dt;
                return;
            }

            if (!_isRecording || _player == null)
                return;

            CheckArmedPortalAutoSave();

            if (Time.timeScale <= 0f)
                return;

            CheckDeathAndRespawnState();
            if (_reloadingScene || (!_clipRecordingActive && (_waitingForRespawn || _player.CurrentState == CharacterState.Dead)))
                return;

            LatchActionEdgesThisFrame();
        }

        private void LateUpdate()
        {
            FlushPendingVirtualKeyReleaseIfReady();

            if (!IsInPlaceClipPlaying || !_cameraOverrideActive || !_hasCurrCamPose)
                return;

            if (_renderCamera == null)
                _renderCamera = ResolveRenderCamera();

            if (_renderCamera == null)
                return;

            Vector3 targetPos = _currCamPos;
            Quaternion targetRot = _currCamRot;
            float targetFov = _currCamFov;

            if (_playbackActive && _hasPrevCamPose && Time.fixedDeltaTime > 0.0001f)
            {
                if ((_currCamPos - _prevCamPos).sqrMagnitude <= 9f)
                {
                    float alpha = Mathf.Clamp01((Time.time - _lastCamFixedTime) / Time.fixedDeltaTime);
                    targetPos = Vector3.Lerp(_prevCamPos, _currCamPos, alpha);
                    targetRot = Quaternion.Slerp(_prevCamRot, _currCamRot, alpha);
                    targetFov = Mathf.Lerp(_prevCamFov, _currCamFov, alpha);
                }
            }

            _renderCamera.transform.SetPositionAndRotation(targetPos, targetRot);
            if (targetFov > 1f)
                _renderCamera.fieldOfView = targetFov;
        }

        private void FixedUpdate()
        {
            if (_player == null && !_searchedSceneReferences)
                RefreshSceneReferences();

            if (_playbackActive)
            {
                if (!_playbackIsPlayerlessClip)
                    StepPlaybackPrePhysics();
                return;
            }

            if (_holdNeutralAfterFinish)
            {
                MoveInput = Vector2.zero;
                JumpHeld = false;
                RunHeld = false;
                GlideHeld = false;
                s_PendingJumpPressed = false;
                s_PendingDashPressed = false;
                s_PendingGroundPoundPressed = false;
                s_PendingFlipPressed = false;
                return;
            }

            if (!_isRecording || _player == null)
                return;

            CheckArmedPortalAutoSave();
            CheckDeathAndRespawnState();
        }

        private bool AllPlaybackFramesFinished()
        {
            return _playbackFrames == null || _playbackIndex >= _playbackFrames.Length;
        }

        private bool AllPlaybackUiEventsDispatched()
        {
            return _playbackUiEvents == null || _playbackUiIndex >= _playbackUiEvents.Length;
        }

        private bool CanFinishInPlaceClipPlaybackFromUpdate()
        {
            if (_playbackClipDuration > 0f)
                return _playbackUiUnscaledElapsed >= _playbackClipDuration;

            return AllPlaybackFramesFinished() && AllPlaybackUiEventsDispatched();
        }

        private void StepPlaybackPrePhysics()
        {
            if (AllPlaybackFramesFinished())
            {
                bool waitingUi = !AllPlaybackUiEventsDispatched()
                    && _playbackUiEvents[_playbackUiIndex].UnscaledTime - _playbackUiUnscaledElapsed <= 2.5f;
                bool waitingClipDuration = _playbackIsInPlaceClip
                    && _playbackClipDuration > 0f
                    && _playbackUiUnscaledElapsed < _playbackClipDuration;

                if (waitingUi || waitingClipDuration)
                {
                    // Release held movement inputs while trailing UI events or unscaled ClipDuration finishes.
                    MoveInput = Vector2.zero;
                    JumpHeld = false;
                    RunHeld = false;
                    GlideHeld = false;
                    s_PendingJumpPressed = false;
                    s_PendingDashPressed = false;
                    s_PendingGroundPoundPressed = false;
                    s_PendingFlipPressed = false;
                    return;
                }

                if (_playbackIsInPlaceClip && _playbackClipDuration > 0f)
                    FlushPlaybackUiEventsUpTo(_playbackClipDuration);

                if (_playbackActive)
                    FinishPlayback();
                return;
            }

            _activeFrame = _playbackFrames[_playbackIndex];
            _hasActiveFrame = true;
            _playbackIndex++;

            MoveInput = _activeFrame.move;
            JumpHeld = _activeFrame.jumpHeld;
            RunHeld = _activeFrame.runHeld;
            GlideHeld = _activeFrame.glideHeld;
            s_PendingJumpPressed = _activeFrame.jumpPressed;
            s_PendingDashPressed = _activeFrame.dashPressed;
            s_PendingGroundPoundPressed = _activeFrame.groundPoundPressed;
            s_PendingFlipPressed = _activeFrame.gravityFlipPressed;

            if (_playbackIsInPlaceClip && _activeFrame.hasCameraPose)
            {
                _prevCamPos = _currCamPos;
                _prevCamRot = _currCamRot;
                _prevCamFov = _currCamFov;
                _hasPrevCamPose = _hasCurrCamPose;

                _currCamPos = _activeFrame.camPosition;
                _currCamRot = _activeFrame.camRotation;
                if (_activeFrame.camFov > 1f)
                    _currCamFov = _activeFrame.camFov;
                _hasCurrCamPose = true;
                _lastCamFixedTime = Time.fixedTime;

                if (_activeFrame.hasOrbitAxes && _orbitalFollow != null)
                {
                    _orbitalFollow.HorizontalAxis.Value = _activeFrame.orbitHoriz;
                    _orbitalFollow.VerticalAxis.Value = _activeFrame.orbitVert;
                }

                if (_overriddenVcam != null)
                    _overriddenVcam.ForceCameraPosition(_currCamPos, _currCamRot);

                if (_player != null && _player.PlayerCamera != null && _player.PlayerCamera != _overriddenVcam)
                    _player.PlayerCamera.ForceCameraPosition(_currCamPos, _currCamRot);
            }

            if (_levelManager == null)
                _levelManager = LevelManager.Instance;

            if (_levelManager != null && _activeFrame.clockRunning && !_levelManager.IsClockRunning && !_levelManager.IsFinished)
                _levelManager.StartOnFirstInput = false;
        }

        private void FinishPlayback(bool endedBySceneTransition = false)
        {
            FlushVirtualKeyRelease();
            bool wasPlayerless = _playbackIsPlayerlessClip;
            _playbackActive = false;
            _hasActiveFrame = false;
            _playbackClipDuration = 0f;
            _playbackUiEvents = null;
            _playbackUiIndex = 0;
            _playbackUiUnscaledElapsed = 0f;

            if (endedBySceneTransition)
            {
                EndedBySceneTransition = true;
                _playbackOriginSceneName = null;
            }

            if (wasPlayerless)
            {
                PlayerlessClipPhase = TimedClipPlaybackPhase.Finished;
                PlayerlessClipRemainingSeconds = 0f;
            }

            if (_holdNeutralAfterFinish && !endedBySceneTransition)
            {
                MoveInput = Vector2.zero;
                JumpHeld = false;
                RunHeld = false;
                GlideHeld = false;
                s_PendingJumpPressed = false;
                s_PendingDashPressed = false;
                s_PendingGroundPoundPressed = false;
                s_PendingFlipPressed = false;
                IsReplaying = true;
                IsInPlaceClipPlaying = _playbackIsInPlaceClip;
                IsPlayerlessClipPlaying = wasPlayerless;
            }
            else
            {
                RestoreCameraControlAfterClip();
                _playbackIsInPlaceClip = false;
                _playbackIsPlayerlessClip = false;
                _playbackOriginSceneName = null;
                IsInPlaceClipPlaying = false;
                IsPlayerlessClipPlaying = false;
                if (wasPlayerless && !endedBySceneTransition)
                    PlayerlessClipPhase = TimedClipPlaybackPhase.None;
                ResetStaticInputs();
                if (!s_BatchArmed)
                    BeginFreshRecording(SceneManager.GetActiveScene().name);
            }

            OnReplayFinished?.Invoke();
        }

        private IEnumerator EndOfFixedUpdateLoop()
        {
            while (true)
            {
                yield return WaitForEndOfFixedUpdate;

                if (_playbackActive && _hasActiveFrame && _player != null)
                {
                    if (_playbackIsInPlaceClip)
                    {
                        if (_motor == null)
                            _motor = _player.GetComponent<KinematicCharacterMotor>();

                        Vector3 currentPos = _motor != null ? _motor.TransientPosition : _player.transform.position;
                        Vector3 delta3D = currentPos - _activeFrame.position3D;
                        float thresholdSq = DriftSnapThreshold * DriftSnapThreshold;
                        if (delta3D.sqrMagnitude > thresholdSq)
                        {
                            if (_motor != null)
                            {
                                _motor.SetPositionAndRotation(_activeFrame.position3D, _activeFrame.rotation, bypassInterpolation: delta3D.sqrMagnitude > 0.25f);
                                _motor.BaseVelocity = _activeFrame.velocity3D;
                            }
                            else
                            {
                                _player.transform.SetPositionAndRotation(_activeFrame.position3D, _activeFrame.rotation);
                            }
                        }
                        else if (_motor != null && Quaternion.Angle(_motor.TransientRotation, _activeFrame.rotation) > 2f)
                        {
                            _motor.SetPositionAndRotation(_motor.TransientPosition, _activeFrame.rotation, bypassInterpolation: false);
                        }
                    }
                    else if (_player.CurrentState != CharacterState.Finished && _player.CurrentState != CharacterState.Dead)
                    {
                        Vector2 delta = _player.ReplayPosition - _activeFrame.position;
                        float thresholdSq = DriftSnapThreshold * DriftSnapThreshold;
                        if (delta.sqrMagnitude > thresholdSq)
                            _player.SnapReplayState(_activeFrame.position, _activeFrame.velocity, delta.sqrMagnitude > 0.25f);
                    }
                }
                else if (_isRecording && _player != null && Time.timeScale > 0f && !_reloadingScene)
                {
                    CheckDeathAndRespawnState();
                    if (!_reloadingScene && (_clipRecordingActive || (!_waitingForRespawn && _player.CurrentState != CharacterState.Dead)))
                    {
                        RecordCurrentFixedFrame();
                        CheckArmedPortalAutoSave();
                    }
                }
            }
        }

        private void CheckDeathAndRespawnState()
        {
            if (_reloadingScene || _winObservedInScene || _clipRecordingActive)
                return;

            if (_respawnManager == null)
                _respawnManager = RespawnManager.Instance;

            bool attemptChanged = false;
            if (_respawnManager != null)
            {
                int currentAttempts = _respawnManager.Attempts;
                if (currentAttempts > 0)
                {
                    if (_lastObservedAttempts <= 0)
                        _lastObservedAttempts = currentAttempts;
                    else if (currentAttempts > _lastObservedAttempts)
                    {
                        _lastObservedAttempts = currentAttempts;
                        attemptChanged = true;
                    }
                }
            }

            if (attemptChanged)
            {
                if (PendingRecordSlot > 0)
                {
                    ReloadSceneForArmedRetry();
                    return;
                }

                _waitingForRespawn = false;
                _recordedFrames.Clear();
                _recordedUiEvents.Clear();
                _recordingUnscaledElapsed = 0f;
                ResetUiRecordingDirectionState();
                ClearLatchedEdges();
                return;
            }

            if (_player != null && _player.CurrentState == CharacterState.Dead)
            {
                if (PendingRecordSlot > 0 && _respawnManager == null)
                {
                    ReloadSceneForArmedRetry();
                    return;
                }

                if (!_waitingForRespawn)
                {
                    _waitingForRespawn = true;
                    _recordedFrames.Clear();
                    _recordedUiEvents.Clear();
                    _recordingUnscaledElapsed = 0f;
                    ResetUiRecordingDirectionState();
                    ClearLatchedEdges();
                }
            }
            else if (_waitingForRespawn)
            {
                _waitingForRespawn = false;
                _recordedFrames.Clear();
                _recordedUiEvents.Clear();
                _recordingUnscaledElapsed = 0f;
                ResetUiRecordingDirectionState();
                ClearLatchedEdges();
            }
        }

        private void ReloadSceneForArmedRetry()
        {
            if (_reloadingScene)
                return;

            _reloadingScene = true;
            _recordedFrames.Clear();
            _recordedUiEvents.Clear();
            _recordingUnscaledElapsed = 0f;
            ResetUiRecordingDirectionState();
            ClearLatchedEdges();
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void CheckArmedPortalAutoSave()
        {
            if (_winHandledForAttempt)
                return;

            if (_levelManager == null)
                _levelManager = LevelManager.Instance;

            bool levelFinished = (_levelManager != null && _levelManager.IsFinished)
                || (_player != null && _player.CurrentState == CharacterState.Finished);

            if (!levelFinished)
                return;

            _winObservedInScene = true;

            if (PendingRecordSlot <= 0)
            {
                _winHandledForAttempt = true;
                return;
            }

            // Wait for LevelExitSequence's glide+dive while HoldFinishPanel is active; flush on completion or unload.
            if (_levelManager != null && _levelManager.HoldFinishPanel && Time.timeScale > 0f)
                return;

            FlushArmedAutoSaveIfPending(_recordingSceneName);
        }

        private void FlushArmedAutoSaveIfPending(string sceneName)
        {
            if (_winHandledForAttempt || PendingRecordSlot <= 0 || !_winObservedInScene)
                return;

            // Ensure latest state right when portal win triggers is included before saving.
            if (_recordedFrames.Count == 0 && _player != null)
                RecordCurrentFixedFrame();

            int slot = PendingRecordSlot;
            PendingRecordSlot = 0;
            _winHandledForAttempt = true;

            SaveFramesToSlot(sceneName, slot);
        }

        private static bool WasPressed(InputActionReference actionRef)
        {
            return actionRef != null && actionRef.action != null && actionRef.action.WasPressedThisFrame();
        }

        private static bool IsHeld(InputActionReference actionRef)
        {
            return actionRef != null && actionRef.action != null && actionRef.action.IsPressed();
        }

        private void LatchActionEdgesThisFrame()
        {
            if (WasPressed(_player.JumpAction))
                _latchedJumpPressed = true;

            if (WasPressed(_player.DashAction))
                _latchedDashPressed = true;

            if (WasPressed(_player.GroundPoundAction))
                _latchedGroundPoundPressed = true;

            if (WasPressed(_player.GravityFlipAction))
                _latchedFlipPressed = true;

            if (WasPressed(_player.RunAction))
                _latchedRunPressed = true;

            if (WasPressed(_player.GlideAction))
                _latchedGlidePressed = true;
        }

        private void RecordCurrentFixedFrame()
        {
            if (_levelManager == null)
                _levelManager = LevelManager.Instance;

            if (_motor == null && _player != null)
                _motor = _player.GetComponent<KinematicCharacterMotor>();

            bool jumpHeld = IsHeld(_player.JumpAction);
            bool dashHeld = IsHeld(_player.DashAction);
            bool groundPoundHeld = IsHeld(_player.GroundPoundAction);
            bool runHeld = IsHeld(_player.RunAction);
            bool gravityFlipHeld = IsHeld(_player.GravityFlipAction);
            bool glideHeld = IsHeld(_player.GlideAction);

            bool hasCamera = false;
            Vector3 camPos = Vector3.zero;
            Quaternion camRot = Quaternion.identity;
            float camFov = 60f;
            bool hasOrbit = false;
            float orbitHoriz = 0f;
            float orbitVert = 0f;

            if (_clipRecordingActive)
            {
                if (_renderCamera == null)
                    _renderCamera = ResolveRenderCamera();

                if (_renderCamera != null)
                {
                    hasCamera = true;
                    camPos = _renderCamera.transform.position;
                    camRot = _renderCamera.transform.rotation;
                    camFov = _renderCamera.fieldOfView;
                }

                if (_orbitalFollow == null)
                    _orbitalFollow = ResolveOrbitalFollow(ResolveActiveVirtualCamera());

                if (_orbitalFollow != null)
                {
                    hasOrbit = true;
                    orbitHoriz = _orbitalFollow.HorizontalAxis.Value;
                    orbitVert = _orbitalFollow.VerticalAxis.Value;
                }
            }

            ReplayFrame frame = new ReplayFrame
            {
                position = _player.ReplayPosition,
                velocity = _player.ReplayVelocity,
                move = _player.MoveAction != null && _player.MoveAction.action != null ? _player.MoveAction.action.ReadValue<Vector2>() : Vector2.zero,
                jumpHeld = jumpHeld,
                jumpPressed = _latchedJumpPressed,
                dashHeld = dashHeld,
                dashPressed = _latchedDashPressed,
                groundPoundHeld = groundPoundHeld,
                groundPoundPressed = _latchedGroundPoundPressed,
                runHeld = runHeld,
                runPressed = _latchedRunPressed,
                gravityFlipHeld = gravityFlipHeld,
                gravityFlipPressed = _latchedFlipPressed,
                glideHeld = glideHeld,
                glidePressed = _latchedGlidePressed,
                clockRunning = _levelManager != null && _levelManager.IsClockRunning,
                position3D = _motor != null ? _motor.TransientPosition : _player.transform.position,
                rotation = _motor != null ? _motor.TransientRotation : _player.transform.rotation,
                velocity3D = _motor != null ? _motor.BaseVelocity : (Vector3)_player.ReplayVelocity,
                hasCameraPose = hasCamera,
                camPosition = camPos,
                camRotation = camRot,
                camFov = camFov,
                hasOrbitAxes = hasOrbit,
                orbitHoriz = orbitHoriz,
                orbitVert = orbitVert
            };

            _recordedFrames.Add(frame);
            ClearLatchedEdges();
        }

        private void ClearLatchedEdges()
        {
            _latchedJumpPressed = false;
            _latchedDashPressed = false;
            _latchedGroundPoundPressed = false;
            _latchedFlipPressed = false;
            _latchedRunPressed = false;
            _latchedGlidePressed = false;
        }

        /// <summary>
        /// Clears only level records (BestTime, Stars, Diamond, Atom) for the active scene without touching hub/shop/notes/powers/settings.
        /// </summary>
        public static int ClearLevelRecordsForActiveScene()
        {
            return ClearLevelRecords(SceneManager.GetActiveScene().name);
        }

        /// <summary>
        /// Clears only BestTime_{SceneName}, Stars_{SceneName}, Diamond_{SceneName}_{Id}, and Atom_{SceneName}_{Id} keys for the given scene.
        /// </summary>
        public static int ClearLevelRecords(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
                return 0;

            int deletedCount = 0;

            string bestTimeKey = "BestTime_" + sceneName;
            if (PlayerPrefs.HasKey(bestTimeKey))
            {
                PlayerPrefs.DeleteKey(bestTimeKey);
                deletedCount++;
            }

            string starsKey = "Stars_" + sceneName;
            if (PlayerPrefs.HasKey(starsKey))
            {
                PlayerPrefs.DeleteKey(starsKey);
                deletedCount++;
            }

            HashSet<int> idsToClear = new HashSet<int>();
            for (int id = 0; id < 10; id++)
                idsToClear.Add(id);

            Diamond[] diamonds = FindObjectsByType<Diamond>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < diamonds.Length; i++)
            {
                if (diamonds[i] != null && diamonds[i].gameObject.scene.name == sceneName)
                    idsToClear.Add(diamonds[i].Id);
            }

            Atom[] atoms = FindObjectsByType<Atom>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < atoms.Length; i++)
            {
                if (atoms[i] != null && atoms[i].gameObject.scene.name == sceneName)
                    idsToClear.Add(atoms[i].Id);
            }

            foreach (int id in idsToClear)
            {
                string diamondKey = string.Format(CultureInfo.InvariantCulture, "Diamond_{0}_{1}", sceneName, id);
                if (PlayerPrefs.HasKey(diamondKey))
                {
                    PlayerPrefs.DeleteKey(diamondKey);
                    deletedCount++;
                }

                string atomKey = string.Format(CultureInfo.InvariantCulture, "Atom_{0}_{1}", sceneName, id);
                if (PlayerPrefs.HasKey(atomKey))
                {
                    PlayerPrefs.DeleteKey(atomKey);
                    deletedCount++;
                }
            }

            PlayerPrefs.Save();
            return deletedCount;
        }

        private void PollHotkeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
                return;

            bool ctrlHeld = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
            bool shiftHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            bool altHeld = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed || kb.altKey.isPressed;

            if (IsKeyPressedThisFrame(kb, ClearPrefsKey) && shiftHeld && !ctrlHeld && !altHeld)
            {
                Scene activeScene = SceneManager.GetActiveScene();
                int deletedKeys = ClearLevelRecords(activeScene.name);
                PendingRecordSlot = 0;
                ClearClipOverwriteTarget();
                _clipRecordingActive = false;
                _clipHasPlayer = true;
                _clipOriginSceneName = null;
                _clipPlayerlessElapsed = 0f;
                s_PendingReplayActive = false;
                _playbackActive = false;
                _playbackIsInPlaceClip = false;
                _playbackIsPlayerlessClip = false;
                _playbackOriginSceneName = null;
                IsInPlaceClipPlaying = false;
                IsPlayerlessClipPlaying = false;
                PlayerlessClipPhase = TimedClipPlaybackPhase.None;
                PlayerlessClipRemainingSeconds = 0f;
                RestoreCameraControlAfterClip();
                _holdNeutralAfterFinish = false;
                ResetStaticInputs();
                _reloadingScene = true;
                _winObservedInScene = false;
                _winHandledForAttempt = false;

                string toastMsg = string.Format(CultureInfo.InvariantCulture, "CLEARED LEVEL RECORDS ({0})", activeScene.name);
                ShowToast(toastMsg);
                Debug.Log(string.Format(
                    CultureInfo.InvariantCulture,
                    "[TrailerReplayManager] {0} — deleted {1} key(s)",
                    toastMsg,
                    deletedKeys));

                Time.timeScale = 1f;
                SceneManager.LoadScene(activeScene.buildIndex);
                return;
            }

            if (IsKeyPressedThisFrame(kb, CancelStopKey) && !shiftHeld && !ctrlHeld && !altHeld)
            {
                CancelArmedOrStopPlayback();
                return;
            }

            if (!ctrlHeld && !altHeld)
            {
                if (IsKeyPressedThisFrame(kb, Slot1Key))
                {
                    if (shiftHeld)
                        RequestReplayAndReload(1);
                    else
                        ArmAndReloadSlot(1);
                    return;
                }

                if (IsKeyPressedThisFrame(kb, Slot2Key))
                {
                    if (shiftHeld)
                        RequestReplayAndReload(2);
                    else
                        ArmAndReloadSlot(2);
                    return;
                }

                if (IsKeyPressedThisFrame(kb, ClipModeKey))
                {
                    if (shiftHeld)
                    {
                        ReplayLastClipInPlace();
                    }
                    else
                    {
                        if (_clipRecordingActive)
                            StopAndSaveInPlaceClip();
                        else
                            StartInPlaceClipRecording();
                    }
                    return;
                }
            }
        }

        private static bool IsKeyPressedThisFrame(Keyboard kb, Key key)
        {
            if (key == Key.None)
                return false;

            KeyControl control = kb[key];
            return control != null && control.wasPressedThisFrame;
        }

        private void CancelArmedOrStopPlayback()
        {
            bool stoppedSomething = false;

            if (PendingRecordSlot > 0)
            {
                PendingRecordSlot = 0;
                ShowToast("Cancelled armed recording");
                stoppedSomething = true;
            }

            if (HasOverwriteTarget && !_clipRecordingActive)
            {
                string cancelledTarget = s_OverwriteClipDisplayName;
                ClearClipOverwriteTarget();
                ShowToast(string.Format(CultureInfo.InvariantCulture, "Cancelled re-record ({0})", cancelledTarget));
                stoppedSomething = true;
            }

            if (_clipRecordingActive)
            {
                bool hadTarget = HasOverwriteTarget;
                string cancelledTarget = s_OverwriteClipDisplayName;
                ClearClipOverwriteTarget();
                _clipRecordingActive = false;
                _clipHasPlayer = true;
                _clipOriginSceneName = null;
                _clipPlayerlessElapsed = 0f;
                _cachedClipBadgeTenths = -1;
                BeginFreshRecording(SceneManager.GetActiveScene().name);
                ShowToast(hadTarget
                    ? string.Format(CultureInfo.InvariantCulture, "Cancelled re-record ({0})", cancelledTarget)
                    : "Cancelled clip recording");
                stoppedSomething = true;
            }

            if (_playbackActive || IsReplaying || IsPlayerlessClipPlaying)
            {
                FlushVirtualKeyRelease();
                RestoreCameraControlAfterClip();
                _playbackActive = false;
                _playbackIsInPlaceClip = false;
                _playbackIsPlayerlessClip = false;
                _playbackOriginSceneName = null;
                EndedBySceneTransition = false;
                IsInPlaceClipPlaying = false;
                IsPlayerlessClipPlaying = false;
                PlayerlessClipPhase = TimedClipPlaybackPhase.None;
                PlayerlessClipRemainingSeconds = 0f;
                _holdNeutralAfterFinish = false;
                _hasActiveFrame = false;
                _playbackFrames = null;
                _playbackUiEvents = null;
                _playbackUiIndex = 0;
                _playbackUiUnscaledElapsed = 0f;
                ResetStaticInputs();
                BeginFreshRecording(SceneManager.GetActiveScene().name);
                ShowToast(stoppedSomething ? "Cancelled & stopped replay" : "Stopped replay");
            }
        }

        private void ArmAndReloadSlot(int slot)
        {
            RestoreCameraControlAfterClip();
            ClearClipOverwriteTarget();
            Scene activeScene = SceneManager.GetActiveScene();
            if (slot == 1)
                ClearLevelRecordsForActiveScene();

            s_PendingReplayActive = false;
            EndedBySceneTransition = false;
            _clipRecordingActive = false;
            _playbackActive = false;
            _playbackIsInPlaceClip = false;
            IsInPlaceClipPlaying = false;
            _holdNeutralAfterFinish = false;
            _hasActiveFrame = false;
            _playbackFrames = null;
            ResetStaticInputs();
            PendingRecordSlot = slot;
            _reloadingScene = true;
            _winObservedInScene = false;
            _winHandledForAttempt = false;

            Time.timeScale = 1f;
            SceneManager.LoadScene(activeScene.buildIndex);
        }

        private void StartInPlaceClipRecording()
        {
            if (_player == null)
                RefreshSceneReferences();

            if (_playbackActive || IsReplaying || IsPlayerlessClipPlaying)
            {
                RestoreCameraControlAfterClip();
                _playbackActive = false;
                _playbackIsInPlaceClip = false;
                _playbackIsPlayerlessClip = false;
                _playbackOriginSceneName = null;
                IsInPlaceClipPlaying = false;
                IsPlayerlessClipPlaying = false;
                PlayerlessClipPhase = TimedClipPlaybackPhase.None;
                PlayerlessClipRemainingSeconds = 0f;
                _holdNeutralAfterFinish = false;
                _hasActiveFrame = false;
                _playbackFrames = null;
                ResetStaticInputs();
            }

            PendingRecordSlot = 0;
            s_PendingReplayActive = false;
            EndedBySceneTransition = false;
            Scene activeScene = SceneManager.GetActiveScene();
            _clipOriginSceneName = activeScene.name;
            _clipStartLevelTime = Time.timeSinceLevelLoad;
            _clipPlayerlessElapsed = 0f;
            _clipHasPlayer = _player != null;
            _clipStartSnapshot = _clipHasPlayer ? CaptureCurrentSnapshot() : default;
            _clipRecordingActive = true;
            _cachedClipBadgeTenths = -1;
            BeginFreshRecording(activeScene.name);
        }

        private void StopAndSaveInPlaceClip()
        {
            if (_clipHasPlayer && _recordedFrames.Count == 0 && _player != null && Time.timeScale > 0f)
                RecordCurrentFixedFrame();

            SaveAndClearActiveInPlaceClip(fallbackSceneName: null, fromSceneChange: false, startFreshBuffer: true, fromPlayModeExit: false);
        }

        private void FlushInPlaceClipOnSceneChange(string fallbackSceneName)
        {
            if (!_clipRecordingActive)
                return;

            SaveAndClearActiveInPlaceClip(fallbackSceneName: fallbackSceneName, fromSceneChange: true, startFreshBuffer: false, fromPlayModeExit: false);
        }

        private void FlushInPlaceClipOnPlayModeExit()
        {
            if (!_clipRecordingActive)
                return;

            SaveAndClearActiveInPlaceClip(
                fallbackSceneName: SceneManager.GetActiveScene().name,
                fromSceneChange: false,
                startFreshBuffer: false,
                fromPlayModeExit: true);
        }

        private void SaveAndClearActiveInPlaceClip(string fallbackSceneName, bool fromSceneChange, bool startFreshBuffer, bool fromPlayModeExit)
        {
            if (!_clipRecordingActive)
                return;

            bool hadPlayer = _clipHasPlayer;
            float recordedUnscaledElapsed = Mathf.Max(_recordingUnscaledElapsed, _clipPlayerlessElapsed);
            float startLevelTime = _clipStartLevelTime;

            _clipRecordingActive = false;
            _clipHasPlayer = true;
            _clipPlayerlessElapsed = 0f;
            _cachedClipBadgeTenths = -1;

            string resolvedScene = !string.IsNullOrEmpty(_clipOriginSceneName)
                ? _clipOriginSceneName
                : (!string.IsNullOrEmpty(_recordingSceneName)
                    ? _recordingSceneName
                    : (!string.IsNullOrEmpty(fallbackSceneName) ? fallbackSceneName : SceneManager.GetActiveScene().name));
            _clipOriginSceneName = null;

            bool isOverwriting = HasOverwriteTarget
                && string.Equals(resolvedScene, s_OverwriteClipScene, StringComparison.Ordinal);

            bool hasValidData = _recordedFrames.Count >= 1 || recordedUnscaledElapsed >= 0.1f;
            if (!hasValidData)
            {
                if (startFreshBuffer)
                    BeginFreshRecording(SceneManager.GetActiveScene().name);

                if (!fromSceneChange && !fromPlayModeExit)
                {
                    if (isOverwriting)
                    {
                        ShowToast(string.Format(
                            CultureInfo.InvariantCulture,
                            "Recording too short; target {0} still armed.",
                            s_OverwriteClipDisplayName));
                    }
                    else
                    {
                        ShowToast(hadPlayer ? "Nothing recorded for clip." : "Clip too short (<0.1s).");
                    }
                }
                return;
            }

            string path;
            string clipName;
            if (isOverwriting)
            {
                path = s_OverwriteClipPath;
                clipName = !string.IsNullOrEmpty(s_OverwriteClipDisplayName)
                    ? s_OverwriteClipDisplayName
                    : ExtractClipDisplayName(resolvedScene, path);
                ClearClipOverwriteTarget();
            }
            else
            {
                path = GetNextClipPath(resolvedScene, out clipName);
            }

            float fixedDuration = _recordedFrames.Count * _recordedFixedDeltaTime;
            float trueUnscaledDuration = Mathf.Max(recordedUnscaledElapsed, fixedDuration);
            int uiEventCount = _recordedUiEvents.Count;
            ReplayFileData fileData = new ReplayFileData
            {
                sceneName = resolvedScene,
                slot = 0,
                fixedDeltaTime = _recordedFixedDeltaTime,
                frameCount = hadPlayer ? _recordedFrames.Count : 0,
                durationSeconds = trueUnscaledDuration,
                isInPlaceClip = true,
                clipName = clipName,
                HasPlayer = hadPlayer,
                ClipStartTime = startLevelTime,
                ClipDuration = trueUnscaledDuration,
                startSnapshot = hadPlayer ? _clipStartSnapshot : default,
                frames = hadPlayer ? _recordedFrames.ToArray() : Array.Empty<ReplayFrame>(),
                UiEvents = _recordedUiEvents.ToArray()
            };

            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllText(path, JsonUtility.ToJson(fileData, false));
            s_LastClipPathByScene[resolvedScene] = path;
            _recordedFrames.Clear();
            _recordedUiEvents.Clear();
            _recordingUnscaledElapsed = 0f;
            ResetUiRecordingDirectionState();
            ClearLatchedEdges();

            if (startFreshBuffer)
                BeginFreshRecording(resolvedScene);

            string verbToast = isOverwriting
                ? (fromSceneChange ? "AUTO-SAVED (OVERWRITE)" : (fromPlayModeExit ? "AUTO-SAVED EXIT (OVERWRITE)" : "OVERWROTE CLIP"))
                : (fromSceneChange ? "AUTO-SAVED CLIP (SCENE CHANGE)" : (fromPlayModeExit ? "AUTO-SAVED CLIP (EXIT)" : "SAVED CLIP"));
            string verbLog = isOverwriting
                ? ((fromSceneChange || fromPlayModeExit) ? "Auto-saved overwrite" : "Overwrote")
                : ((fromSceneChange || fromPlayModeExit) ? "Auto-saved" : "Saved");

            string toastMsg = string.Format(CultureInfo.InvariantCulture, "{0}: {1} ({2:F2}s, {3} UI)", verbToast, clipName, trueUnscaledDuration, uiEventCount);
            if (!fromPlayModeExit)
                ShowToast(toastMsg);

            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "[TrailerReplayManager] {0} {1} ({2:F2}s, {3} UI events) [{4}]",
                verbLog,
                clipName,
                trueUnscaledDuration,
                uiEventCount,
                path));
        }

        private void ReplayLastClipInPlace()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            PendingRecordSlot = 0;
            ClearClipOverwriteTarget();
            EndedBySceneTransition = false;
            _clipRecordingActive = false;

            if (!TryGetLatestClipPath(activeScene.name, out string clipPath))
            {
                ShowToast(string.Format(CultureInfo.InvariantCulture, "No clip found for {0}", activeScene.name));
                return;
            }

            RefreshSceneReferences();
            if (StartClipPlaybackFromFile(clipPath, holdNeutralAfterFinish: false))
            {
                string fileName = Path.GetFileNameWithoutExtension(clipPath);
                ShowToast(string.Format(CultureInfo.InvariantCulture, "Playing clip: {0}", fileName));
            }
        }

        private void SaveFramesToSlot(string sceneName, int slot)
        {
            if (_recordedFrames.Count == 0)
            {
                ShowToast("Nothing recorded to auto-save.");
                return;
            }

            string resolvedScene = string.IsNullOrEmpty(sceneName) ? SceneManager.GetActiveScene().name : sceneName;
            float duration = _recordedFrames.Count * _recordedFixedDeltaTime;
            int uiEventCount = _recordedUiEvents.Count;
            ReplayFileData fileData = new ReplayFileData
            {
                sceneName = resolvedScene,
                slot = slot,
                fixedDeltaTime = _recordedFixedDeltaTime,
                frameCount = _recordedFrames.Count,
                durationSeconds = duration,
                isInPlaceClip = false,
                clipName = string.Empty,
                HasPlayer = true,
                frames = _recordedFrames.ToArray(),
                UiEvents = _recordedUiEvents.ToArray()
            };

            string path = GetReplayPath(resolvedScene, slot);
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            string json = JsonUtility.ToJson(fileData, false);
            File.WriteAllText(path, json);

            string msg = string.Format(
                CultureInfo.InvariantCulture,
                "AUTO-SAVED {0} -> Slot {1} ({2:F2}s, {3} UI)",
                resolvedScene,
                slot,
                duration,
                uiEventCount);
            ShowToast(msg);
            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "[TrailerReplayManager] Saved {0}_slot{1} ({2:F2}s, {3} UI events) [{4}]",
                resolvedScene,
                slot,
                duration,
                uiEventCount,
                path));
        }

        private void ResetUiRecordingDirectionState()
        {
            _heldUiDirection = null;
            _nextUiDirectionRepeatRealtime = 0f;
        }

        private void PollUiEventsThisFrame(float unscaledTime)
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            if (kb == null && pad == null)
            {
                ResetUiRecordingDirectionState();
                return;
            }

            EventSystem events = EventSystem.current;
            GameObject selected = events != null ? events.currentSelectedGameObject : null;
            bool hasSelectedUi = selected != null && selected.activeInHierarchy;
            string selectedName = hasSelectedUi ? selected.name : string.Empty;
            bool allowNavAndSubmit = hasSelectedUi || Time.timeScale <= 0.0001f || !_clipHasPlayer || _player == null;

            if (allowNavAndSubmit)
            {
                ReplayUiActionType? currentDir = ReadUiNavigationDirection(kb, pad);
                if (currentDir.HasValue)
                {
                    float now = Time.realtimeSinceStartup;
                    if (_heldUiDirection != currentDir)
                    {
                        _heldUiDirection = currentDir;
                        _nextUiDirectionRepeatRealtime = now + UiRepeatInitialDelay;
                        _recordedUiEvents.Add(new ReplayUiEvent
                        {
                            UnscaledTime = unscaledTime,
                            ActionType = currentDir.Value,
                            SelectedObjectName = selectedName
                        });
                    }
                    else if (now >= _nextUiDirectionRepeatRealtime)
                    {
                        _nextUiDirectionRepeatRealtime = now + UiRepeatInterval;
                        _recordedUiEvents.Add(new ReplayUiEvent
                        {
                            UnscaledTime = unscaledTime,
                            ActionType = currentDir.Value,
                            SelectedObjectName = selectedName
                        });
                    }
                }
                else
                {
                    ResetUiRecordingDirectionState();
                }

                bool submitPressed = (kb != null && (kb.enterKey.wasPressedThisFrame
                        || kb.numpadEnterKey.wasPressedThisFrame
                        || kb.spaceKey.wasPressedThisFrame))
                    || (pad != null && pad.buttonSouth.wasPressedThisFrame);

                if (submitPressed)
                {
                    _recordedUiEvents.Add(new ReplayUiEvent
                    {
                        UnscaledTime = unscaledTime,
                        ActionType = ReplayUiActionType.Submit,
                        SelectedObjectName = selectedName
                    });
                }
            }
            else
            {
                ResetUiRecordingDirectionState();
            }

            bool pauseOrEscPressed = (kb != null && kb.escapeKey.wasPressedThisFrame)
                || (pad != null && pad.startButton.wasPressedThisFrame);
            bool menuCancelPressed = allowNavAndSubmit && (
                (kb != null && kb.backspaceKey.wasPressedThisFrame)
                || (pad != null && pad.buttonEast.wasPressedThisFrame));

            if (pauseOrEscPressed || menuCancelPressed)
            {
                _recordedUiEvents.Add(new ReplayUiEvent
                {
                    UnscaledTime = unscaledTime,
                    ActionType = ReplayUiActionType.Cancel,
                    SelectedObjectName = selectedName
                });
            }
        }

        private static ReplayUiActionType? ReadUiNavigationDirection(Keyboard kb, Gamepad pad)
        {
            bool up = false;
            bool down = false;
            bool left = false;
            bool right = false;

            if (kb != null)
            {
                up = kb.upArrowKey.isPressed || kb.wKey.isPressed;
                down = kb.downArrowKey.isPressed || kb.sKey.isPressed;
                left = kb.leftArrowKey.isPressed || kb.aKey.isPressed;
                right = kb.rightArrowKey.isPressed || kb.dKey.isPressed;
            }

            if (pad != null)
            {
                Vector2 ls = pad.leftStick.ReadValue();
                Vector2 rs = pad.rightStick.ReadValue();
                up |= pad.dpad.up.isPressed || ls.y > UiStickDeadzone || rs.y > UiStickDeadzone;
                down |= pad.dpad.down.isPressed || ls.y < -UiStickDeadzone || rs.y < -UiStickDeadzone;
                left |= pad.dpad.left.isPressed || ls.x < -UiStickDeadzone || rs.x < -UiStickDeadzone;
                right |= pad.dpad.right.isPressed || ls.x > UiStickDeadzone || rs.x > UiStickDeadzone;
            }

            if (up && !down) return ReplayUiActionType.NavigateUp;
            if (down && !up) return ReplayUiActionType.NavigateDown;
            if (left && !right) return ReplayUiActionType.NavigateLeft;
            if (right && !left) return ReplayUiActionType.NavigateRight;
            return null;
        }

        private void StepPlaybackUiEvents()
        {
            _playbackUiUnscaledElapsed += Time.unscaledDeltaTime;
            FlushPlaybackUiEventsUpTo(_playbackUiUnscaledElapsed);
        }

        private void FlushPlaybackUiEventsUpTo(float maxUnscaledTime)
        {
            while (_playbackActive
                && _playbackUiEvents != null
                && _playbackUiIndex < _playbackUiEvents.Length
                && _playbackUiEvents[_playbackUiIndex].UnscaledTime <= maxUnscaledTime + 0.0001f)
            {
                ReplayUiEvent nextEvent = _playbackUiEvents[_playbackUiIndex];
                _playbackUiIndex++;
                DispatchUiEvent(nextEvent);
            }
        }

        private void DispatchUiEvent(ReplayUiEvent uiEvent)
        {
            EventSystem events = EventSystem.current;
            GameObject selected = events != null ? events.currentSelectedGameObject : null;
            if (selected != null && !selected.activeInHierarchy)
                selected = null;

            if (selected == null && events != null && !string.IsNullOrEmpty(uiEvent.SelectedObjectName))
            {
                GameObject fallback = GameObject.Find(uiEvent.SelectedObjectName);
                if (fallback != null && fallback.activeInHierarchy)
                {
                    Selectable selectable = fallback.GetComponent<Selectable>();
                    if (selectable != null && selectable.IsInteractable())
                    {
                        events.SetSelectedGameObject(fallback);
                        selected = fallback;
                    }
                }
            }

            switch (uiEvent.ActionType)
            {
                case ReplayUiActionType.NavigateUp:
                case ReplayUiActionType.NavigateDown:
                case ReplayUiActionType.NavigateLeft:
                case ReplayUiActionType.NavigateRight:
                    if (selected != null && events != null)
                    {
                        AxisEventData axisData = new AxisEventData(events)
                        {
                            moveDir = ToMoveDirection(uiEvent.ActionType),
                            moveVector = ToMoveVector(uiEvent.ActionType)
                        };
                        ExecuteEvents.Execute(selected, axisData, ExecuteEvents.moveHandler);

                        // CabinetMenu / MainMenu Options sliders read horizontal keys directly when no neighbor is wired.
                        if ((uiEvent.ActionType == ReplayUiActionType.NavigateLeft || uiEvent.ActionType == ReplayUiActionType.NavigateRight)
                            && events.currentSelectedGameObject == selected)
                        {
                            QueueVirtualKeyTap(uiEvent.ActionType == ReplayUiActionType.NavigateLeft ? Key.LeftArrow : Key.RightArrow);
                        }
                    }
                    else
                    {
                        QueueVirtualKeyTap(ToNavigationKey(uiEvent.ActionType));
                    }
                    break;

                case ReplayUiActionType.Submit:
                    if (selected != null && events != null)
                    {
                        BaseEventData submitData = new BaseEventData(events);
                        bool handled = ExecuteEvents.Execute(selected, submitData, ExecuteEvents.submitHandler);
                        if (!handled)
                            QueueVirtualKeyTap(Key.Space);
                    }
                    else
                    {
                        QueueVirtualKeyTap(Key.Space);
                    }
                    break;

                case ReplayUiActionType.Cancel:
                    if (selected != null && events != null)
                    {
                        BaseEventData cancelData = new BaseEventData(events);
                        bool handled = ExecuteEvents.Execute(selected, cancelData, ExecuteEvents.cancelHandler);
                        if (!handled)
                            QueueVirtualKeyTap(Key.Escape);
                    }
                    else
                    {
                        QueueVirtualKeyTap(Key.Escape);
                    }
                    break;
            }
        }

        private static MoveDirection ToMoveDirection(ReplayUiActionType action)
        {
            switch (action)
            {
                case ReplayUiActionType.NavigateUp: return MoveDirection.Up;
                case ReplayUiActionType.NavigateDown: return MoveDirection.Down;
                case ReplayUiActionType.NavigateLeft: return MoveDirection.Left;
                case ReplayUiActionType.NavigateRight: return MoveDirection.Right;
                default: return MoveDirection.None;
            }
        }

        private static Vector2 ToMoveVector(ReplayUiActionType action)
        {
            switch (action)
            {
                case ReplayUiActionType.NavigateUp: return Vector2.up;
                case ReplayUiActionType.NavigateDown: return Vector2.down;
                case ReplayUiActionType.NavigateLeft: return Vector2.left;
                case ReplayUiActionType.NavigateRight: return Vector2.right;
                default: return Vector2.zero;
            }
        }

        private static Key ToNavigationKey(ReplayUiActionType action)
        {
            switch (action)
            {
                case ReplayUiActionType.NavigateUp: return Key.UpArrow;
                case ReplayUiActionType.NavigateDown: return Key.DownArrow;
                case ReplayUiActionType.NavigateLeft: return Key.LeftArrow;
                case ReplayUiActionType.NavigateRight: return Key.RightArrow;
                default: return Key.None;
            }
        }

        private void QueueVirtualKeyTap(Key key)
        {
            if (key == Key.None)
                return;

            Keyboard kb = Keyboard.current ?? InputSystem.GetDevice<Keyboard>();
            if (kb == null)
                return;

            InputSystem.QueueStateEvent(kb, new KeyboardState(key));
            _virtualKeyHeld = key;
            _virtualKeyFramesRemaining = 1;
            _releaseVirtualKeyInLateUpdate = false;
        }

        private void StepPendingVirtualKeyRelease()
        {
            if (_virtualKeyHeld == Key.None)
                return;

            if (_virtualKeyFramesRemaining > 0)
            {
                _virtualKeyFramesRemaining--;
                if (_virtualKeyFramesRemaining == 0)
                    _releaseVirtualKeyInLateUpdate = true;
            }
        }

        private void FlushPendingVirtualKeyReleaseIfReady()
        {
            if (_releaseVirtualKeyInLateUpdate)
            {
                _releaseVirtualKeyInLateUpdate = false;
                FlushVirtualKeyRelease();
            }
        }

        private void FlushVirtualKeyRelease()
        {
            _virtualKeyFramesRemaining = 0;
            _releaseVirtualKeyInLateUpdate = false;
            if (_virtualKeyHeld == Key.None)
                return;

            Keyboard kb = Keyboard.current ?? InputSystem.GetDevice<Keyboard>();
            if (kb != null)
                InputSystem.QueueStateEvent(kb, new KeyboardState());

            _virtualKeyHeld = Key.None;
        }

        private void RequestReplayAndReload(int slot)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            PendingRecordSlot = 0;
            ClearClipOverwriteTarget();
            EndedBySceneTransition = false;
            _clipRecordingActive = false;
            RestoreCameraControlAfterClip();

            if (!HasReplay(activeScene.name, slot))
            {
                ShowToast(string.Format(CultureInfo.InvariantCulture, "No replay found: {0} Slot {1}", activeScene.name, slot));
                return;
            }

            s_PendingReplayScene = activeScene.name;
            s_PendingReplaySlot = slot;
            s_PendingReplayActive = true;
            _reloadingScene = true;

            Time.timeScale = 1f;
            SceneManager.LoadScene(activeScene.buildIndex);
        }

        private static bool TryLoadReplay(string sceneName, int slot, out ReplayFileData data)
        {
            return TryLoadReplayFromFile(GetReplayPath(sceneName, slot), out data);
        }

        public static bool TryLoadReplayFromFile(string path, out ReplayFileData data)
        {
            data = null;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return false;

            string json = File.ReadAllText(path);
            if (string.IsNullOrEmpty(json))
                return false;

            data = JsonUtility.FromJson<ReplayFileData>(json);
            if (data == null)
                return false;

            // Preserve backward compatibility for older JSON files saved before HasPlayer existed.
            if (!json.Contains("\"HasPlayer\"", StringComparison.Ordinal))
                data.HasPlayer = true;

            bool hasPlayerFrames = data.frames != null && data.frames.Length > 0;
            bool hasClipDuration = data.isInPlaceClip && (data.ClipDuration > 0f || data.durationSeconds > 0f);
            return hasPlayerFrames || hasClipDuration;
        }

        private void ShowToast(string message)
        {
            _toastText = message;
            _toastContent = new GUIContent(message);
            _toastUntilRealtime = Time.realtimeSinceStartup + ToastDuration;
        }

        private void OnGUI()
        {
            if (s_BatchArmed)
                return;

            float yOffset = 18f;

            if (!IsReplaying && _clipRecordingActive)
            {
                EnsureBadgeStyles();
                float recSeconds = Mathf.Max(_recordingUnscaledElapsed, _clipHasPlayer ? (_recordedFrames.Count * _recordedFixedDeltaTime) : _clipPlayerlessElapsed);
                int tenths = Mathf.FloorToInt(recSeconds * 10f);
                bool hasOverwrite = HasOverwriteTarget && string.Equals(_clipOriginSceneName, s_OverwriteClipScene, StringComparison.Ordinal);
                string overwriteName = hasOverwrite ? s_OverwriteClipDisplayName : string.Empty;

                if (_clipBadgeContent == null
                    || _cachedClipBadgeTenths != tenths
                    || _cachedClipBadgeHasOverwrite != hasOverwrite
                    || !string.Equals(_cachedClipBadgeOverwriteName, overwriteName, StringComparison.Ordinal))
                {
                    _cachedClipBadgeTenths = tenths;
                    _cachedClipBadgeHasOverwrite = hasOverwrite;
                    _cachedClipBadgeOverwriteName = overwriteName;

                    string prefix = _clipHasPlayer ? "● REC CLIP ({0:F1}s)" : "● REC SCENE CLIP ({0:F1}s)";
                    string suffix = hasOverwrite
                        ? string.Format(CultureInfo.InvariantCulture, " -> {0} — F7 to Stop", overwriteName)
                        : " — F7 to Stop";
                    _clipBadgeContent = new GUIContent(string.Format(CultureInfo.InvariantCulture, prefix + suffix, recSeconds));
                }

                Vector2 badgeSize = _recBadgeStyle.CalcSize(_clipBadgeContent);
                GUI.Box(new Rect(18f, yOffset, badgeSize.x + 8f, badgeSize.y + 4f), _clipBadgeContent, _recBadgeStyle);
                yOffset += badgeSize.y + 12f;
            }
            else if (!IsReplaying && HasOverwriteTarget)
            {
                EnsureBadgeStyles();
                string targetName = string.IsNullOrEmpty(s_OverwriteClipDisplayName) ? "clip" : s_OverwriteClipDisplayName;
                if (_overwriteBadgeContent == null || !string.Equals(_cachedOverwriteTargetName, targetName, StringComparison.Ordinal))
                {
                    _cachedOverwriteTargetName = targetName;
                    _overwriteBadgeContent = new GUIContent(string.Format(
                        CultureInfo.InvariantCulture,
                        "RE-RECORD TARGET: {0} — Press F7 to Start (F8 to Cancel)",
                        targetName));
                }

                Vector2 badgeSize = _targetBadgeStyle.CalcSize(_overwriteBadgeContent);
                GUI.Box(new Rect(18f, yOffset, badgeSize.x + 8f, badgeSize.y + 4f), _overwriteBadgeContent, _targetBadgeStyle);
                yOffset += badgeSize.y + 12f;
            }
            else if (!IsReplaying && PendingRecordSlot > 0)
            {
                EnsureBadgeStyles();
                if (_badgeContent == null || _cachedBadgeSlot != PendingRecordSlot)
                {
                    _cachedBadgeSlot = PendingRecordSlot;
                    string label = PendingRecordSlot == 1
                        ? "● REC SLOT 1 (DIAMONDS)"
                        : (PendingRecordSlot == 2
                            ? "● REC SLOT 2 (FAST)"
                            : string.Format(CultureInfo.InvariantCulture, "● REC SLOT {0}", PendingRecordSlot));
                    _badgeContent = new GUIContent(label);
                }

                Vector2 badgeSize = _recBadgeStyle.CalcSize(_badgeContent);
                GUI.Box(new Rect(18f, yOffset, badgeSize.x + 8f, badgeSize.y + 4f), _badgeContent, _recBadgeStyle);
                yOffset += badgeSize.y + 12f;
            }

            if (!string.IsNullOrEmpty(_toastText) && Time.realtimeSinceStartup <= _toastUntilRealtime)
            {
                EnsureToastStyle();
                GUIContent content = _toastContent ?? (_toastContent = new GUIContent(_toastText));
                Vector2 toastSize = _toastStyle.CalcSize(content);
                GUI.Box(new Rect(18f, yOffset, toastSize.x + 12f, toastSize.y + 6f), content, _toastStyle);
            }
        }

        private void EnsureToastStyle()
        {
            if (_toastStyle != null)
                return;

            _toastStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(14, 14, 8, 8)
            };
            _toastStyle.normal.textColor = Color.white;
        }

        private void EnsureBadgeStyles()
        {
            if (_recBadgeBgTexture == null)
            {
                _recBadgeBgTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _recBadgeBgTexture.SetPixel(0, 0, new Color(0.08f, 0.08f, 0.08f, 0.78f));
                _recBadgeBgTexture.Apply();
            }

            if (_recBadgeStyle == null)
            {
                _recBadgeStyle = new GUIStyle(GUI.skin.box)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(10, 10, 6, 6)
                };
                _recBadgeStyle.normal.textColor = new Color(1f, 0.28f, 0.28f, 1f);
                _recBadgeStyle.normal.background = _recBadgeBgTexture;
            }

            if (_targetBadgeStyle == null)
            {
                _targetBadgeStyle = new GUIStyle(GUI.skin.box)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(10, 10, 6, 6)
                };
                _targetBadgeStyle.normal.textColor = new Color(1f, 0.85f, 0.32f, 1f);
                _targetBadgeStyle.normal.background = _recBadgeBgTexture;
            }
        }
    }
}
#endif
