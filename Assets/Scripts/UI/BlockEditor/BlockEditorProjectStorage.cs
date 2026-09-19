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

    private const float AutoSaveDelaySeconds = 0.4f;
    private static readonly int[] WizardStepRowCounts = { 4, 1, 2, 1, 5 };

    private static readonly string[] PopulationDataKeys =
    {
        BlockEditorPopulationConnector.PopulationKey,
        BlockEditorPopulationConnector.PopulationRegionNameKey,
        BlockEditorPopulationConnector.PopulationUpdatedAtKey,
        "RestaurantCount",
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
        PlayerPrefs.SetString(SnapshotKey, JsonUtility.ToJson(data));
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

        if (hasSido && hasSigungu && hasDong && hasPopulation)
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
        yield return Key("WizardBaseGuestCount", PrefKind.Int);
        yield return Key("WizardManualGuestCount", PrefKind.Int);
        yield return Key("WizardSelectedTeamSizes", PrefKind.String);
        yield return Key("WizardSelectedMenus", PrefKind.String);
        yield return Key("WizardMenuCookTimesJson", PrefKind.String);
        yield return Key("WizardCookTimeCompress", PrefKind.Int);
        yield return Key("WizardMenuEatTimesJson", PrefKind.String);
        yield return Key("WizardEatTimeCompress", PrefKind.Int);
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
