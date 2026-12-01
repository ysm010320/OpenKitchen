using System;
using System.IO;
using SQLite;
using UnityEngine;

/// <summary>
/// 서버 응답 JSON 한 건입니다. 요청 경로가 키이고, ExpiresAt(UTC)이 지나면 쓰지 않고 지웁니다.
/// 백엔드 로컬 DB 설계의 ApiCache 테이블과 같은 구조입니다.
/// </summary>
[Table("ApiCache")]
public class ApiCache
{
    // 요청 경로 (예: /customers/3014053500, /ingredients/KAMIS/411?region=...)
    [PrimaryKey]
    public string CacheKey { get; set; }
    public string Json { get; set; }
    public DateTime ExpiresAt { get; set; }
}

/// <summary>
/// 조회한 서버 응답을 기기 안 SQLite(population.db)에 저장해 두고, 저장 기간 안에서는 다시 씁니다.
///
/// - 저장 기간: 기본 30일. 저장할 때 만료 시각을 정해 두고, 읽을 때 현재 시각(UTC)과 비교합니다.
/// - 실행 후 DB를 처음 열 때 만료된 행을 지웁니다.
/// - 읽기·저장마다 DB를 열고 바로 닫습니다. 연결을 열어 두면 Unity가 스크립트를 다시 올리거나(Play 진입)
///   앱이 꺼질 때 남은 SQLite 객체를 정리하다 크래시가 날 수 있습니다.
/// - DB를 열지 못하면(라이브러리 누락, 파일 손상 등) 캐시가 없는 것처럼 동작해 서버 요청을 그대로 씁니다.
/// - 키에는 서버 주소를 넣지 않아, 서버 주소가 바뀌어도 저장된 값을 씁니다.
/// </summary>
public static class LocalApiCache
{
    public const int DefaultKeepDays = 30;
    private const string DatabaseFileName = "population.db";

    private static bool prepared;
    private static bool openFailed;

    /// <summary>DB를 엽니다. 쓰고 나면 반드시 Dispose 해야 하며, 열지 못하면 null입니다.</summary>
    private static SQLiteConnection Open()
    {
        if (openFailed) return null;

        SQLiteConnection db = null;
        try
        {
            db = new SQLiteConnection(Path.Combine(Application.persistentDataPath, DatabaseFileName));
            if (!prepared)
            {
                db.CreateTable<ApiCache>();
                db.Execute("DELETE FROM ApiCache WHERE ExpiresAt < ?", DateTime.UtcNow);
                prepared = true;
            }
            return db;
        }
        catch (Exception exception)
        {
            db?.Dispose();
            openFailed = true;
            Debug.LogWarning($"[LocalCache] 로컬 DB를 열지 못해 저장 없이 서버만 씁니다: {exception.Message}");
            return null;
        }
    }

    /// <summary>저장 기간 안의 응답이 있으면 true입니다.</summary>
    public static bool TryGet(string cacheKey, out string json)
    {
        json = null;
        if (string.IsNullOrEmpty(cacheKey)) return false;

        using (SQLiteConnection db = Open())
        {
            if (db == null) return false;

            try
            {
                ApiCache row = db.Find<ApiCache>(cacheKey);
                if (row == null || row.ExpiresAt <= DateTime.UtcNow) return false;
                json = row.Json;
                return !string.IsNullOrEmpty(json);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[LocalCache] 로컬 값 읽기 실패: {cacheKey} ({exception.Message})");
                return false;
            }
        }
    }

    /// <summary>응답을 저장합니다. 같은 키가 있으면 덮어쓰고 저장 기간을 새로 시작합니다.</summary>
    public static void Save(string cacheKey, string json, int keepDays = DefaultKeepDays)
    {
        if (string.IsNullOrEmpty(cacheKey) || string.IsNullOrEmpty(json)) return;

        using (SQLiteConnection db = Open())
        {
            if (db == null) return;

            try
            {
                db.InsertOrReplace(new ApiCache
                {
                    CacheKey = cacheKey,
                    Json = json,
                    ExpiresAt = DateTime.UtcNow.AddDays(keepDays)
                });
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[LocalCache] 로컬 저장 실패: {cacheKey} ({exception.Message})");
            }
        }
    }
}
