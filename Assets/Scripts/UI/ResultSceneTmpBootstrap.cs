using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Simulation.UI
{
    internal static class ResultSceneTmpBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BindResultSheet()
        {
            if (SceneManager.GetActiveScene().name != "ResultScene") return;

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
                    "완료한 주문 수 / 실패한 주문 수\n" +
                    $"전체 주문: {report.totalOrders}건\n" +
                    $"완료한 주문: {report.completedOrders}건 ({successRate:0.#}%)\n" +
                    $"실패한 주문: {report.failedOrders}건";
            }

            if (menus != null) menus.text = BuildMenuText(report);
            if (incidents != null) incidents.text = BuildIncidentText(report);
        }

        private static string BuildMenuText(SimulationResultReport report)
        {
            StringBuilder text = new StringBuilder(
                "메뉴별 현황\n메뉴 | 주문 수 | 매출 비중 | 평균 조리시간 | 실패율");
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
                $"돌발상황 대처\n{total}번 중 {report.resolvedComplaints}번 성공\n" +
                $"실패: {report.failedComplaints}번\n실패 케이스 불만 메시지 로그:");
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
