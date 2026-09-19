using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Simulation.UI
{
    internal static class ResultSceneTmpBootstrap
    {
        // RuntimeInitializeOnLoadMethod는 씬이 로드될 때마다가 아니라
        // 게임 시작 시 딱 한 번만 실행됩니다. VRSimulationScene에서
        // SceneManager.LoadScene("ResultScene")으로 나중에 이 씬을 불러오는
        // 경우를 처리하려면 sceneLoaded 이벤트를 구독해서 매번 다시
        // 확인해야 합니다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegisterResultSheetBinding()
        {
            SceneManager.sceneLoaded += (scene, mode) => BindResultSheet();
            BindResultSheet();
        }

        private static void BindResultSheet()
        {
            if (SceneManager.GetActiveScene().name != "ResultScene") return;

            AudioManager.Instance.PlayResultScene();

            TMP_Text title = FindText("Title_Text");
            TMP_Text orders = FindText("Orders_Text");
            TMP_Text menus = FindText("Menus_Text");
            TMP_Text incidents = FindText("Incidents_Text");
            if (!SimulationResultStore.TryLoad(out SimulationResultReport report))
            {
                if (orders != null) orders.text = "시뮬레이션 결과 데이터가 없습니다.";
                return;
            }

            if (title != null)
            {
                string restaurant = string.IsNullOrWhiteSpace(report.restaurantName)
                    ? "결과 보고서"
                    : $"{report.restaurantName} 결과 보고서";
                title.text = string.IsNullOrWhiteSpace(report.location)
                    ? restaurant
                    : $"{restaurant}\n<size=55%>{report.location}</size>";
            }

            if (orders != null)
            {
                float successRate = report.totalOrders <= 0 ? 0f :
                    report.completedOrders * 100f / report.totalOrders;
                orders.text =
                    "<b><size=115%>주문 처리 현황</size></b>\n" +
                    $"전체 주문: {report.totalOrders}건\n" +
                    $"완료한 주문: {report.completedOrders}건 ({successRate:0.#}%)\n" +
                    $"실패한 주문: {report.failedOrders}건";
            }

            if (menus != null) menus.text = BuildMenuText(report);
            if (incidents != null) incidents.text = BuildIncidentText(report);

            StackSections(orders, incidents, menus);
        }

        /// <summary>
        /// VerticalLayoutGroup은 폭이 확정되기 전에 높이를 미리 계산해 버려서
        /// 실제 줄 수와 어긋나는 간격이 생겼습니다. 텍스트를 다 채운 뒤
        /// 실제 폭 기준으로 필요한 높이를 직접 계산해 순서대로 쌓습니다.
        /// </summary>
        private static void StackSections(params TMP_Text[] sections)
        {
            GameObject contentRoot = GameObject.Find("Content_Root");
            if (contentRoot == null) return;

            RectTransform contentRect = contentRoot.GetComponent<RectTransform>();
            VerticalLayoutGroup layoutGroup =
                contentRoot.GetComponent<VerticalLayoutGroup>();
            if (layoutGroup != null) layoutGroup.enabled = false;

            float width = contentRect.rect.width;
            if (width <= 1f) width = 1584f;

            const float spacing = 36f;
            float cursorY = 0f;
            foreach (TMP_Text text in sections)
            {
                if (text == null) continue;
                Vector2 preferred = text.GetPreferredValues(text.text, width, 0f);
                RectTransform rect = text.rectTransform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.sizeDelta = new Vector2(0f, preferred.y);
                rect.anchoredPosition = new Vector2(0f, -cursorY);
                cursorY += preferred.y + spacing;
            }
        }

        private static string BuildMenuText(SimulationResultReport report)
        {
            StringBuilder text = new StringBuilder(
                "<b><size=115%>메뉴별 현황</size></b>\n" +
                "<i>메뉴 | 주문 수 | 매출 비중 | 평균 조리시간 | 실패율</i>");
            if (report.menus == null || report.menus.Count == 0)
                return text.Append("\n- (주문 데이터 없음)").ToString();

            int totalRevenue = 0;
            foreach (SimulationMenuResult menu in report.menus)
                totalRevenue += Mathf.Max(0, menu.revenue);

            foreach (SimulationMenuResult menu in report.menus)
            {
                float share = totalRevenue > 0
                    ? menu.revenue * 100f / totalRevenue
                    : menu.orderCount * 100f / Mathf.Max(1, report.totalOrders);
                float averageCook = menu.orderCount > 0
                    ? menu.totalCookSeconds / menu.orderCount
                    : 0f;
                float failureRate = menu.orderCount > 0
                    ? menu.failedCount * 100f / menu.orderCount
                    : 0f;
                text.Append($"\n{menu.menuName} | {menu.orderCount}건 | " +
                    $"{share:0.#}% | {averageCook:0.#}초 | {failureRate:0.#}%");
            }
            return text.ToString();
        }

        private static string BuildIncidentText(SimulationResultReport report)
        {
            int total = report.resolvedComplaints + report.failedComplaints;
            StringBuilder text = new StringBuilder(
                "<b><size=115%>돌발상황 대처</size></b>\n" +
                $"{total}번 중 {report.resolvedComplaints}번 성공 (실패 {report.failedComplaints}번)\n" +
                "<i>실패 케이스 불만 메시지 로그</i>");
            List<string> failures = report.failureMessages;
            if (failures == null || failures.Count == 0)
                return text.Append("\n- (없음)").ToString();
            foreach (string failure in failures)
                text.Append($"\n- {failure}");
            return text.ToString();
        }

        private static TMP_Text FindText(string objectName)
        {
            GameObject target = GameObject.Find(objectName);
            return target != null ? target.GetComponent<TMP_Text>() : null;
        }
    }
}
