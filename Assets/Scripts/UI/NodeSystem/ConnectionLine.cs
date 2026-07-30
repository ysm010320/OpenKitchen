using UnityEngine;
using UnityEngine.UI;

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
    public class ConnectionLine : MonoBehaviour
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

            DisableRaycastTarget();
        }

        /// <summary>
        /// 연결선에 붙은 Image 등의 Graphic이
        /// 입력 핀의 OnDrop 이벤트를 방해하지 않도록 합니다.
        /// </summary>
        private void DisableRaycastTarget()
        {
            Graphic[] graphics =
                GetComponentsInChildren<Graphic>(
                    true
                );

            foreach (Graphic graphic in graphics)
            {
                if (graphic != null)
                {
                    graphic.raycastTarget = false;
                }
            }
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

            Camera eventCamera =
                GetCanvasCamera(parentRect);

            Vector2 startScreenPosition =
                RectTransformUtility.WorldToScreenPoint(
                    eventCamera,
                    startWorldPosition
                );

            Vector2 endScreenPosition =
                RectTransformUtility.WorldToScreenPoint(
                    eventCamera,
                    endWorldPosition
                );

            bool startConverted =
                RectTransformUtility
                    .ScreenPointToLocalPointInRectangle(
                        parentRect,
                        startScreenPosition,
                        eventCamera,
                        out Vector2 startLocalPosition
                    );

            bool endConverted =
                RectTransformUtility
                    .ScreenPointToLocalPointInRectangle(
                        parentRect,
                        endScreenPosition,
                        eventCamera,
                        out Vector2 endLocalPosition
                    );

            if (
                !startConverted ||
                !endConverted
            )
            {
                return;
            }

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