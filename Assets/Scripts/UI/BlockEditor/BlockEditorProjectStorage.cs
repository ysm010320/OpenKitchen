using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 위자드·메뉴판 설정을 PlayerPrefs 스냅샷으로 통합 저장·복원합니다.
/// </summary>
public static class BlockEditorProjectStorage
{
    public const string SnapshotKey = "BlockEditorProjectSnapshot";
    public const string PendingLoadKey = "BlockEditorProjectLoadPending";

    // 여러 식당(프로젝트) 저장: 목록(이름·지역·저장 시각·순서)과 식당별 스냅샷.
    // SnapshotKey는 "지금 열려 있는 식당"의 스냅샷으로 계속 쓰고, 저장할 때 식당별 칸에도 복사한다.
    public const string ProjectIndexKey = "BlockEditorProjectIndex";
    public const string ActiveProjectIdKey = "BlockEditorActiveProjectId";
    private const string ProjectSnapshotPrefix = "BlockEditorProjectSnapshot_";
    private const string ProjectNameKey = "ProjectName";

    [Serializable]
    public class ProjectInfo
    {
        public string id;
        public string name;
        public string region;
        public string updatedAt;
    }

    [Serializable]
    private class ProjectIndex
    {
        public List<ProjectInfo> projects = new List<ProjectInfo>();
    }

    private const float AutoSaveDelaySeconds = 0.4f;
    // 2단계: 주문 방식, 결제 방식, 손님 대기시간 / 3단계: 조리시간, 조리 방식 / 4단계: 서빙 방식, 식사시간
    private static readonly int[] WizardStepRowCounts = { 4, 3, 2, 2, 5 };

    private static readonly string[] PopulationDataKeys =
    {
        BlockEditorPopulationConnector.PopulationKey,
        BlockEditorPopulationConnector.PopulationRegionNameKey,
        BlockEditorPopulationConnector.PopulationUpdatedAtKey,
        "RestaurantCount",
        BlockEditorPopulationConnector.RestaurantCountEstimatedKey,
        "RestaurantMalePopulation",
        "RestaurantFemalePopulation",
        PopulationGuestCalculator.CorePopulationKey,
        PopulationGuestCalculator.CoreExtraAgesKey
    };

    private static AutoSaveRunner runner;
    private static bool skipNextDisableSave;
    private static bool pendingLoadConsumed;

    private enum PrefKind
    {
        String = 0,
        Int = 1,
        Float = 2
    }

    [Serializable]
    private struct KeySpec
    {
        public string key;
        public PrefKind kind;
    }

    [Serializable]
    private class SnapshotEntry
    {
        public string key;
        public int kind;
        public string stringValue;
        public int intValue;
        public float floatValue;
    }

    [Serializable]
    private class SnapshotData
    {
        public List<SnapshotEntry> entries = new List<SnapshotEntry>();
    }

    public static void ResetPendingLoadGate()
    {
        pendingLoadConsumed = false;
    }

    public static void ClearProjectData()
    {
        ClearRegisteredPrefs();
        PlayerPrefs.DeleteKey(SnapshotKey);
        PlayerPrefs.DeleteKey(PendingLoadKey);
        PlayerPrefs.DeleteKey("BlockSaveData");
        PlayerPrefs.Save();
    }

    public static bool HasSavedSnapshot()
    {
        string json = PlayerPrefs.GetString(SnapshotKey, string.Empty);
        if (string.IsNullOrWhiteSpace(json))
            return false;

        SnapshotData data = JsonUtility.FromJson<SnapshotData>(json);
        return data != null && data.entries != null && data.entries.Count > 0;
    }

    public static void SaveAllBeforeSceneChange()
    {
        skipNextDisableSave = true;
        PrepareForSave();
        SaveAll();
    }

    public static void SaveAllExplicit()
    {
        PrepareForSave();
        SaveAll();
        Debug.Log("[BlockEditorProjectStorage] 프로젝트 설정을 저장했습니다.");
    }

    public static bool ShouldSkipDisableSave()
    {
        if (!skipNextDisableSave)
            return false;

        skipNextDisableSave = false;
        return true;
    }

    public static void SaveSnapshotFromPrefsOnly()
    {
        List<SnapshotEntry> entries = CollectSnapshotEntries();
        WriteSnapshot(entries);
        PlayerPrefs.Save();
        LogSaveVerification(entries.Count);
    }

    public static void SaveAll()
    {
        BlockEditorPopulationConnector.FlushLocationToPrefs();

        BlockEditorRestaurantProfile profile =
            UnityEngine.Object.FindFirstObjectByType<BlockEditorRestaurantProfile>();
        if (profile != null)
            profile.SaveProfile();

        BlockEditorWizardPanel wizard = FindWizardPanel();
        if (wizard != null)
            wizard.FlushWizardToPrefs();

        List<SnapshotEntry> entries = CollectSnapshotEntries();
        WriteSnapshot(entries);
        PlayerPrefs.Save();
        LogSaveVerification(entries.Count);
        WarnIfLocationPopulationMissing();
    }

    public static bool TryRunPendingLoad()
    {
        if (PlayerPrefs.GetInt(PendingLoadKey, 0) != 1)
            return false;

        if (pendingLoadConsumed)
            return true;

        pendingLoadConsumed = true;
        PlayerPrefs.DeleteKey(PendingLoadKey);
        PlayerPrefs.Save();
        LoadAll();
        return true;
    }

    public static bool WasPendingLoadConsumed() => pendingLoadConsumed;

    public static bool ConsumePendingLoadFlag()
    {
        return TryRunPendingLoad() && pendingLoadConsumed;
    }

    public static void LoadAll()
    {
        string snapshotJson = PlayerPrefs.GetString(SnapshotKey, string.Empty);
        ClearRegisteredPrefs();
        RestoreSnapshot(snapshotJson);
        BlockEditorPopulationConnector.SanitizeLocationPrefs();

        BlockEditorRestaurantProfile profile =
            UnityEngine.Object.FindFirstObjectByType<BlockEditorRestaurantProfile>();
        if (profile != null)
            profile.LoadProfileIntoUI();

        BlockEditorPopulationConnector.RefreshFromSavedLocation(forceRebind: true);

        BlockEditorWizardPanel wizard = FindWizardPanel();
        if (wizard != null)
            wizard.RefreshCurrentStep();

        if (profile != null)
            profile.ApplyMenusToBlocks();

        BlockEditorPopulationConnector.RunNormalStartupIfNeeded();

        EnsureRunner();
        if (runner != null)
            runner.ScheduleLoadRetry();
    }

    public static IEnumerator WaitForPendingLoadCompletion()
    {
        if (runner == null)
            yield break;

        yield return runner.WaitForLoadRetry();
    }

    public static void ScheduleAutoSave()
    {
        if (!Application.isPlaying)
            return;

        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName != "BlockEditor" && sceneName != "BlockEditorWizard")
            return;

        EnsureRunner();
        if (runner != null)
            runner.ScheduleSave(AutoSaveDelaySeconds);
    }

    /// <summary>
    /// Play 모드 종료 시 DontDestroyOnLoad AutoSave 호스트를 정리합니다.
    /// Destroy()는 프레임 끝까지 미뤄져 종료 시 잔여 오브젝트로 남으므로 DestroyImmediate를 씁니다.
    /// </summary>
    public static void DestroyRunnerIfExists()
    {
        AutoSaveRunner activeRunner = runner;
        runner = null;
        DestroyAutoSaveHost(activeRunner != null ? activeRunner.gameObject : null);

        // static 참조가 끊긴 고아 오브젝트도 이름/타입으로 제거합니다.
        AutoSaveRunner[] leftovers = UnityEngine.Object.FindObjectsByType<AutoSaveRunner>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < leftovers.Length; i++)
        {
            if (leftovers[i] != null)
                DestroyAutoSaveHost(leftovers[i].gameObject);
        }

        string hostName = nameof(BlockEditorProjectStorage) + "_AutoSave";
        GameObject[] allObjects = Resources.FindObjectsOfTypeAll<GameObject>();
        for (int i = 0; i < allObjects.Length; i++)
        {
            GameObject go = allObjects[i];
            if (go == null || go.name != hostName)
                continue;
            // 씬/DontDestroyOnLoad 인스턴스만 제거 (프로젝트 에셋은 scene이 invalid).
            if (!go.scene.IsValid())
                continue;
            DestroyAutoSaveHost(go);
        }
    }

    private static void DestroyAutoSaveHost(GameObject host)
    {
        if (host == null)
            return;

        UnityEngine.Object.DestroyImmediate(host);
    }

    private static void PrepareForSave()
    {
        BlockEditorRestaurantProfile profile =
            UnityEngine.Object.FindFirstObjectByType<BlockEditorRestaurantProfile>();
        profile?.EnsureUiBound();
    }

    private static BlockEditorWizardPanel FindWizardPanel()
    {
        return UnityEngine.Object.FindFirstObjectByType<BlockEditorWizardPanel>(
            FindObjectsInactive.Include);
    }

    private static void ClearRegisteredPrefs()
    {
        foreach (KeySpec spec in BuildKeyRegistry())
            PlayerPrefs.DeleteKey(spec.key);
    }

    private static List<SnapshotEntry> CollectSnapshotEntries()
    {
        Dictionary<string, SnapshotEntry> previousEntries =
            BlockEditorPopulationConnector.IsPopulationFetchInProgress()
                ? LoadExistingSnapshotEntries()
                : null;

        List<SnapshotEntry> entries = new List<SnapshotEntry>();
        foreach (KeySpec spec in BuildKeyRegistry())
        {
            if (!PlayerPrefs.HasKey(spec.key))
            {
                if (previousEntries != null &&
                    Array.IndexOf(PopulationDataKeys, spec.key) >= 0 &&
                    previousEntries.TryGetValue(spec.key, out SnapshotEntry preserved))
                    entries.Add(preserved);

                continue;
            }

            SnapshotEntry entry = new SnapshotEntry
            {
                key = spec.key,
                kind = (int)spec.kind
            };

            switch (spec.kind)
            {
                case PrefKind.String:
                    entry.stringValue = PlayerPrefs.GetString(spec.key, string.Empty);
                    if (IsLocationKey(spec.key) &&
                        BlockEditorPopulationConnector.IsPlaceholderOption(entry.stringValue))
                        continue;
                    break;
                case PrefKind.Int:
                    entry.intValue = PlayerPrefs.GetInt(spec.key, 0);
                    break;
                case PrefKind.Float:
                    entry.floatValue = PlayerPrefs.GetFloat(spec.key, 0f);
                    break;
            }

            entries.Add(entry);
        }

        return entries;
    }

    private static Dictionary<string, SnapshotEntry> LoadExistingSnapshotEntries()
    {
        var map = new Dictionary<string, SnapshotEntry>();
        string json = PlayerPrefs.GetString(SnapshotKey, string.Empty);
        if (string.IsNullOrWhiteSpace(json))
            return map;

        SnapshotData data = JsonUtility.FromJson<SnapshotData>(json);
        if (data?.entries == null)
            return map;

        foreach (SnapshotEntry entry in data.entries)
            if (entry != null && !string.IsNullOrEmpty(entry.key))
                map[entry.key] = entry;

        return map;
    }

    private static void WriteSnapshot(List<SnapshotEntry> entries)
    {
        SnapshotData data = new SnapshotData { entries = entries };
        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString(SnapshotKey, json);
        WriteActiveProjectSnapshot(json);
    }

    // ---------------- 여러 식당 저장 ----------------

    /// <summary>저장된 식당 목록(사용자가 정한 순서). 예전 단일 저장 데이터는 첫 식당으로 옮긴다.</summary>
    public static List<ProjectInfo> GetProjects()
    {
        MigrateLegacySnapshotIfNeeded();
        return LoadIndex().projects;
    }

    public static string GetActiveProjectId() =>
        PlayerPrefs.GetString(ActiveProjectIdKey, string.Empty);

    /// <summary>새 식당을 목록 맨 위에 추가하고 지금 작업할 식당으로 정한다. 다른 식당 저장은 지우지 않는다.</summary>
    public static ProjectInfo CreateProject(string name)
    {
        MigrateLegacySnapshotIfNeeded();
        ClearProjectData();

        ProjectInfo info = new ProjectInfo
        {
            id = Guid.NewGuid().ToString("N"),
            name = string.IsNullOrWhiteSpace(name) ? "새 식당" : name.Trim(),
            region = string.Empty,
            updatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
        };

        ProjectIndex index = LoadIndex();
        index.projects.Insert(0, info);
        SaveIndex(index);

        PlayerPrefs.SetString(ActiveProjectIdKey, info.id);
        PlayerPrefs.SetString(ProjectNameKey, info.name);
        PlayerPrefs.Save();
        return info;
    }

    // ---------------- 프리셋 (개발자가 미리 만들어 둔 식당 설정) ----------------

    /// <summary>프리셋 JSON(<c>Resources/Presets/*.json</c>) 폴더 이름.</summary>
    public const string PresetResourceFolder = "Presets";

    /// <summary>프리셋 한 개. 눌러서 만들 때마다 이 원본 그대로 새 식당이 만들어진다.</summary>
    public class PresetInfo
    {
        public string name;
        public string region;
        public string snapshotJson;
    }

    [Serializable]
    private class PresetFile
    {
        public string name;
        public string region;
        public List<SnapshotEntry> entries = new List<SnapshotEntry>();
    }

    /// <summary><c>Resources/Presets</c>의 프리셋 파일을 파일 이름순으로 읽는다. 형식이 틀린 파일은 건너뛴다.</summary>
    public static List<PresetInfo> LoadPresets()
    {
        var presets = new List<PresetInfo>();
        TextAsset[] assets = Resources.LoadAll<TextAsset>(PresetResourceFolder);
        Array.Sort(assets, (a, b) => string.CompareOrdinal(a.name, b.name));

        foreach (TextAsset asset in assets)
        {
            PresetFile file = null;
            try
            {
                file = JsonUtility.FromJson<PresetFile>(asset.text);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[BlockEditorProjectStorage] 프리셋 '{asset.name}'을 읽지 못했습니다: {exception.Message}");
            }

            if (file == null || string.IsNullOrWhiteSpace(file.name) ||
                file.entries == null || file.entries.Count == 0)
            {
                Debug.LogWarning($"[BlockEditorProjectStorage] 프리셋 '{asset.name}'에 이름이나 설정이 없어 건너뜁니다.");
                continue;
            }

            presets.Add(new PresetInfo
            {
                name = file.name.Trim(),
                region = file.region ?? string.Empty,
                snapshotJson = JsonUtility.ToJson(new SnapshotData { entries = file.entries })
            });
        }

        return presets;
    }

    /// <summary>
    /// 프리셋 원본 설정으로 새 식당을 만들어 불러오기 목록 맨 위에 추가하고, 위저드가 그 설정을 읽도록 표시한다.
    /// 같은 이름이 이미 있으면 뒤에 숫자를 붙인다(예: "이름 2"). 프리셋 원본은 바뀌지 않는다.
    /// </summary>
    public static ProjectInfo CreateProjectFromPreset(PresetInfo preset)
    {
        if (preset == null || string.IsNullOrWhiteSpace(preset.snapshotJson))
            return null;

        MigrateLegacySnapshotIfNeeded();
        ClearProjectData();

        ProjectIndex index = LoadIndex();
        ProjectInfo info = new ProjectInfo
        {
            id = Guid.NewGuid().ToString("N"),
            name = MakeUniqueProjectName(index, preset.name),
            region = preset.region ?? string.Empty,
            updatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
        };
        index.projects.Insert(0, info);
        SaveIndex(index);

        PlayerPrefs.SetString(ProjectSnapshotPrefix + info.id, preset.snapshotJson);
        PlayerPrefs.SetString(SnapshotKey, preset.snapshotJson);
        PlayerPrefs.SetString(ActiveProjectIdKey, info.id);
        PlayerPrefs.SetString(ProjectNameKey, info.name);
        PlayerPrefs.SetInt(PendingLoadKey, 1);
        ResetPendingLoadGate();
        PlayerPrefs.Save();
        return info;
    }

    private static string MakeUniqueProjectName(ProjectIndex index, string baseName)
    {
        string name = string.IsNullOrWhiteSpace(baseName) ? "새 식당" : baseName.Trim();
        if (!index.projects.Exists(p => p.name == name))
            return name;

        for (int number = 2; ; number++)
        {
            string candidate = name + " " + number;
            if (!index.projects.Exists(p => p.name == candidate))
                return candidate;
        }
    }

    /// <summary>선택한 식당의 저장 내용을 "지금 열린 식당"으로 꺼내고, 위저드에서 불러오도록 표시한다.</summary>
    public static bool OpenProject(string id)
    {
        ProjectInfo info = LoadIndex().projects.Find(p => p.id == id);
        if (info == null)
            return false;

        string json = PlayerPrefs.GetString(ProjectSnapshotPrefix + id, string.Empty);
        if (string.IsNullOrWhiteSpace(json))
            PlayerPrefs.DeleteKey(SnapshotKey);
        else
            PlayerPrefs.SetString(SnapshotKey, json);

        PlayerPrefs.SetString(ActiveProjectIdKey, id);
        PlayerPrefs.SetString(ProjectNameKey, info.name);
        PlayerPrefs.SetInt(PendingLoadKey, 1);
        ResetPendingLoadGate();
        PlayerPrefs.Save();
        return true;
    }

    /// <summary>목록에서 식당 순서를 위(-1)/아래(+1)로 옮긴다.</summary>
    public static bool MoveProject(string id, int delta)
    {
        ProjectIndex index = LoadIndex();
        int from = index.projects.FindIndex(p => p.id == id);
        int to = from + delta;
        if (from < 0 || to < 0 || to >= index.projects.Count)
            return false;

        ProjectInfo moving = index.projects[from];
        index.projects.RemoveAt(from);
        index.projects.Insert(to, moving);
        SaveIndex(index);
        PlayerPrefs.Save();
        return true;
    }

    /// <summary>끌어서 바꾼 목록 순서(id 순서)를 저장한다. 목록에 없는 id는 무시하고, 빠진 식당은 뒤에 붙인다.</summary>
    public static void SetProjectOrder(List<string> orderedIds)
    {
        if (orderedIds == null) return;
        ProjectIndex index = LoadIndex();
        var reordered = new List<ProjectInfo>();
        foreach (string id in orderedIds)
        {
            ProjectInfo info = index.projects.Find(p => p.id == id);
            if (info != null && !reordered.Contains(info)) reordered.Add(info);
        }
        foreach (ProjectInfo info in index.projects)
            if (!reordered.Contains(info)) reordered.Add(info);

        index.projects = reordered;
        SaveIndex(index);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// 식당을 목록과 저장소에서 지운다. 지금 작업 중인 식당이면 작업용 설정도 비운다.
    /// (마지막 시뮬레이션 실행 기록인 SimulationData는 건드리지 않는다.)
    /// </summary>
    public static bool DeleteProject(string id)
    {
        ProjectIndex index = LoadIndex();
        int removed = index.projects.RemoveAll(p => p.id == id);
        if (removed == 0)
            return false;

        SaveIndex(index);
        PlayerPrefs.DeleteKey(ProjectSnapshotPrefix + id);

        if (GetActiveProjectId() == id)
        {
            ClearProjectData();
            PlayerPrefs.DeleteKey(ActiveProjectIdKey);
            PlayerPrefs.DeleteKey(ProjectNameKey);
        }

        PlayerPrefs.Save();
        return true;
    }

    private static void WriteActiveProjectSnapshot(string json)
    {
        string id = GetActiveProjectId();
        if (string.IsNullOrEmpty(id))
        {
            MigrateLegacySnapshotIfNeeded();
            id = GetActiveProjectId();
            if (string.IsNullOrEmpty(id))
                return;
        }

        PlayerPrefs.SetString(ProjectSnapshotPrefix + id, json);

        ProjectIndex index = LoadIndex();
        ProjectInfo info = index.projects.Find(p => p.id == id);
        if (info == null)
        {
            info = new ProjectInfo { id = id, name = PlayerPrefs.GetString(ProjectNameKey, "내 식당") };
            index.projects.Insert(0, info);
        }
        info.updatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        string region = CurrentRegionLabel();
        if (!string.IsNullOrEmpty(region))
            info.region = region;
        SaveIndex(index);
    }

    /// <summary>예전(식당 1개) 저장 데이터가 있으면 목록의 첫 식당으로 옮긴다.</summary>
    private static void MigrateLegacySnapshotIfNeeded()
    {
        ProjectIndex index = LoadIndex();
        if (index.projects.Count > 0)
            return;
        if (!HasSavedSnapshot() && string.IsNullOrWhiteSpace(PlayerPrefs.GetString(ProjectNameKey, string.Empty)))
            return;

        ProjectInfo info = new ProjectInfo
        {
            id = Guid.NewGuid().ToString("N"),
            name = PlayerPrefs.GetString(ProjectNameKey, "내 식당"),
            region = CurrentRegionLabel(),
            updatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
        };
        index.projects.Add(info);
        SaveIndex(index);

        string json = PlayerPrefs.GetString(SnapshotKey, string.Empty);
        if (!string.IsNullOrWhiteSpace(json))
            PlayerPrefs.SetString(ProjectSnapshotPrefix + info.id, json);
        PlayerPrefs.SetString(ActiveProjectIdKey, info.id);
        PlayerPrefs.Save();
    }

    private static string CurrentRegionLabel()
    {
        string region = PlayerPrefs.GetString(BlockEditorPopulationConnector.PopulationRegionNameKey, string.Empty);
        if (!string.IsNullOrWhiteSpace(region))
            return region;

        var parts = new List<string>();
        foreach (string key in new[]
                 {
                     BlockEditorRestaurantProfile.LocationSidoKey,
                     BlockEditorRestaurantProfile.LocationSigunguKey,
                     BlockEditorRestaurantProfile.LocationDetailKey
                 })
        {
            string value = PlayerPrefs.GetString(key, string.Empty);
            if (!string.IsNullOrWhiteSpace(value) && !BlockEditorPopulationConnector.IsPlaceholderOption(value))
                parts.Add(value);
        }
        return string.Join(" ", parts);
    }

    private static ProjectIndex LoadIndex()
    {
        string json = PlayerPrefs.GetString(ProjectIndexKey, string.Empty);
        ProjectIndex index = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<ProjectIndex>(json);
        if (index == null) index = new ProjectIndex();
        if (index.projects == null) index.projects = new List<ProjectInfo>();
        index.projects.RemoveAll(p => p == null || string.IsNullOrEmpty(p.id));
        return index;
    }

    private static void SaveIndex(ProjectIndex index)
    {
        PlayerPrefs.SetString(ProjectIndexKey, JsonUtility.ToJson(index));
    }

    private static void RestoreSnapshot(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return;

        SnapshotData data = JsonUtility.FromJson<SnapshotData>(json);
        if (data == null || data.entries == null)
            return;

        foreach (SnapshotEntry entry in data.entries)
        {
            if (entry == null || string.IsNullOrEmpty(entry.key))
                continue;

            switch ((PrefKind)entry.kind)
            {
                case PrefKind.String:
                    if (IsLocationKey(entry.key) &&
                        BlockEditorPopulationConnector.IsPlaceholderOption(entry.stringValue))
                        continue;

                    PlayerPrefs.SetString(entry.key, entry.stringValue ?? string.Empty);
                    break;
                case PrefKind.Int:
                    PlayerPrefs.SetInt(entry.key, entry.intValue);
                    break;
                case PrefKind.Float:
                    PlayerPrefs.SetFloat(entry.key, entry.floatValue);
                    break;
            }
        }
    }

    private static bool IsLocationKey(string key)
    {
        return key == BlockEditorRestaurantProfile.LocationSidoKey ||
               key == BlockEditorRestaurantProfile.LocationSigunguKey ||
               key == BlockEditorRestaurantProfile.LocationDetailKey;
    }

    private static void LogSaveVerification(int entryCount)
    {
        bool hasMenu = PlayerPrefs.HasKey(BlockEditorRestaurantProfile.MenuCatalogKey);
        bool hasLocation = PlayerPrefs.HasKey(BlockEditorRestaurantProfile.LocationSidoKey) &&
                           !BlockEditorPopulationConnector.IsPlaceholderOption(
                               PlayerPrefs.GetString(
                                   BlockEditorRestaurantProfile.LocationSidoKey, string.Empty));
        bool hasPopulation = PlayerPrefs.GetInt(BlockEditorPopulationConnector.PopulationKey, 0) > 0;

        Debug.Log(
            $"[BlockEditorProjectStorage] 스냅샷 저장: entries={entryCount}, " +
            $"menu={hasMenu}, location={hasLocation}, population={hasPopulation}");
    }

    private static void WarnIfLocationPopulationMissing()
    {
        bool hasSido = PlayerPrefs.HasKey(BlockEditorRestaurantProfile.LocationSidoKey) &&
                       !BlockEditorPopulationConnector.IsPlaceholderOption(
                           PlayerPrefs.GetString(BlockEditorRestaurantProfile.LocationSidoKey, string.Empty));
        bool hasSigungu = PlayerPrefs.HasKey(BlockEditorRestaurantProfile.LocationSigunguKey) &&
                         !BlockEditorPopulationConnector.IsPlaceholderOption(
                             PlayerPrefs.GetString(BlockEditorRestaurantProfile.LocationSigunguKey, string.Empty));
        bool hasDong = PlayerPrefs.HasKey(BlockEditorRestaurantProfile.LocationDetailKey) &&
                       !BlockEditorPopulationConnector.IsPlaceholderOption(
                           PlayerPrefs.GetString(BlockEditorRestaurantProfile.LocationDetailKey, string.Empty));
        bool hasPopulation = PlayerPrefs.GetInt(BlockEditorPopulationConnector.PopulationKey, 0) > 0;

        // 세종처럼 시/군/구가 없는 시도는 시/군/구 저장값이 없어도 정상이다.
        bool sigunguSatisfied = hasSigungu ||
            (PopulationRegionDatabase.TryLoad(out _) &&
             !PopulationRegionDatabase.HasSigungu(PlayerPrefs.GetString(
                 BlockEditorRestaurantProfile.LocationSidoKey, string.Empty)));
        if (hasSido && sigunguSatisfied && hasDong && hasPopulation)
            return;

        Debug.LogWarning(
            "[BlockEditorProjectStorage] 저장된 Location/인구 데이터가 없습니다. " +
            "Location을 선택하고 인구 API가 완료된 뒤 돌아가기를 눌러 주세요.");
    }

    private static IEnumerable<KeySpec> BuildKeyRegistry()
    {
        yield return Key(BlockEditorRestaurantProfile.RestaurantNameKey, PrefKind.String);
        yield return Key(BlockEditorRestaurantProfile.LocationSidoKey, PrefKind.String);
        yield return Key(BlockEditorRestaurantProfile.LocationSigunguKey, PrefKind.String);
        yield return Key(BlockEditorRestaurantProfile.LocationDetailKey, PrefKind.String);
        yield return Key(BlockEditorRestaurantProfile.MenuCatalogKey, PrefKind.String);

        yield return Key("WizardGuestSourceMode", PrefKind.String);
        yield return Key("WizardGuestCorrectionFlags", PrefKind.String);
        yield return Key("WizardDaejeonOpenQuarter", PrefKind.Int);
        yield return Key("WizardDaejeonCloseQuarter", PrefKind.Int);
        yield return Key("WizardTimeInputMode", PrefKind.String);
        yield return Key("WizardTimeCompress", PrefKind.Int);
        yield return Key(BlockEditorWizardPanel.GuestWaitUseDirectKey, PrefKind.Int);
        yield return Key(BlockEditorWizardPanel.GuestWaitDirectMinutesKey, PrefKind.Int);
        yield return Key(BlockEditorWizardPanel.SpawnUseDirectKey, PrefKind.Int);
        yield return Key(BlockEditorWizardPanel.SpawnDirectMinutesKey, PrefKind.Int);
        yield return Key(BlockEditorWizardPanel.SpawnRandomKey, PrefKind.Int);
        yield return Key("WizardSalesLevelPercent", PrefKind.Int);
        yield return Key("WizardSalesUseDirectTeams", PrefKind.Int);
        yield return Key("WizardSalesDirectTeams", PrefKind.Int);
        yield return Key("WizardDayInputMode", PrefKind.String);
        yield return Key("WizardBaseGuestCount", PrefKind.Int);
        yield return Key("WizardManualGuestCount", PrefKind.Int);
        yield return Key("WizardSelectedTeamSizes", PrefKind.String);
        yield return Key("WizardSelectedMenus", PrefKind.String);
        yield return Key("WizardMenuCookTimesJson", PrefKind.String);
        yield return Key("WizardMenuEatTimesJson", PrefKind.String);
        yield return Key("WizardComplaintMessage", PrefKind.String);

        yield return Key("WizardTotalGuestCount", PrefKind.Int);
        yield return Key("WizardSpawnInterval", PrefKind.Float);
        yield return Key("WizardTotalPopulation", PrefKind.Int);

        yield return Key(BlockEditorPopulationConnector.RegionCodeKey, PrefKind.String);
        yield return Key(BlockEditorPopulationConnector.PopulationKey, PrefKind.Int);
        yield return Key(BlockEditorPopulationConnector.PopulationRegionNameKey, PrefKind.String);
        yield return Key(BlockEditorPopulationConnector.PopulationUpdatedAtKey, PrefKind.String);
        yield return Key(BlockEditorPopulationConnector.PopulationStatusKey, PrefKind.String);
        yield return Key("RestaurantCount", PrefKind.Int);
        yield return Key(BlockEditorPopulationConnector.RestaurantCountEstimatedKey, PrefKind.Int);
        yield return Key("RestaurantMalePopulation", PrefKind.Int);
        yield return Key("RestaurantFemalePopulation", PrefKind.Int);
        yield return Key(PopulationGuestCalculator.CorePopulationKey, PrefKind.Int);
        yield return Key(PopulationGuestCalculator.CoreExtraAgesKey, PrefKind.String);

        yield return Key("WizardStepLayout_NoCookFoodPage_v1", PrefKind.Int);
        yield return Key("WizardStepLayout_NoWaitPage_v1", PrefKind.Int);

        for (int step = 0; step < WizardStepRowCounts.Length; step++)
        {
            for (int row = 0; row < WizardStepRowCounts[step]; row++)
            {
                yield return Key($"RestaurantWizard_S{step}_R{row}", PrefKind.Int);
                yield return Key($"RestaurantWizard_S{step}_R{row}_Value", PrefKind.String);
            }
        }
    }

    private static KeySpec Key(string key, PrefKind kind) =>
        new KeySpec { key = key, kind = kind };

    private static void EnsureRunner()
    {
        if (runner != null)
            return;

        if (!Application.isPlaying)
            return;

        GameObject host = new GameObject(nameof(BlockEditorProjectStorage) + "_AutoSave");
        UnityEngine.Object.DontDestroyOnLoad(host);
        runner = host.AddComponent<AutoSaveRunner>();
    }

    private sealed class AutoSaveRunner : MonoBehaviour
    {
        private Coroutine pendingSave;
        private Coroutine pendingLoadRetry;
        private bool loadRetryCompleted = true;

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnDestroy()
        {
            if (runner == this)
                runner = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            CancelPendingSave();
        }

        public void ScheduleSave(float delaySeconds)
        {
            CancelPendingSave();
            pendingSave = StartCoroutine(DebouncedSave(delaySeconds));
        }

        public void ScheduleLoadRetry()
        {
            if (pendingLoadRetry != null)
                StopCoroutine(pendingLoadRetry);

            loadRetryCompleted = false;
            pendingLoadRetry = StartCoroutine(LoadRetryNextFrame());
        }

        public IEnumerator WaitForLoadRetry()
        {
            while (!loadRetryCompleted)
                yield return null;
        }

        private IEnumerator LoadRetryNextFrame()
        {
            yield return null;
            pendingLoadRetry = null;

            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName == "BlockEditor" || sceneName == "BlockEditorWizard")
            {
                yield return BlockEditorPopulationConnector.RefreshFromSavedLocationUntilReady();
                BlockEditorPopulationConnector.RunNormalStartupIfNeeded();

                BlockEditorWizardPanel wizard = FindWizardPanel();
                if (wizard != null)
                    wizard.RefreshCurrentStep();
            }

            loadRetryCompleted = true;
        }

        private void CancelPendingSave()
        {
            if (pendingSave == null)
                return;

            StopCoroutine(pendingSave);
            pendingSave = null;
        }

        private IEnumerator DebouncedSave(float delaySeconds)
        {
            yield return new WaitForSeconds(delaySeconds);
            pendingSave = null;

            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName != "BlockEditor" && sceneName != "BlockEditorWizard")
                yield break;

            SaveAll();
        }
    }
}
