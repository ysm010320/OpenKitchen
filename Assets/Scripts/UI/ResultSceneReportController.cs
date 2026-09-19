using System.Collections.Generic;
using System.Text;
using NodeSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

namespace Simulation.UI
{
    /// <summary>
    /// 결과 보고서를 "그래프 위 + 설명 아래" 형태의 페이지 4장(주문/매출/메뉴/돌발상황)으로
    /// 나눠서 보여주고, 오른손 컨트롤러 A 버튼(primaryButton)으로 다음 페이지로
    /// 넘어가게 합니다.
    /// </summary>
    internal sealed class ResultSceneReportController : MonoBehaviour
    {
        private readonly List<GameObject> pageRoots = new List<GameObject>();
        private TMP_Text pageIndicatorText;
        private int currentPage;
        private bool aButtonWasPressed;

        public void Setup(SimulationResultReport report, RectTransform contentRoot,
            TMP_Text ordersText, TMP_Text menusText, TMP_Text incidentsText)
        {
            ClearExisting();
            currentPage = 0;

            BuildOrdersPage(report, contentRoot, ordersText);
            BuildRevenuePage(report, contentRoot);
            BuildMenusPage(report, contentRoot, menusText);
            BuildIncidentsPage(report, contentRoot, incidentsText);
            EnsurePageIndicator(contentRoot);

            ShowPage(0);
        }

        private void Update()
        {
            InputDevice rightDevice = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            bool pressed =
                rightDevice.isValid &&
                rightDevice.TryGetFeatureValue(CommonUsages.primaryButton, out bool value) &&
                value;

            if (pressed && !aButtonWasPressed)
                NextPage();

            aButtonWasPressed = pressed;
        }

        private void NextPage()
        {
            if (pageRoots.Count == 0) return;
            currentPage = Mathf.Min(currentPage + 1, pageRoots.Count - 1);
            ShowPage(currentPage);
        }

        private void ShowPage(int index)
        {
            for (int i = 0; i < pageRoots.Count; i++)
                pageRoots[i].SetActive(i == index);

            if (pageIndicatorText == null) return;

            bool isLast = index >= pageRoots.Count - 1;
            pageIndicatorText.text = $"{index + 1} / {pageRoots.Count}" +
                (isLast ? string.Empty : "   (컨트롤러 A: 다음)");
        }

        private void ClearExisting()
        {
            foreach (GameObject page in pageRoots)
                if (page != null) Destroy(page);
            pageRoots.Clear();

            if (pageIndicatorText != null)
            {
                Destroy(pageIndicatorText.gameObject);
                pageIndicatorText = null;
            }
        }

        // ---------------- 주문 처리 현황 ----------------
        private void BuildOrdersPage(SimulationResultReport report, RectTransform contentRoot,
            TMP_Text ordersText)
        {
            GameObject page = CreatePageRoot("OrdersPage", contentRoot);

            GameObject metaObj = new GameObject("PlayMeta", typeof(RectTransform));
            RectTransform metaRect = metaObj.GetComponent<RectTransform>();
            metaRect.SetParent(page.transform, false);
            metaRect.anchorMin = new Vector2(0.06f, 0.86f);
            metaRect.anchorMax = new Vector2(0.94f, 0.98f);
            metaRect.offsetMin = Vector2.zero;
            metaRect.offsetMax = Vector2.zero;
            TextMeshProUGUI metaTmp = metaObj.AddComponent<TextMeshProUGUI>();
            metaTmp.font = TMPUIRuntimeConverter.KoreanFont;
            metaTmp.fontSize = 40;
            metaTmp.fontStyle = FontStyles.Bold;
            metaTmp.color = CaptionColor;
            metaTmp.alignment = TextAlignmentOptions.Center;
            metaTmp.text =
                $"시간대: {report.timeSlotLabel}      플레이 시간: {FormatPlaySeconds(report.playSeconds)}";

            float successRate = report.totalOrders <= 0 ? 0f :
                report.completedOrders * 100f / report.totalOrders;

            CreatePieGauge(page.transform, "주문 성공률", successRate,
                new Vector2(0.32f, 0.48f), new Vector2(0.68f, 0.83f));

            ordersText.text =
                "<b><size=115%>주문 처리 현황</size></b>\n" +
                $"전체 주문: {report.totalOrders}건\n" +
                $"완료한 주문: {report.completedOrders}건 ({successRate:0.#}%)\n" +
                $"실패한 주문: {report.failedOrders}건";
            ReparentInto(ordersText.rectTransform, page.transform,
                new Vector2(0.08f, 0.06f), new Vector2(0.92f, 0.45f));

            pageRoots.Add(page);
        }

        private static string FormatPlaySeconds(float seconds)
        {
            int totalSeconds = Mathf.Max(0, Mathf.RoundToInt(seconds));
            int minutes = totalSeconds / 60;
            int remainderSeconds = totalSeconds % 60;
            return $"{minutes}분 {remainderSeconds}초";
        }

        // ---------------- 매출 현황 (원래 벌어야 할 매출 vs 실제 매출) ----------------
        private void BuildRevenuePage(SimulationResultReport report, RectTransform contentRoot)
        {
            GameObject page = CreatePageRoot("RevenuePage", contentRoot);

            CreateComparisonBars(page.transform,
                "원래 벌어야 할 매출", report.expectedRevenue,
                "실제 매출", report.actualRevenue,
                new Vector2(0.10f, 0.56f), new Vector2(0.90f, 0.92f));

            int lost = Mathf.Max(0, report.expectedRevenue - report.actualRevenue);
            float achievedRate = report.expectedRevenue <= 0 ? 0f :
                report.actualRevenue * 100f / report.expectedRevenue;

            GameObject textObj = new GameObject("RevenueText", typeof(RectTransform));
            RectTransform textRect = textObj.GetComponent<RectTransform>();
            textRect.SetParent(page.transform, false);
            textRect.anchorMin = new Vector2(0.08f, 0.10f);
            textRect.anchorMax = new Vector2(0.92f, 0.50f);
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();
            text.font = TMPUIRuntimeConverter.KoreanFont;
            text.fontSize = 30;
            text.color = CaptionColor;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.text =
                "<b><size=115%>매출 현황</size></b>\n" +
                $"원래 벌어야 할 매출: {report.expectedRevenue:N0}원\n" +
                $"실제 매출: {report.actualRevenue:N0}원 ({achievedRate:0.#}%)\n" +
                $"손님이 먹지 않고 나가서 놓친 매출: {lost:N0}원";

            pageRoots.Add(page);
        }

        // ---------------- 메뉴별 현황 ----------------
        private void BuildMenusPage(SimulationResultReport report, RectTransform contentRoot,
            TMP_Text menusText)
        {
            GameObject page = CreatePageRoot("MenusPage", contentRoot);

            if (report.menus != null && report.menus.Count > 0)
            {
                int totalRevenue = 0;
                foreach (SimulationMenuResult menu in report.menus)
                    totalRevenue += Mathf.Max(0, menu.revenue);

                // 매출 비중이 큰 순서로 최대 4개 + 나머지는 "기타"로 묶어
                // 하나의 원그래프 조각으로 보여줍니다. 전체 숫자 목록은
                // 아래 설명 텍스트에서 확인할 수 있습니다.
                List<SimulationMenuResult> ordered = new List<SimulationMenuResult>(report.menus);
                ordered.Sort((a, b) => b.revenue.CompareTo(a.revenue));

                int shown = Mathf.Min(ordered.Count, 4);
                List<(string label, float percent)> slices =
                    new List<(string, float)>();
                float shownTotal = 0f;
                for (int i = 0; i < shown; i++)
                {
                    SimulationMenuResult menu = ordered[i];
                    float share = totalRevenue > 0
                        ? menu.revenue * 100f / totalRevenue
                        : menu.orderCount * 100f / Mathf.Max(1, report.totalOrders);
                    slices.Add((menu.menuName, share));
                    shownTotal += share;
                }
                if (ordered.Count > shown)
                {
                    float etcShare = Mathf.Max(0f, 100f - shownTotal);
                    if (etcShare > 0.05f) slices.Add(("기타", etcShare));
                }

                CreatePieChart(page.transform, slices,
                    new Vector2(0.30f, 0.62f), new Vector2(0.70f, 0.94f));
            }

            menusText.text = BuildMenuText(report);
            ReparentInto(menusText.rectTransform, page.transform,
                new Vector2(0.08f, 0.04f), new Vector2(0.92f, 0.40f));

            pageRoots.Add(page);
        }

        // ---------------- 돌발상황 대처 ----------------
        private void BuildIncidentsPage(SimulationResultReport report, RectTransform contentRoot,
            TMP_Text incidentsText)
        {
            GameObject page = CreatePageRoot("IncidentsPage", contentRoot);

            int total = report.resolvedComplaints + report.failedComplaints;
            float successRate = total <= 0 ? 0f :
                report.resolvedComplaints * 100f / total;

            CreatePieGauge(page.transform, "돌발상황 대처 성공률", successRate,
                new Vector2(0.32f, 0.58f), new Vector2(0.68f, 0.94f));

            incidentsText.text = BuildIncidentText(report);
            ReparentInto(incidentsText.rectTransform, page.transform,
                new Vector2(0.08f, 0.10f), new Vector2(0.92f, 0.58f));

            pageRoots.Add(page);
        }

        // ---------------- 공용 헬퍼 ----------------

        private static GameObject CreatePageRoot(string name, RectTransform contentRoot)
        {
            GameObject page = new GameObject(name, typeof(RectTransform));
            RectTransform rect = page.GetComponent<RectTransform>();
            rect.SetParent(contentRoot, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return page;
        }

        private static void ReparentInto(RectTransform text, Transform page,
            Vector2 anchorMin, Vector2 anchorMax)
        {
            text.SetParent(page, false);
            text.anchorMin = anchorMin;
            text.anchorMax = anchorMax;
            text.offsetMin = Vector2.zero;
            text.offsetMax = Vector2.zero;
            text.gameObject.SetActive(true);
        }

        private static readonly Color32 ExpectedBarColor = new Color32(150, 150, 158, 255);
        private static readonly Color32 ActualBarColor = new Color32(46, 191, 120, 255);

        /// <summary>
        /// "원래 벌어야 할 매출" 막대와 "실제 매출" 막대를 같은 기준(둘 중 큰 값)으로
        /// 나란히 비교해 보여줍니다.
        /// </summary>
        private static void CreateComparisonBars(Transform parent,
            string labelA, float valueA, string labelB, float valueB,
            Vector2 anchorMin, Vector2 anchorMax)
        {
            GameObject group = new GameObject("Comparison", typeof(RectTransform));
            RectTransform groupRect = group.GetComponent<RectTransform>();
            groupRect.SetParent(parent, false);
            groupRect.anchorMin = anchorMin;
            groupRect.anchorMax = anchorMax;
            groupRect.offsetMin = Vector2.zero;
            groupRect.offsetMax = Vector2.zero;

            float maxValue = Mathf.Max(1f, Mathf.Max(valueA, valueB));

            CreateComparisonRow(group.transform, labelA, valueA, maxValue, ExpectedBarColor,
                new Vector2(0f, 0.56f), new Vector2(1f, 1f));
            CreateComparisonRow(group.transform, labelB, valueB, maxValue, ActualBarColor,
                new Vector2(0f, 0f), new Vector2(1f, 0.44f));
        }

        private static void CreateComparisonRow(Transform parent, string label, float value,
            float maxValue, Color32 fillColor, Vector2 anchorMin, Vector2 anchorMax)
        {
            GameObject row = new GameObject("Row_" + label, typeof(RectTransform));
            RectTransform rowRect = row.GetComponent<RectTransform>();
            rowRect.SetParent(parent, false);
            rowRect.anchorMin = anchorMin;
            rowRect.anchorMax = anchorMax;
            rowRect.offsetMin = Vector2.zero;
            rowRect.offsetMax = Vector2.zero;

            GameObject caption = new GameObject("Caption", typeof(RectTransform));
            RectTransform captionRect = caption.GetComponent<RectTransform>();
            captionRect.SetParent(row.transform, false);
            captionRect.anchorMin = new Vector2(0f, 0.55f);
            captionRect.anchorMax = new Vector2(1f, 1f);
            captionRect.offsetMin = Vector2.zero;
            captionRect.offsetMax = Vector2.zero;
            TextMeshProUGUI captionTmp = caption.AddComponent<TextMeshProUGUI>();
            captionTmp.font = TMPUIRuntimeConverter.KoreanFont;
            captionTmp.text = $"{label}  <b>{value:N0}원</b>";
            captionTmp.fontSize = 26;
            captionTmp.color = CaptionColor;
            captionTmp.alignment = TextAlignmentOptions.MidlineLeft;

            GameObject track = new GameObject("Track", typeof(RectTransform));
            RectTransform trackRect = track.GetComponent<RectTransform>();
            trackRect.SetParent(row.transform, false);
            trackRect.anchorMin = new Vector2(0f, 0f);
            trackRect.anchorMax = new Vector2(1f, 0.42f);
            trackRect.offsetMin = Vector2.zero;
            trackRect.offsetMax = Vector2.zero;
            Image trackImage = track.AddComponent<Image>();
            trackImage.color = PieTrackColor;

            GameObject fill = new GameObject("Fill", typeof(RectTransform));
            RectTransform fillRect = fill.GetComponent<RectTransform>();
            fillRect.SetParent(track.transform, false);
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            Image fillImage = fill.AddComponent<Image>();
            fillImage.color = fillColor;
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImage.fillAmount = Mathf.Clamp01(value / maxValue);
        }

        private static readonly Color32 PieFillColor = new Color32(46, 191, 120, 255);
        private static readonly Color32 PieTrackColor = new Color32(222, 226, 233, 255);
        private static readonly Color32 CaptionColor = new Color32(51, 51, 51, 255);

        private static readonly Color32[] PieSliceColors =
        {
            new Color32(69, 150, 199, 255),
            new Color32(46, 191, 120, 255),
            new Color32(224, 168, 63, 255),
            new Color32(192, 85, 75, 255),
            new Color32(150, 150, 158, 255)
        };

        /// <summary>
        /// Unity 기본 UI 리소스에 포함된 원형 스프라이트. 별도 이미지 임포트 없이
        /// 런타임/빌드 어디서나 사용 가능합니다.
        /// </summary>
        private static Sprite circleSprite;
        private static Sprite CircleSprite =>
            circleSprite != null
                ? circleSprite
                : circleSprite = Resources.GetBuiltinResource<Sprite>("UI/Skin/Knob.psd");

        /// <summary>
        /// 하나의 퍼센트 값을 원형 게이지(도넛형 원그래프)로 보여주고,
        /// 그 아래 "라벨  퍼센트%" 캡션을 붙입니다.
        /// </summary>
        private static void CreatePieGauge(Transform parent, string label, float percent,
            Vector2 anchorMin, Vector2 anchorMax)
        {
            GameObject group = new GameObject("Pie_" + label, typeof(RectTransform));
            RectTransform groupRect = group.GetComponent<RectTransform>();
            groupRect.SetParent(parent, false);
            groupRect.anchorMin = anchorMin;
            groupRect.anchorMax = anchorMax;
            groupRect.offsetMin = Vector2.zero;
            groupRect.offsetMax = Vector2.zero;

            GameObject track = new GameObject("Track", typeof(RectTransform));
            RectTransform trackRect = track.GetComponent<RectTransform>();
            trackRect.SetParent(group.transform, false);
            trackRect.anchorMin = new Vector2(0f, 0.2f);
            trackRect.anchorMax = new Vector2(1f, 1f);
            trackRect.offsetMin = Vector2.zero;
            trackRect.offsetMax = Vector2.zero;
            Image trackImage = track.AddComponent<Image>();
            trackImage.sprite = CircleSprite;
            trackImage.type = Image.Type.Simple;
            trackImage.color = PieTrackColor;
            trackImage.preserveAspect = true;

            GameObject fill = new GameObject("Fill", typeof(RectTransform));
            RectTransform fillRect = fill.GetComponent<RectTransform>();
            fillRect.SetParent(track.transform, false);
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            Image fillImage = fill.AddComponent<Image>();
            fillImage.sprite = CircleSprite;
            fillImage.color = PieFillColor;
            fillImage.type = Image.Type.Filled;
            fillImage.preserveAspect = true;
            fillImage.fillMethod = Image.FillMethod.Radial360;
            fillImage.fillOrigin = (int)Image.Origin360.Top;
            fillImage.fillClockwise = true;
            fillImage.fillAmount = Mathf.Clamp01(percent / 100f);

            GameObject centerLabel = new GameObject("CenterLabel", typeof(RectTransform));
            RectTransform centerRect = centerLabel.GetComponent<RectTransform>();
            centerRect.SetParent(track.transform, false);
            centerRect.anchorMin = Vector2.zero;
            centerRect.anchorMax = Vector2.one;
            centerRect.offsetMin = Vector2.zero;
            centerRect.offsetMax = Vector2.zero;
            TextMeshProUGUI centerTmp = centerLabel.AddComponent<TextMeshProUGUI>();
            centerTmp.font = TMPUIRuntimeConverter.KoreanFont;
            centerTmp.text = $"{percent:0.#}%";
            centerTmp.fontSize = 34;
            centerTmp.fontStyle = FontStyles.Bold;
            centerTmp.color = CaptionColor;
            centerTmp.alignment = TextAlignmentOptions.Center;

            GameObject caption = new GameObject("Caption", typeof(RectTransform));
            RectTransform captionRect = caption.GetComponent<RectTransform>();
            captionRect.SetParent(group.transform, false);
            captionRect.anchorMin = new Vector2(0f, 0f);
            captionRect.anchorMax = new Vector2(1f, 0.2f);
            captionRect.offsetMin = Vector2.zero;
            captionRect.offsetMax = Vector2.zero;
            TextMeshProUGUI captionTmp = caption.AddComponent<TextMeshProUGUI>();
            captionTmp.font = TMPUIRuntimeConverter.KoreanFont;
            captionTmp.text = label;
            captionTmp.fontSize = 26;
            captionTmp.color = CaptionColor;
            captionTmp.alignment = TextAlignmentOptions.Center;
        }

        /// <summary>
        /// 여러 항목의 비중을 한 원 안에 색깔별 조각으로 나눠 보여주고,
        /// 오른쪽에 색상-이름-퍼센트 범례를 붙입니다. 스톡 UI Image의
        /// Radial360 채우기만으로 여러 조각을 표현하기 위해, 누적 비율이
        /// 큰 조각부터(가장 넓게 채워진 원부터) 뒤에 깔고, 누적 비율이
        /// 작은 조각을 그 위에 겹쳐 그려서 조각 사이 경계를 만듭니다.
        /// </summary>
        private static void CreatePieChart(Transform parent,
            List<(string label, float percent)> slices,
            Vector2 anchorMin, Vector2 anchorMax)
        {
            if (slices == null || slices.Count == 0) return;

            GameObject group = new GameObject("PieChart", typeof(RectTransform));
            RectTransform groupRect = group.GetComponent<RectTransform>();
            groupRect.SetParent(parent, false);
            groupRect.anchorMin = anchorMin;
            groupRect.anchorMax = anchorMax;
            groupRect.offsetMin = Vector2.zero;
            groupRect.offsetMax = Vector2.zero;

            GameObject pieArea = new GameObject("PieArea", typeof(RectTransform));
            RectTransform pieRect = pieArea.GetComponent<RectTransform>();
            pieRect.SetParent(group.transform, false);
            pieRect.anchorMin = new Vector2(0f, 0f);
            pieRect.anchorMax = new Vector2(0.55f, 1f);
            pieRect.offsetMin = Vector2.zero;
            pieRect.offsetMax = Vector2.zero;

            float cumulative = 0f;
            List<float> cumulativeByIndex = new List<float>();
            foreach ((string _, float percent) in slices)
            {
                cumulative += Mathf.Max(0f, percent);
                cumulativeByIndex.Add(cumulative);
            }

            // 누적값이 큰 조각(전체를 가장 넓게 덮는 것)부터 아래에 깔아,
            // 다음 조각이 그 위를 덮어 경계선을 만듭니다.
            for (int i = slices.Count - 1; i >= 0; i--)
            {
                GameObject slice = new GameObject("Slice_" + slices[i].label, typeof(RectTransform));
                RectTransform sliceRect = slice.GetComponent<RectTransform>();
                sliceRect.SetParent(pieArea.transform, false);
                sliceRect.anchorMin = Vector2.zero;
                sliceRect.anchorMax = Vector2.one;
                sliceRect.offsetMin = Vector2.zero;
                sliceRect.offsetMax = Vector2.zero;
                Image sliceImage = slice.AddComponent<Image>();
                sliceImage.sprite = CircleSprite;
                sliceImage.preserveAspect = true;
                sliceImage.color = PieSliceColors[i % PieSliceColors.Length];
                sliceImage.type = Image.Type.Filled;
                sliceImage.fillMethod = Image.FillMethod.Radial360;
                sliceImage.fillOrigin = (int)Image.Origin360.Top;
                sliceImage.fillClockwise = true;
                sliceImage.fillAmount = Mathf.Clamp01(cumulativeByIndex[i] / 100f);
            }

            GameObject legend = new GameObject("Legend", typeof(RectTransform));
            RectTransform legendRect = legend.GetComponent<RectTransform>();
            legendRect.SetParent(group.transform, false);
            legendRect.anchorMin = new Vector2(0.60f, 0f);
            legendRect.anchorMax = new Vector2(1f, 1f);
            legendRect.offsetMin = Vector2.zero;
            legendRect.offsetMax = Vector2.zero;

            float rowH = 1f / Mathf.Max(1, slices.Count);
            for (int i = 0; i < slices.Count; i++)
            {
                float top = 1f - i * rowH;
                float bottom = top - rowH;

                GameObject swatch = new GameObject("Swatch", typeof(RectTransform));
                RectTransform swatchRect = swatch.GetComponent<RectTransform>();
                swatchRect.SetParent(legend.transform, false);
                swatchRect.anchorMin = new Vector2(0f, bottom + rowH * 0.2f);
                swatchRect.anchorMax = new Vector2(0.16f, top - rowH * 0.2f);
                swatchRect.offsetMin = Vector2.zero;
                swatchRect.offsetMax = Vector2.zero;
                Image swatchImage = swatch.AddComponent<Image>();
                swatchImage.color = PieSliceColors[i % PieSliceColors.Length];

                GameObject rowLabel = new GameObject("Label", typeof(RectTransform));
                RectTransform rowLabelRect = rowLabel.GetComponent<RectTransform>();
                rowLabelRect.SetParent(legend.transform, false);
                rowLabelRect.anchorMin = new Vector2(0.22f, bottom);
                rowLabelRect.anchorMax = new Vector2(1f, top);
                rowLabelRect.offsetMin = Vector2.zero;
                rowLabelRect.offsetMax = Vector2.zero;
                TextMeshProUGUI rowLabelTmp = rowLabel.AddComponent<TextMeshProUGUI>();
                rowLabelTmp.font = TMPUIRuntimeConverter.KoreanFont;
                rowLabelTmp.text = $"{slices[i].label}  <b>{slices[i].percent:0.#}%</b>";
                rowLabelTmp.fontSize = 22;
                rowLabelTmp.color = CaptionColor;
                rowLabelTmp.alignment = TextAlignmentOptions.MidlineLeft;
                rowLabelTmp.enableWordWrapping = false;
                rowLabelTmp.overflowMode = TextOverflowModes.Ellipsis;
            }
        }

        private void EnsurePageIndicator(RectTransform contentRoot)
        {
            GameObject indicatorObj = new GameObject("PageIndicator", typeof(RectTransform));
            RectTransform rect = indicatorObj.GetComponent<RectTransform>();
            Transform parent = contentRoot.parent != null ? contentRoot.parent : contentRoot;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 16f);
            rect.sizeDelta = new Vector2(0f, 48f);

            pageIndicatorText = indicatorObj.AddComponent<TextMeshProUGUI>();
            pageIndicatorText.font = TMPUIRuntimeConverter.KoreanFont;
            pageIndicatorText.alignment = TextAlignmentOptions.Center;
            pageIndicatorText.fontSize = 26;
            pageIndicatorText.color = CaptionColor;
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
    }
}
