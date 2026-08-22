using UnityEngine;
using UnityEngine.EventSystems;

namespace NodeSystem
{
    /// <summary>
    /// BlockNode의 포인터 드래그 시작, 이동 및 종료 처리를 담당
    /// </summary>
    public partial class BlockNode
    {
        /// <summary>
        /// 블록 드래그 시작 여부를 판단하고 포인터와 블록 사이의 위치 차이를 저장
        /// Slider나 InputField를 조작 중이면 블록 이동을 시작하지 않음
        /// </summary>
        /// <param name="eventData">드래그 시작 시점의 포인터 이벤트 정보</param>
        public void OnBeginDrag(
            PointerEventData eventData
        )
        {
            /*
             * Slider나 InputField에서 드래그를 시작했으면
             * 블록 이동을 시작하지 않음
             */
            if (IsInteractiveUI(eventData))
            {
                isDraggingBlock = false;
                return;
            }

            if (rectTransform == null)
            {
                isDraggingBlock = false;
                return;
            }

            RectTransform parentRect =
                rectTransform.parent as RectTransform;

            if (parentRect == null)
            {
                isDraggingBlock = false;
                return;
            }

            bool converted =
                RectTransformUtility
                    .ScreenPointToLocalPointInRectangle(
                        parentRect,
                        eventData.position,
                        eventData.pressEventCamera,
                        out Vector2 localPointerPosition
                    );

            if (!converted)
            {
                isDraggingBlock = false;
                return;
            }

            isDraggingBlock = true;

            rectTransform.SetAsLastSibling();

            dragOffset =
                rectTransform.anchoredPosition -
                localPointerPosition;
        }

        /// <summary>
        /// 드래그 중인 포인터 위치에 맞춰 블록 위치를 이동하고 연결선 위치를 갱신
        /// </summary>
        /// <param name="eventData">드래그 중인 포인터 이벤트 정보</param>
        public void OnDrag(
            PointerEventData eventData
        )
        {
            /*
             * OnBeginDrag에서 Slider 조작으로 판단되면
             * 블록 이동을 실행하지 않음
             */
            if (!isDraggingBlock)
            {
                return;
            }

            if (
                rectTransform == null ||
                rectTransform.parent == null
            )
            {
                isDraggingBlock = false;
                return;
            }

            RectTransform parentRect =
                rectTransform.parent as RectTransform;

            if (parentRect == null)
            {
                isDraggingBlock = false;
                return;
            }

            bool converted =
                RectTransformUtility
                    .ScreenPointToLocalPointInRectangle(
                        parentRect,
                        eventData.position,
                        eventData.pressEventCamera,
                        out Vector2 localPointerPosition
                    );

            if (!converted)
            {
                return;
            }

            rectTransform.anchoredPosition =
                localPointerPosition + dragOffset;

            NodeWorkspaceManager.Instance?.UpdateTrashVisual(
                eventData.position,
                eventData.pressEventCamera
            );

            UpdateAllConnections();
        }

        /// <summary>
        /// 블록 드래그 상태를 종료하고 마지막 위치를 기준으로 연결선을 다시 갱신
        /// </summary>
        /// <param name="eventData">드래그 종료 시점의 포인터 이벤트 정보</param>
        public void OnEndDrag(
            PointerEventData eventData
        )
        {
            if (!isDraggingBlock)
            {
                return;
            }

            isDraggingBlock = false;

            NodeWorkspaceManager manager = NodeWorkspaceManager.Instance;
            manager?.ResetTrashVisual();
            if (manager != null && manager.IsPointerOverTrash(
                eventData.position, eventData.pressEventCamera))
            {
                manager.DeleteNode(this);
                return;
            }

            UpdateAllConnections();
        }
    }
}
