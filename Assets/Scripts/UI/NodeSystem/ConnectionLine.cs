using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace NodeSystem
{
    /// <summary>
    /// 노드의 출력 핀과 입력 핀 사이에 연결선을 표시합니다.
    ///
    /// 주요 기능:
    /// - 시작 핀과 끝 핀 연결
    /// - 노드 이동 시 연결선 위치 갱신
    /// - 드래그 중 임시 연결선 표시
    /// - 연결선이 핀의 드롭 입력을 가로채지 않도록 처리
    /// </summary>
    public class ConnectionLine : MonoBehaviour, IPointerClickHandler
    {
        [Header("연결선")]
        public RectTransform rectTransform;

        [Header("연결된 핀")]
        public NodePin startPin;
        public NodePin endPin;

        /// <summary>
        /// RectTransform을 자동으로 연결하고,
        /// 연결선이 마우스 입력을 가로채지 않게 설정합니다.
        /// </summary>
        private void Awake()
        {
            if (rectTransform == null)
            {
                rectTransform =
                    GetComponent<RectTransform>();
            }

            SetRaycastEnabled(false);
            NormalizeRectTransform();
        }

        /// <summary>
        /// 레이아웃 그룹이나 프리팹의 앵커 설정에 영향을 받지 않도록
        /// 연결선을 부모 중앙 기준의 자유 배치 RectTransform으로 정규화합니다.
        /// </summary>
        private void NormalizeRectTransform()
        {
            if (rectTransform == null)
            {
                return;
            }

            rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rectTransform.pivot = new Vector2(0.5f, 0.5f);
        }

        /// <summary>
        /// UI 레이아웃과 블록 이동이 모두 적용된 뒤 확정 연결선을 갱신합니다.
        /// 드래그 이벤트 외의 레이아웃 변경에도 선이 핀을 계속 따라갑니다.
        /// </summary>
        private void LateUpdate()
        {
            if (startPin != null && endPin != null)
            {
                UpdateLinePosition();
            }
        }

        /// <summary>
        /// 연결선에 붙은 Image 등의 Graphic이
        /// 입력 핀의 OnDrop 이벤트를 방해하지 않도록 합니다.
        /// </summary>
        private void SetRaycastEnabled(bool enabled)
        {
            Graphic[] graphics =
                GetComponentsInChildren<Graphic>(
                    true
                );

            foreach (Graphic graphic in graphics)
            {
                if (graphic != null)
                {
                    graphic.raycastTarget = enabled;
                }
            }
        }

        public void EnableRightClick()
        {
            SetRaycastEnabled(true);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button == PointerEventData.InputButton.Right)
                NodeWorkspaceManager.Instance?.DisconnectLine(this);
        }

        /// <summary>
        /// 시작 핀과 끝 핀의 현재 월드 위치를 읽어
        /// 확정된 연결선을 다시 그립니다.
        /// </summary>
        public void UpdateLinePosition()
        {
            if (
                startPin == null ||
                endPin == null ||
                startPin.rectTransform == null ||
                endPin.rectTransform == null
            )
            {
                return;
            }

            Vector3 startPosition =
                startPin.rectTransform.position;

            Vector3 endPosition =
                endPin.rectTransform.position;

            DrawLine(
                startPosition,
                endPosition
            );
        }

        /// <summary>
        /// 연결선을 드래그하는 동안 출력 핀부터
        /// 현재 마우스 위치까지 임시 연결선을 그립니다.
        ///
        /// localTargetPosition은 lineLayer 기준 로컬 좌표입니다.
        /// </summary>
        public void UpdateTempLinePosition(
            Vector2 localTargetPosition
        )
        {
            if (
                startPin == null ||
                startPin.rectTransform == null ||
                rectTransform == null
            )
            {
                return;
            }

            RectTransform parentRect =
                rectTransform.parent as RectTransform;

            if (parentRect == null)
            {
                return;
            }

            Camera eventCamera =
                GetCanvasCamera(parentRect);

            Vector2 screenPosition =
                RectTransformUtility.WorldToScreenPoint(
                    eventCamera,
                    startPin.rectTransform.position
                );

            bool converted =
                RectTransformUtility
                    .ScreenPointToLocalPointInRectangle(
                        parentRect,
                        screenPosition,
                        eventCamera,
                        out Vector2 startLocalPosition
                    );

            if (!converted)
            {
                return;
            }

            DrawLocalLine(
                startLocalPosition,
                localTargetPosition
            );
        }

        /// <summary>
        /// 시작점과 끝점의 월드 좌표를
        /// 연결선 부모의 로컬 좌표로 변환합니다.
        /// </summary>
        private void DrawLine(
            Vector3 startWorldPosition,
            Vector3 endWorldPosition
        )
        {
            if (rectTransform == null)
            {
                return;
            }

            RectTransform parentRect =
                rectTransform.parent as RectTransform;

            if (parentRect == null)
            {
                return;
            }

            // 같은 UI 계층 안의 월드 좌표는 화면 좌표와 카메라를
            // 거치지 않고 연결선 부모의 로컬 좌표로 직접 변환합니다.
            // Canvas 모드, CanvasScaler, 중첩 RectTransform 스케일에
            // 관계없이 두 핀과 정확히 같은 좌표계를 사용합니다.
            Vector2 startLocalPosition =
                parentRect.InverseTransformPoint(
                    startWorldPosition
                );

            Vector2 endLocalPosition =
                parentRect.InverseTransformPoint(
                    endWorldPosition
                );

            DrawLocalLine(
                startLocalPosition,
                endLocalPosition
            );
        }

        /// <summary>
        /// Canvas 렌더 모드에 맞는 카메라를 반환합니다.
        ///
        /// Screen Space Overlay에서는 null을 사용하고,
        /// Screen Space Camera 또는 World Space에서는
        /// Canvas의 World Camera를 사용합니다.
        /// </summary>
        private static Camera GetCanvasCamera(
            RectTransform target
        )
        {
            Canvas canvas =
                target.GetComponentInParent<Canvas>();

            if (canvas == null)
            {
                return null;
            }

            if (
                canvas.renderMode ==
                RenderMode.ScreenSpaceOverlay
            )
            {
                return null;
            }

            if (canvas.worldCamera != null)
            {
                return canvas.worldCamera;
            }

            return Camera.main;
        }

        /// <summary>
        /// 두 로컬 좌표 사이의 중심, 거리 및 각도를 계산하여
        /// 연결선 RectTransform에 적용합니다.
        /// </summary>
        private void DrawLocalLine(
            Vector2 startLocalPosition,
            Vector2 endLocalPosition
        )
        {
            if (rectTransform == null)
            {
                return;
            }

            Vector2 direction =
                endLocalPosition -
                startLocalPosition;

            float distance =
                direction.magnitude;

            rectTransform.anchoredPosition =
                startLocalPosition +
                direction * 0.5f;

            rectTransform.sizeDelta =
                new Vector2(
                    distance,
                    rectTransform.sizeDelta.y
                );

            float angle =
                Mathf.Atan2(
                    direction.y,
                    direction.x
                ) * Mathf.Rad2Deg;

            rectTransform.localEulerAngles =
                new Vector3(
                    0f,
                    0f,
                    angle
                );
        }
    }
}
