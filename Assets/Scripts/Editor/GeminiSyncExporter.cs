#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

// Read-only project snapshot exporter for Gemini design sessions.
// Writes AI_CONTEXT/GEMINI_SYNC.md without modifying any Unity assets, scenes, or prefabs.
// Menu: Elemento > Export Gemini Sync Snapshot
public static class GeminiSyncExporter
{
    private const string OutputRelativePath = "AI_CONTEXT/GEMINI_SYNC.md";
    private const int GitTimeoutMs = 2000;
    private const int DetailedSceneObjectLimit = 150;

    private static readonly Regex BlockCommentRegex = new Regex(@"/\*[\s\S]*?\*/", RegexOptions.Compiled);
    private static readonly Regex LineCommentRegex = new Regex(@"//[^\r\n]*", RegexOptions.Compiled);
    private static readonly Regex SfxEnumRegex = new Regex(@"\benum\s+SfxType\s*\{([^}]*)\}", RegexOptions.Compiled);
    private static readonly Regex YamlHeaderRegex = new Regex(@"^--- !u!(\d+) &(-?\d+)", RegexOptions.Compiled);
    private static readonly Regex GuidRegex = new Regex(@"guid:\s*([0-9a-fA-F]{32})", RegexOptions.Compiled);
    private static readonly Regex FileIdRegex = new Regex(@"fileID:\s*(-?\d+)", RegexOptions.Compiled);

    [MenuItem("Elemento/Export Gemini Sync Snapshot")]
    private static void ExportFromMenu()
    {
        bool proceed = EditorUtility.DisplayDialog(
            "Export Gemini Sync Snapshot",
            "This will write or overwrite AI_CONTEXT/GEMINI_SYNC.md.\n\n" +
            "Read-only scan: modifies zero Unity assets, scenes, or prefabs.\n\n" +
            "Proceed?",
            "Export",
            "Cancel");

        if (!proceed)
            return;

        ExportSilent();
    }

    // Callable from unity-pipeline without blocking on a modal dialog.
    public static string ExportSilent()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string outputFullPath = Path.Combine(projectRoot, "AI_CONTEXT", "GEMINI_SYNC.md");

        string dir = Path.GetDirectoryName(outputFullPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        StringBuilder sb = new StringBuilder(24 * 1024);
        sb.AppendLine("# GEMINI SYNC SNAPSHOT");
        sb.AppendLine();

        WriteMetaAndOpenScene(sb);
        WriteGitStatus(sb, projectRoot);
        WriteAssetCatalogs(sb, projectRoot);
        WriteCoreChecks(sb, projectRoot);
        WriteOpenSceneSummary(sb);

        File.WriteAllText(outputFullPath, sb.ToString(), new UTF8Encoding(false));
        Debug.Log("Exported " + OutputRelativePath);

        long bytes = new FileInfo(outputFullPath).Length;
        return string.Format(
            CultureInfo.InvariantCulture,
            "Exported {0} ({1:0.0} KB)",
            OutputRelativePath,
            bytes / 1024.0);
    }

    // ------------------------------------------------------------------
    // 1. META & OPEN SCENE
    // ------------------------------------------------------------------
    private static void WriteMetaAndOpenScene(StringBuilder sb)
    {
        Scene activeScene = SceneManager.GetActiveScene();
        string scenePath = string.IsNullOrEmpty(activeScene.path) ? "<untitled>" : activeScene.path;
        string dirtyTag = activeScene.isDirty ? " [dirty]" : "";

        sb.AppendLine("## 1. Meta & Open Scene");
        sb.AppendLine("- **Timestamp:** " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture));
        sb.AppendLine("- **Unity:** " + Application.unityVersion);
        sb.AppendLine("- **Active Scene:** `" + scenePath + "`" + dirtyTag);
        sb.AppendLine("- **Build Settings Scenes:**");

        EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
        if (buildScenes == null || buildScenes.Length == 0)
        {
            sb.AppendLine("  - (none)");
        }
        else
        {
            for (int i = 0; i < buildScenes.Length; i++)
            {
                EditorBuildSettingsScene s = buildScenes[i];
                string state = s.enabled ? "on" : "off";
                sb.AppendLine("  - " + i + " [" + state + "] `" + s.path + "`");
            }
        }

        sb.AppendLine();
    }

    // ------------------------------------------------------------------
    // 2. GIT STATUS (BEST-EFFORT)
    // ------------------------------------------------------------------
    private static void WriteGitStatus(StringBuilder sb, string projectRoot)
    {
        sb.AppendLine("## 2. Git Status");

        if (!TryRunGit(projectRoot, "rev-parse --abbrev-ref HEAD", out string branch, out bool gitMissing))
        {
            if (gitMissing)
            {
                sb.AppendLine("- git not available on PATH");
                sb.AppendLine();
                return;
            }

            sb.AppendLine("- **Branch:** (unavailable)");
        }
        else
        {
            sb.AppendLine("- **Branch:** `" + branch.Trim() + "`");
        }

        if (TryRunGit(projectRoot, "log -n 8 --oneline", out string logOut, out _))
        {
            sb.AppendLine("- **Recent Commits (8):**");
            string[] lines = SplitNonEmptyLines(logOut);
            if (lines.Length == 0)
                sb.AppendLine("  - (none)");
            else
                for (int i = 0; i < lines.Length; i++)
                    sb.AppendLine("  - `" + lines[i] + "`");
        }
        else
        {
            sb.AppendLine("- **Recent Commits:** (unavailable)");
        }

        if (TryRunGit(projectRoot, "status --short", out string statusOut, out _))
        {
            string[] lines = SplitNonEmptyLines(statusOut);
            sb.AppendLine("- **Working Tree (`git status --short`):** " + (lines.Length == 0 ? "clean" : lines.Length + " entries"));
            int cap = Math.Min(lines.Length, 40);
            for (int i = 0; i < cap; i++)
                sb.AppendLine("  - `" + lines[i] + "`");
            if (lines.Length > cap)
                sb.AppendLine("  - ... (+" + (lines.Length - cap) + " more)");
        }
        else
        {
            sb.AppendLine("- **Working Tree:** (unavailable)");
        }

        sb.AppendLine();
    }

    private static bool TryRunGit(string workingDir, string arguments, out string output, out bool gitMissing)
    {
        output = string.Empty;
        gitMissing = false;

        try
        {
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = "git",
                Arguments = arguments,
                WorkingDirectory = workingDir,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            using (Process proc = Process.Start(psi))
            {
                if (proc == null)
                {
                    gitMissing = true;
                    return false;
                }

                Task<string> stdoutTask = proc.StandardOutput.ReadToEndAsync();
                Task<string> stderrTask = proc.StandardError.ReadToEndAsync();

                if (!proc.WaitForExit(GitTimeoutMs))
                {
                    try { proc.Kill(); } catch { }
                    return false;
                }

                Task.WaitAll(new Task[] { stdoutTask, stderrTask }, 500);
                if (proc.ExitCode != 0)
                    return false;

                output = stdoutTask.IsCompleted ? stdoutTask.Result : string.Empty;
                return true;
            }
        }
        catch (Win32Exception)
        {
            gitMissing = true;
            return false;
        }
        catch
        {
            return false;
        }
    }

    // ------------------------------------------------------------------
    // 3. EXACT ASSET CATALOGS
    // ------------------------------------------------------------------
    private static void WriteAssetCatalogs(StringBuilder sb, string projectRoot)
    {
        sb.AppendLine("## 3. Exact Asset Catalogs");
        sb.AppendLine("_Sorted alphabetically. Excludes `Legacy/` and `ThirdParty/`._");
        sb.AppendLine();

        // 3a. Scenes
        List<string> scenes = FindAssetFilesInMatchingDirs(projectRoot, "Assets", "Scenes", ".unity");
        WriteGroupedCatalog(sb, "### Scenes (`.unity`, " + scenes.Count + ")", scenes, stripExtension: true);

        // 3b. Prefabs
        List<string> prefabs = FindAssetFilesInMatchingDirs(projectRoot, "Assets", "Prefabs", ".prefab");
        WriteGroupedCatalog(sb, "### Prefabs (`.prefab`, " + prefabs.Count + ")", prefabs, stripExtension: true);

        // 3c. Materials + shader + flags
        WriteMaterialsCatalog(sb, projectRoot);

        // 3d. WorldData ScriptableObjects
        WriteWorldDataCatalog(sb);

        // 3e. Scripts grouped by subfolder
        List<string> scripts = FindAssetFilesInMatchingDirs(projectRoot, "Assets", "Scripts", ".cs");
        WriteGroupedCatalog(sb, "### Scripts (`.cs`, " + scripts.Count + ")", scripts, stripExtension: false);

        // 3f. Markdown docs (project root + AI_CONTEXT/)
        WriteMarkdownCatalog(sb, projectRoot);
    }

    private static void WriteGroupedCatalog(StringBuilder sb, string heading, List<string> assetPaths, bool stripExtension)
    {
        sb.AppendLine(heading);
        if (assetPaths.Count == 0)
        {
            sb.AppendLine("- (none)");
            sb.AppendLine();
            return;
        }

        SortedDictionary<string, List<string>> byFolder = new SortedDictionary<string, List<string>>(OrdinalIgnoreCaseThenOrdinal.Instance);
        for (int i = 0; i < assetPaths.Count; i++)
        {
            string p = assetPaths[i];
            int slash = p.LastIndexOf('/');
            string folder = slash >= 0 ? p.Substring(0, slash + 1) : "";
            string file = slash >= 0 ? p.Substring(slash + 1) : p;
            if (stripExtension)
                file = Path.GetFileNameWithoutExtension(file);

            if (!byFolder.TryGetValue(folder, out List<string> list))
            {
                list = new List<string>();
                byFolder[folder] = list;
            }
            list.Add(file);
        }

        foreach (KeyValuePair<string, List<string>> kv in byFolder)
        {
            kv.Value.Sort(OrdinalIgnoreCaseThenOrdinal.Instance);
            sb.Append("- `").Append(kv.Key).Append("`: ");
            sb.AppendLine(string.Join(", ", kv.Value));
        }

        sb.AppendLine();
    }

    private static void WriteMaterialsCatalog(StringBuilder sb, string projectRoot)
    {
        List<string> mats = FindAssetFilesInMatchingDirs(projectRoot, "Assets/ART", "Materials", ".mat");

        Dictionary<string, string> shaderToCode = new Dictionary<string, string>(StringComparer.Ordinal);
        List<string> shaderNames = new List<string>();
        List<MaterialEntry> entries = new List<MaterialEntry>(mats.Count);
        int flaggedCount = 0;

        for (int i = 0; i < mats.Count; i++)
        {
            string path = mats[i];
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            string shaderName = (mat != null && mat.shader != null) ? mat.shader.name : "<MISSING_SHADER>";

            List<string> flags = null;
            if (mat == null || mat.shader == null || shaderName == "Hidden/InternalErrorShader")
                AddFlag(ref flags, "BROKEN_SHADER");

            if (IsLegacyShader(mat, shaderName))
                AddFlag(ref flags, "LEGACY_SHADER");

            if (HasBrokenVariantParent(mat, path, projectRoot))
                AddFlag(ref flags, "BROKEN_VARIANT_PARENT");
            else if (mat != null && mat.parent != null && IsExcludedAssetPath(AssetDatabase.GetAssetPath(mat.parent)))
                AddFlag(ref flags, "LEGACY_VARIANT_PARENT");

            if (flags != null)
                flaggedCount++;

            if (!shaderToCode.ContainsKey(shaderName))
            {
                shaderToCode[shaderName] = string.Empty;
                shaderNames.Add(shaderName);
            }

            entries.Add(new MaterialEntry
            {
                Path = path,
                ShaderName = shaderName,
                Flags = flags
            });
        }

        shaderNames.Sort(OrdinalIgnoreCaseThenOrdinal.Instance);
        for (int i = 0; i < shaderNames.Count; i++)
            shaderToCode[shaderNames[i]] = "S" + i;

        sb.AppendLine("### Materials (`.mat`, " + mats.Count + ", flagged: " + flaggedCount + ")");
        if (mats.Count == 0)
        {
            sb.AppendLine("- (none)");
            sb.AppendLine();
            return;
        }

        // Shader legend keeps exact shader names without repeating long URP paths 270 times.
        sb.Append("- **Shaders:** ");
        for (int i = 0; i < shaderNames.Count; i++)
        {
            if (i > 0) sb.Append("; ");
            sb.Append("`S").Append(i).Append("`=").Append(shaderNames[i]);
        }
        sb.AppendLine();

        SortedDictionary<string, List<string>> byFolder = new SortedDictionary<string, List<string>>(OrdinalIgnoreCaseThenOrdinal.Instance);
        for (int i = 0; i < entries.Count; i++)
        {
            MaterialEntry e = entries[i];
            int slash = e.Path.LastIndexOf('/');
            string folder = slash >= 0 ? e.Path.Substring(0, slash + 1) : "";
            string name = Path.GetFileNameWithoutExtension(slash >= 0 ? e.Path.Substring(slash + 1) : e.Path);

            StringBuilder item = new StringBuilder();
            item.Append(name).Append(" [").Append(shaderToCode[e.ShaderName]).Append("]");
            if (e.Flags != null)
            {
                for (int f = 0; f < e.Flags.Count; f++)
                    item.Append(" [!").Append(e.Flags[f]).Append("]");
            }

            if (!byFolder.TryGetValue(folder, out List<string> list))
            {
                list = new List<string>();
                byFolder[folder] = list;
            }
            list.Add(item.ToString());
        }

        foreach (KeyValuePair<string, List<string>> kv in byFolder)
        {
            kv.Value.Sort(OrdinalIgnoreCaseThenOrdinal.Instance);
            sb.Append("- `").Append(kv.Key).Append("`: ");
            sb.AppendLine(string.Join(", ", kv.Value));
        }

        sb.AppendLine();
    }

    private static bool IsLegacyShader(Material mat, string shaderName)
    {
        if (shaderName.IndexOf("Legacy", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        if (mat != null && mat.shader != null)
        {
            string shaderPath = AssetDatabase.GetAssetPath(mat.shader);
            if (!string.IsNullOrEmpty(shaderPath) && IsExcludedAssetPath(shaderPath))
                return true;
        }

        return false;
    }

    private static bool HasBrokenVariantParent(Material mat, string assetPath, string projectRoot)
    {
        if (mat == null)
            return false;

        if (mat.isVariant && mat.parent == null)
            return true;

        if (mat.parent != null)
            return false;

        // Also check YAML m_Parent for a dangling GUID when Unity cleared the live parent reference.
        try
        {
            string fullPath = Path.Combine(projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(fullPath))
            {
                foreach (string line in File.ReadLines(fullPath))
                {
                    if (line.IndexOf("m_Parent:", StringComparison.Ordinal) >= 0)
                        return line.IndexOf("guid:", StringComparison.Ordinal) >= 0;
                }
            }
        }
        catch
        {
            // Best-effort read-only check.
        }

        return false;
    }

    private static void WriteWorldDataCatalog(StringBuilder sb)
    {
        string[] guids = AssetDatabase.FindAssets("t:WorldData");
        List<string> paths = new List<string>();

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (string.IsNullOrEmpty(path) || IsExcludedAssetPath(path))
                continue;
            paths.Add(path);
        }

        paths.Sort(OrdinalIgnoreCaseThenOrdinal.Instance);
        sb.AppendLine("### WorldData Assets (" + paths.Count + ")");
        if (paths.Count == 0)
        {
            sb.AppendLine("- (none)");
            sb.AppendLine();
            return;
        }

        for (int i = 0; i < paths.Count; i++)
        {
            WorldData wd = AssetDatabase.LoadAssetAtPath<WorldData>(paths[i]);
            if (wd != null)
            {
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "- `{0}` (Title: \"{1}\", Prefix: `{2}`, Levels: {3})",
                    paths[i],
                    wd.Title,
                    wd.ScenePrefix,
                    wd.LevelCount));
            }
            else
            {
                sb.AppendLine("- `" + paths[i] + "`");
            }
        }

        sb.AppendLine();
    }

    private static void WriteMarkdownCatalog(StringBuilder sb, string projectRoot)
    {
        List<string> relPaths = new List<string>();

        if (Directory.Exists(projectRoot))
        {
            string[] rootMds = Directory.GetFiles(projectRoot, "*.md", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < rootMds.Length; i++)
                relPaths.Add(Path.GetFileName(rootMds[i]));
        }

        string aiContextDir = Path.Combine(projectRoot, "AI_CONTEXT");
        if (Directory.Exists(aiContextDir))
        {
            string[] ctxMds = Directory.GetFiles(aiContextDir, "*.md", SearchOption.AllDirectories);
            for (int i = 0; i < ctxMds.Length; i++)
            {
                string rel = MakeRelativeForwardSlash(projectRoot, ctxMds[i]);
                if (!IsExcludedAssetPath(rel))
                    relPaths.Add(rel);
            }
        }

        relPaths.Sort(OrdinalIgnoreCaseThenOrdinal.Instance);
        sb.AppendLine("### Markdown Docs (" + relPaths.Count + ")");
        for (int i = 0; i < relPaths.Count; i++)
        {
            string full = Path.Combine(projectRoot, relPaths[i].Replace('/', Path.DirectorySeparatorChar));
            string date = File.Exists(full)
                ? File.GetLastWriteTime(full).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : "unknown";
            sb.AppendLine("- `" + relPaths[i] + "` (" + date + ")");
        }

        sb.AppendLine();
    }

    // ------------------------------------------------------------------
    // 4. KEY CORE CHECKS
    // ------------------------------------------------------------------
    private static void WriteCoreChecks(StringBuilder sb, string projectRoot)
    {
        sb.AppendLine("## 4. Key Core Checks");

        // 4a. Sfx.cs enum parse
        WriteSfxCheck(sb, projectRoot);

        // 4b. LevelCore.prefab read-only inspection
        string levelCoreNextScene = WriteLevelCoreCheck(sb);

        // 4c. LEVEL_TEMPLATE.unity read-only YAML inspection
        WriteLevelTemplateCheck(sb, projectRoot, levelCoreNextScene);

        sb.AppendLine();
    }

    private static void WriteSfxCheck(StringBuilder sb, string projectRoot)
    {
        string sfxRel = "Assets/Scripts/Core/Sfx.cs";
        string sfxFull = Path.Combine(projectRoot, sfxRel.Replace('/', Path.DirectorySeparatorChar));

        if (!File.Exists(sfxFull))
        {
            string scriptsRoot = Path.Combine(projectRoot, "Assets", "Scripts");
            if (Directory.Exists(scriptsRoot))
            {
                string[] found = Directory.GetFiles(scriptsRoot, "Sfx.cs", SearchOption.AllDirectories);
                for (int i = 0; i < found.Length; i++)
                {
                    string candidateRel = MakeRelativeForwardSlash(projectRoot, found[i]);
                    if (!IsExcludedAssetPath(candidateRel))
                    {
                        sfxFull = found[i];
                        sfxRel = candidateRel;
                        break;
                    }
                }
            }
        }

        if (!File.Exists(sfxFull))
        {
            sb.AppendLine("- **Sfx.cs:** not found");
            return;
        }

        string source = File.ReadAllText(sfxFull);
        string noComments = LineCommentRegex.Replace(BlockCommentRegex.Replace(source, ""), "");
        Match match = SfxEnumRegex.Match(noComments);

        if (!match.Success)
        {
            sb.AppendLine("- **Sfx.cs (`" + sfxRel + "`):** `SfxType` enum not found");
            return;
        }

        string body = match.Groups[1].Value;
        string[] rawItems = body.Split(',');
        List<string> enumNames = new List<string>(rawItems.Length);

        for (int i = 0; i < rawItems.Length; i++)
        {
            string entry = rawItems[i].Trim();
            if (string.IsNullOrEmpty(entry))
                continue;

            int eq = entry.IndexOf('=');
            if (eq >= 0)
                entry = entry.Substring(0, eq).Trim();

            if (!string.IsNullOrEmpty(entry))
                enumNames.Add(entry);
        }

        sb.AppendLine("- **SfxType (`" + sfxRel + "`, count: " + enumNames.Count + "):** " + string.Join(", ", enumNames));
    }

    private static string WriteLevelCoreCheck(StringBuilder sb)
    {
        string prefabPath = "Assets/Prefabs/Managers/LevelCore.prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

        if (prefab == null)
        {
            string[] guids = AssetDatabase.FindAssets("LevelCore t:Prefab");
            for (int i = 0; i < guids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!IsExcludedAssetPath(p) && Path.GetFileName(p).Equals("LevelCore.prefab", StringComparison.OrdinalIgnoreCase))
                {
                    prefabPath = p;
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                    break;
                }
            }
        }

        if (prefab == null)
        {
            sb.AppendLine("- **LevelCore.prefab:** not found");
            return null;
        }

        List<string> children = new List<string>(prefab.transform.childCount);
        for (int i = 0; i < prefab.transform.childCount; i++)
        {
            Transform child = prefab.transform.GetChild(i);
            children.Add(child.gameObject.activeSelf ? child.name : child.name + " (inactive)");
        }

        LevelManager lm = prefab.GetComponentInChildren<LevelManager>(true);
        string nextSceneDisplay = lm == null
            ? "<no LevelManager>"
            : (string.IsNullOrEmpty(lm.NextSceneName) ? "\"\" (empty)" : "\"" + lm.NextSceneName + "\"");

        sb.AppendLine("- **LevelCore (`" + prefabPath + "`):**");
        sb.AppendLine("  - Top-level children (" + children.Count + "): " + string.Join(", ", children));
        sb.AppendLine("  - `LevelManager.NextSceneName`: " + nextSceneDisplay);

        return lm != null ? lm.NextSceneName : null;
    }

    private static void WriteLevelTemplateCheck(StringBuilder sb, string projectRoot, string levelCoreNextScene)
    {
        string templateRel = "Assets/Scenes/Templates/LEVEL_TEMPLATE.unity";
        string templateFull = Path.Combine(projectRoot, templateRel.Replace('/', Path.DirectorySeparatorChar));

        if (!File.Exists(templateFull))
        {
            string[] guids = AssetDatabase.FindAssets("LEVEL_TEMPLATE t:Scene");
            for (int i = 0; i < guids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!IsExcludedAssetPath(p) && Path.GetFileName(p).Equals("LEVEL_TEMPLATE.unity", StringComparison.OrdinalIgnoreCase))
                {
                    templateRel = p;
                    templateFull = Path.Combine(projectRoot, p.Replace('/', Path.DirectorySeparatorChar));
                    break;
                }
            }
        }

        if (!File.Exists(templateFull))
        {
            sb.AppendLine("- **LEVEL_TEMPLATE.unity:** not found");
            return;
        }

        // Read-only YAML scan (never opens or modifies any scene in the Editor).
        Dictionary<long, string> goNames = new Dictionary<long, string>();
        Dictionary<long, long> transformToGo = new Dictionary<long, long>();
        Dictionary<long, long> transformToParent = new Dictionary<long, long>();
        Dictionary<long, PrefabYamlInfo> prefabInstances = new Dictionary<long, PrefabYamlInfo>();
        List<long> sceneRootIds = new List<long>();
        bool foundNextSceneInYaml = false;
        string nextSceneValue = null;

        int curClassId = 0;
        long curFileId = 0;
        bool inSceneRootsList = false;
        long pendingTargetFileId = 0;
        string pendingPropertyPath = null;
        PrefabYamlInfo curPrefab = null;

        foreach (string line in File.ReadLines(templateFull))
        {
            Match header = YamlHeaderRegex.Match(line);
            if (header.Success)
            {
                curClassId = int.Parse(header.Groups[1].Value, CultureInfo.InvariantCulture);
                curFileId = long.Parse(header.Groups[2].Value, CultureInfo.InvariantCulture);
                inSceneRootsList = false;
                pendingTargetFileId = 0;
                pendingPropertyPath = null;
                curPrefab = null;

                if (curClassId == 1001)
                {
                    curPrefab = new PrefabYamlInfo();
                    prefabInstances[curFileId] = curPrefab;
                }
                continue;
            }

            if (curClassId == 1)
            {
                if (TryExtractYamlField(line, "  m_Name:", out string goName))
                    goNames[curFileId] = goName;
            }
            else if (curClassId == 4 || curClassId == 224)
            {
                if (line.StartsWith("  m_GameObject:", StringComparison.Ordinal) && TryExtractFileId(line, out long goId))
                    transformToGo[curFileId] = goId;
                else if (line.StartsWith("  m_Father:", StringComparison.Ordinal) && TryExtractFileId(line, out long parentId))
                    transformToParent[curFileId] = parentId;
            }
            else if (curClassId == 114)
            {
                if (TryExtractYamlField(line, "  NextSceneName:", out string directVal))
                {
                    foundNextSceneInYaml = true;
                    nextSceneValue = directVal;
                }
            }
            else if (curClassId == 1001 && curPrefab != null)
            {
                if (line.StartsWith("    m_TransformParent:", StringComparison.Ordinal) && TryExtractFileId(line, out long parentId))
                    curPrefab.TransformParentFileId = parentId;
                else if (line.StartsWith("  m_SourcePrefab:", StringComparison.Ordinal) && TryExtractGuid(line, out string srcGuid))
                    curPrefab.SourcePrefabGuid = srcGuid;
                else if (line.StartsWith("    - target:", StringComparison.Ordinal))
                {
                    pendingPropertyPath = null;
                    TryExtractFileId(line, out pendingTargetFileId);
                }
                else if (TryExtractYamlField(line, "      propertyPath:", out string propPath))
                {
                    pendingPropertyPath = propPath;
                }
                else if (TryExtractYamlField(line, "      value:", out string propVal))
                {
                    if (pendingPropertyPath == "m_Name" && pendingTargetFileId != 0)
                        curPrefab.NameOverrides[pendingTargetFileId] = propVal;
                    else if (pendingPropertyPath == "NextSceneName")
                    {
                        foundNextSceneInYaml = true;
                        nextSceneValue = propVal;
                    }
                    pendingPropertyPath = null;
                }
            }
            else if (curClassId == 1660057539)
            {
                if (line.StartsWith("  m_Roots:", StringComparison.Ordinal))
                {
                    inSceneRootsList = true;
                }
                else if (inSceneRootsList && line.StartsWith("  - ", StringComparison.Ordinal))
                {
                    if (TryExtractFileId(line, out long rootId))
                        sceneRootIds.Add(rootId);
                }
            }
        }

        List<string> roots = new List<string>();
        if (sceneRootIds.Count > 0)
        {
            for (int i = 0; i < sceneRootIds.Count; i++)
                roots.Add(ResolveTemplateRootName(sceneRootIds[i], transformToGo, goNames, prefabInstances));
        }
        else
        {
            foreach (KeyValuePair<long, long> kv in transformToParent)
            {
                if (kv.Value == 0)
                    roots.Add(ResolveTemplateRootName(kv.Key, transformToGo, goNames, prefabInstances));
            }
            foreach (KeyValuePair<long, PrefabYamlInfo> kv in prefabInstances)
            {
                if (kv.Value.TransformParentFileId == 0)
                    roots.Add(ResolveTemplateRootName(kv.Key, transformToGo, goNames, prefabInstances));
            }
        }

        string nextSceneDisplay;
        if (foundNextSceneInYaml)
        {
            nextSceneDisplay = string.IsNullOrEmpty(nextSceneValue)
                ? "\"\" (empty)"
                : "\"" + nextSceneValue + "\"";
        }
        else if (levelCoreNextScene != null)
        {
            nextSceneDisplay = string.IsNullOrEmpty(levelCoreNextScene)
                ? "\"\" (empty, inherited from LevelCore)"
                : "\"" + levelCoreNextScene + "\" (inherited from LevelCore)";
        }
        else
        {
            nextSceneDisplay = "<not found>";
        }

        sb.AppendLine("- **LEVEL_TEMPLATE (`" + templateRel + "`):**");
        sb.AppendLine("  - Top-level objects (" + roots.Count + "): " + string.Join(", ", roots));
        sb.AppendLine("  - `NextSceneName`: " + nextSceneDisplay);
    }

    private static string ResolveTemplateRootName(
        long fileId,
        Dictionary<long, long> transformToGo,
        Dictionary<long, string> goNames,
        Dictionary<long, PrefabYamlInfo> prefabInstances)
    {
        if (transformToGo.TryGetValue(fileId, out long goId) && goNames.TryGetValue(goId, out string goName))
            return goName;

        if (prefabInstances.TryGetValue(fileId, out PrefabYamlInfo pi))
        {
            string prefabPath = !string.IsNullOrEmpty(pi.SourcePrefabGuid)
                ? AssetDatabase.GUIDToAssetPath(pi.SourcePrefabGuid)
                : string.Empty;
            string fallbackName = !string.IsNullOrEmpty(prefabPath)
                ? Path.GetFileNameWithoutExtension(prefabPath)
                : "PrefabInstance#" + fileId;

            if (!string.IsNullOrEmpty(prefabPath))
            {
                GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefabAsset != null &&
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(prefabAsset, out _, out long rootLocalId) &&
                    pi.NameOverrides.TryGetValue(rootLocalId, out string overriddenName) &&
                    !string.IsNullOrEmpty(overriddenName))
                {
                    if (!overriddenName.Equals(fallbackName, StringComparison.Ordinal))
                        return overriddenName + " (prefab: " + fallbackName + ")";
                    return overriddenName;
                }
            }

            return fallbackName;
        }

        return "Object#" + fileId;
    }

    // ------------------------------------------------------------------
    // 5. CURRENTLY OPEN SCENE SUMMARY
    // ------------------------------------------------------------------
    private static void WriteOpenSceneSummary(StringBuilder sb)
    {
        Scene scene = SceneManager.GetActiveScene();
        string sceneLabel = string.IsNullOrEmpty(scene.path) ? scene.name : scene.path;
        GameObject[] roots = scene.IsValid() ? scene.GetRootGameObjects() : Array.Empty<GameObject>();

        int totalObjects = 0;
        for (int i = 0; i < roots.Length; i++)
            totalObjects += CountHierarchy(roots[i].transform);

        sb.AppendLine("## 5. Currently Open Scene Summary");
        sb.AppendLine("- **Scene:** `" + sceneLabel + "` (roots: " + roots.Length + ", total objects: " + totalObjects + ")");
        sb.AppendLine("- **Roots:**");

        if (roots.Length == 0)
        {
            sb.AppendLine("  - (empty)");
        }
        else
        {
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                string activeTag = root.activeSelf ? "" : " [inactive]";
                sb.AppendLine("  - " + root.name + " (children: " + root.transform.childCount + ")" + activeTag);
            }
        }

        bool isLevelOrHub = IsLevelOrHubScene(scene, roots);
        if (isLevelOrHub && totalObjects <= DetailedSceneObjectLimit)
        {
            sb.AppendLine("- **Objects (Level/Hub detail, <= " + DetailedSceneObjectLimit + "):**");
            for (int i = 0; i < roots.Length; i++)
                AppendObjectDetailsRecursive(sb, roots[i].transform, "<root>");
        }
        else if (!isLevelOrHub)
        {
            sb.AppendLine("- _Detailed object list skipped: active scene is not a Level or Hub scene._");
        }
        else
        {
            sb.AppendLine("- _Detailed object list skipped: " + totalObjects + " objects (> " + DetailedSceneObjectLimit + " limit)._");
        }
    }

    private static bool IsLevelOrHubScene(Scene scene, GameObject[] roots)
    {
        string path = scene.path ?? string.Empty;
        string name = scene.name ?? string.Empty;

        if (path.IndexOf("/Levels/", StringComparison.OrdinalIgnoreCase) >= 0 ||
            path.IndexOf("/Hub/", StringComparison.OrdinalIgnoreCase) >= 0 ||
            path.IndexOf("/Templates/", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("HUB", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("LEVEL", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i].GetComponentInChildren<LevelManager>(true) != null)
                return true;
        }

        return false;
    }

    private static void AppendObjectDetailsRecursive(StringBuilder sb, Transform t, string parentName)
    {
        GameObject go = t.gameObject;
        Vector3 pos = t.position;

        sb.Append("  - ").Append(go.name)
          .Append(" | parent: ").Append(parentName);

        if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
        {
            string prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            if (!string.IsNullOrEmpty(prefabPath))
                sb.Append(" | prefab: ").Append(Path.GetFileNameWithoutExtension(prefabPath));
        }

        sb.Append(string.Format(
            CultureInfo.InvariantCulture,
            " | pos: ({0:0.##}, {1:0.##}, {2:0.##})",
            Math.Round(pos.x, 2),
            Math.Round(pos.y, 2),
            Math.Round(pos.z, 2)));

        if (go.TryGetComponent(out NeonBlock block))
        {
            sb.Append(string.Format(
                CultureInfo.InvariantCulture,
                " | NeonBlock.Size: ({0}, {1}, {2})",
                block.Size.x,
                block.Size.y,
                block.Size.z));
        }

        sb.AppendLine();

        for (int i = 0; i < t.childCount; i++)
            AppendObjectDetailsRecursive(sb, t.GetChild(i), go.name);
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------
    private static List<string> FindAssetFilesInMatchingDirs(
        string projectRoot,
        string parentAssetRelPath,
        string targetFolderName,
        string extension)
    {
        List<string> results = new List<string>();
        string parentFull = Path.Combine(projectRoot, parentAssetRelPath.Replace('/', Path.DirectorySeparatorChar));
        if (!Directory.Exists(parentFull))
            return results;

        string[] subDirs = Directory.GetDirectories(parentFull, "*", SearchOption.TopDirectoryOnly);
        for (int d = 0; d < subDirs.Length; d++)
        {
            string dirName = Path.GetFileName(subDirs[d]);
            if (!dirName.Equals(targetFolderName, StringComparison.OrdinalIgnoreCase))
                continue;

            string[] files = Directory.GetFiles(subDirs[d], "*" + extension, SearchOption.AllDirectories);
            for (int f = 0; f < files.Length; f++)
            {
                string rel = MakeRelativeForwardSlash(projectRoot, files[f]);
                if (!IsExcludedAssetPath(rel))
                    results.Add(rel);
            }
        }

        results.Sort(OrdinalIgnoreCaseThenOrdinal.Instance);
        return results;
    }

    private static bool IsExcludedAssetPath(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath))
            return false;

        string normalized = assetPath.Replace('\\', '/');
        string[] parts = normalized.Split('/');
        // Check directory segments (exclude last segment if it is a filename).
        int dirCount = parts.Length - 1;
        for (int i = 0; i < dirCount; i++)
        {
            if (parts[i].Equals("Legacy", StringComparison.OrdinalIgnoreCase) ||
                parts[i].Equals("ThirdParty", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string MakeRelativeForwardSlash(string rootDir, string fullPath)
    {
        string normalizedRoot = rootDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string rel = fullPath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase)
            ? fullPath.Substring(normalizedRoot.Length)
            : fullPath;
        return rel.Replace('\\', '/');
    }

    private static int CountHierarchy(Transform root)
    {
        int count = 1;
        for (int i = 0; i < root.childCount; i++)
            count += CountHierarchy(root.GetChild(i));
        return count;
    }

    private static string[] SplitNonEmptyLines(string text)
    {
        if (string.IsNullOrEmpty(text))
            return Array.Empty<string>();

        string[] raw = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        List<string> list = new List<string>(raw.Length);
        for (int i = 0; i < raw.Length; i++)
        {
            string trimmed = raw[i].TrimEnd();
            if (!string.IsNullOrWhiteSpace(trimmed))
                list.Add(trimmed);
        }
        return list.ToArray();
    }

    private static void AddFlag(ref List<string> flags, string flag)
    {
        if (flags == null)
            flags = new List<string>(2);
        flags.Add(flag);
    }

    private static bool TryExtractYamlField(string line, string prefix, out string value)
    {
        if (line.StartsWith(prefix, StringComparison.Ordinal))
        {
            value = line.Substring(prefix.Length).Trim();
            if (value.Length >= 2 &&
                ((value[0] == '"' && value[value.Length - 1] == '"') ||
                 (value[0] == '\'' && value[value.Length - 1] == '\'')))
            {
                value = value.Substring(1, value.Length - 2);
            }
            return true;
        }

        value = null;
        return false;
    }

    private static bool TryExtractFileId(string line, out long fileId)
    {
        Match m = FileIdRegex.Match(line);
        if (m.Success && long.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out fileId))
            return true;

        fileId = 0;
        return false;
    }

    private static bool TryExtractGuid(string line, out string guid)
    {
        Match m = GuidRegex.Match(line);
        if (m.Success)
        {
            guid = m.Groups[1].Value;
            return true;
        }

        guid = null;
        return false;
    }

    private sealed class MaterialEntry
    {
        public string Path;
        public string ShaderName;
        public List<string> Flags;
    }

    private sealed class PrefabYamlInfo
    {
        public string SourcePrefabGuid;
        public long TransformParentFileId;
        public readonly Dictionary<long, string> NameOverrides = new Dictionary<long, string>();
    }

    private sealed class OrdinalIgnoreCaseThenOrdinal : IComparer<string>
    {
        public static readonly OrdinalIgnoreCaseThenOrdinal Instance = new OrdinalIgnoreCaseThenOrdinal();

        public int Compare(string x, string y)
        {
            int cmp = StringComparer.OrdinalIgnoreCase.Compare(x, y);
            return cmp != 0 ? cmp : StringComparer.Ordinal.Compare(x, y);
        }
    }
}
#endif
