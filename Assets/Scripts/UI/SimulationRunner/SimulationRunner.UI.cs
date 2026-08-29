using UnityEngine;
using UnityEngine.UI;

namespace Simulation
{
    /// <summary>
    /// SimulationRunner의 공통 UI 생성과 표시 기능을 담당
    ///
    /// 주요 기능
    /// - 한글 폰트 생성
    /// - 손님 말풍선 UI 생성
    /// - 주방장 자막 UI 생성
    /// - 자막 표시 및 숨김
    /// - 손님 말풍선이 카메라를 바라보도록 회전
    /// </summary>
    public partial class SimulationRunner
    {
        /// <summary>
        /// 운영체제에 설치된 한글 폰트를 생성
        /// 한글 폰트를 찾지 못하면 Unity 기본 폰트를 사용
        /// </summary>
        private Font GetKoreanUIFont()
        {
            Font font = Font.CreateDynamicFontFromOSFont(
                new string[]
                {
                    "Malgun Gothic",
                    "맑은 고딕",
                    "Noto Sans CJK KR",
                    "Noto Sans KR",
                    "Arial Unicode MS"
                },
                50
            );

            if (font == null)
            {
                Debug.LogWarning(
                    "한글 OS 폰트를 찾지 못했습니다."
                );

                font =
                    Resources.GetBuiltinResource<Font>(
                        "LegacyRuntime.ttf"
                    );
            }

            return font;
        }

        /// <summary>
        /// 손님 머리 위에 표시되는 월드 스페이스 대화 UI를 생성
        /// </summary>
        private void CreateGuestSubtitleUI(
            Transform guestTransform
        )
        {
            if (guestCanvasObj != null)
            {
                // 이전 손님에게 붙인 대화창이 남아있으면 먼저 지워서
                // 화면에 여러 개의 말풍선이 동시에 떠 있지 않게 합니다.
                Destroy(guestCanvasObj);
                guestCanvasObj = null;
                guestSubtitleText = null;
            }

            guestCanvasObj =
                new GameObject("GuestSubtitleCanvas");

            guestCanvasObj.transform.SetParent(
                guestTransform,
                false
            );

            guestCanvasObj.transform.localPosition =
                new Vector3(0, 2.5f, 0);

            guestCanvasObj.transform.localRotation =
                Quaternion.identity;

            guestCanvasObj.transform.localScale =
                Vector3.one * 0.008f;

            Canvas canvas =
                guestCanvasObj.AddComponent<Canvas>();

            canvas.renderMode =
                RenderMode.WorldSpace;

            BoxCollider col =
                guestCanvasObj.AddComponent<BoxCollider>();

            col.isTrigger = true;
            col.size = new Vector3(200f, 75f, 5f);

            TouchAdvanceTrigger trigger =
                guestCanvasObj
                    .AddComponent<TouchAdvanceTrigger>();

            trigger.runner = this;

            GameObject textObj =
                new GameObject("GuestSubtitleText");

            textObj.transform.SetParent(
                guestCanvasObj.transform,
                false
            );

            guestSubtitleText =
                textObj.AddComponent<Text>();

            guestSubtitleText.font =
                GetKoreanUIFont();

            guestSubtitleText.fontSize = 40;
            guestSubtitleText.alignment =
                TextAnchor.MiddleCenter;

            guestSubtitleText.horizontalOverflow =
                HorizontalWrapMode.Overflow;

            guestSubtitleText.verticalOverflow =
                VerticalWrapMode.Overflow;

            guestSubtitleText.color = Color.green;
            guestSubtitleText.supportRichText = true;

            Outline outline =
                textObj.AddComponent<Outline>();

            outline.effectColor = Color.black;
            outline.effectDistance =
                new Vector2(2, -2);

            RectTransform textRect =
                textObj.GetComponent<RectTransform>();

            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta =
                new Vector2(500, 150);

            textRect.anchoredPosition =
                Vector2.zero;

            guestSubtitleText.text = "";
        }

        /// <summary>
        /// 손님 대화 UI에 지정한 문장을 표시
        /// </summary>
        private void ShowGuestSubtitle(string text)
        {
            if (guestSubtitleText != null)
            {
                guestSubtitleText.text = text;
            }
        }

        /// <summary>
        /// 손님 대화 UI의 문장을 제거
        /// </summary>
        private void HideGuestSubtitle()
        {
            if (guestSubtitleText != null)
            {
                guestSubtitleText.text = "";
            }
        }

        /// <summary>
        /// 카메라 앞에 표시되는 주방장 자막 UI를 생성
        /// </summary>
        private void CreateSubtitleUI()
        {
            GameObject canvasObj =
                new GameObject("SubtitleCanvas");

            Canvas canvas =
                canvasObj.AddComponent<Canvas>();

            if (Camera.main != null)
            {
                canvasObj.transform.SetParent(
                    Camera.main.transform,
                    false
                );

                canvasObj.transform.localPosition =
                    new Vector3(0, -0.3f, 1.5f);

                canvasObj.transform.localRotation =
                    Quaternion.identity;

                canvasObj.transform.localScale =
                    Vector3.one * 0.002f;

                canvas.renderMode =
                    RenderMode.WorldSpace;

                BoxCollider col =
                    canvasObj.AddComponent<BoxCollider>();

                col.isTrigger = true;
                col.size =
                    new Vector3(800f, 300f, 20f);

                TouchAdvanceTrigger trigger =
                    canvasObj
                        .AddComponent<TouchAdvanceTrigger>();

                trigger.runner = this;
            }
            else
            {
                canvas.renderMode =
                    RenderMode.ScreenSpaceOverlay;
            }

            GameObject textObj =
                new GameObject("SubtitleText");

            textObj.transform.SetParent(
                canvasObj.transform,
                false
            );

            subtitleText =
                textObj.AddComponent<Text>();

            subtitleText.font =
                GetKoreanUIFont();

            subtitleText.fontSize = 50;
            subtitleText.alignment =
                TextAnchor.MiddleCenter;

            subtitleText.horizontalOverflow =
                HorizontalWrapMode.Overflow;

            subtitleText.verticalOverflow =
                VerticalWrapMode.Overflow;

            subtitleText.color = Color.yellow;
            subtitleText.supportRichText = true;

            Outline outline =
                textObj.AddComponent<Outline>();

            outline.effectColor = Color.black;
            outline.effectDistance =
                new Vector2(2, -2);

            RectTransform textRect =
                textObj.GetComponent<RectTransform>();

            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta =
                new Vector2(900, 300);

            textRect.anchoredPosition =
                Vector2.zero;

            subtitleText.text = "";
        }

        /// <summary>
        /// 주방장 자막 UI에 지정한 문장을 표시
        /// </summary>
        private void ShowSubtitle(string text)
        {
            if (subtitleText != null)
            {
                subtitleText.text = text;
            }
        }

        /// <summary>
        /// 주방장 자막 UI의 문장을 제거
        /// </summary>
        private void HideSubtitle()
        {
            if (subtitleText != null)
            {
                subtitleText.text = "";
            }
        }

        /// <summary>
        /// 손님 대화 UI가 항상 카메라 정면을 바라보도록 회전
        /// </summary>
        private void UpdateGuestCanvasRotation()
        {
            if (
                guestCanvasObj != null &&
                Camera.main != null
            )
            {
                guestCanvasObj.transform.LookAt(
                    guestCanvasObj.transform.position +
                    Camera.main.transform.rotation *
                    Vector3.forward,
                    Camera.main.transform.rotation *
                    Vector3.up
                );
            }
        }
    }
}
