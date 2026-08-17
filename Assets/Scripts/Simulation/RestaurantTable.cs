using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Simulation
{
    /// <summary>
    /// 씬에 배치된 Table_0~Table_6의 좌석과 팀 단위 점유 상태입니다.
    /// 좌석 표식이 없으면 테이블 종류에 맞춰 런타임에 자동 생성합니다.
    /// </summary>
    public class RestaurantTable : MonoBehaviour
    {
        public int tableId;
        public int capacity = 4;
        public List<Transform> seats = new List<Transform>();
        public bool IsOccupied { get; private set; }
        public bool OrderRequested { get; private set; }
        public bool HasTakenOrder { get; set; }

        private GameObject orderCanvasObject;

        public void Initialize(int id, int seatCapacity)
        {
            tableId = id;
            capacity = Mathf.Max(1, seatCapacity);

            if (seats.Count == 0)
            {
                CreateSeatPoints();
            }
        }

        public bool CanFit(int teamSize)
        {
            return !IsOccupied && teamSize > 0 && teamSize <= capacity;
        }

        public void Reserve()
        {
            IsOccupied = true;
        }

        public void Release()
        {
            IsOccupied = false;
            OrderRequested = false;
            HasTakenOrder = false;

            if (orderCanvasObject != null)
            {
                Destroy(orderCanvasObject);
                orderCanvasObject = null;
            }

            Canvas[] tableCanvases = GetComponentsInChildren<Canvas>(true);
            foreach (Canvas tableCanvas in tableCanvases)
            {
                if (tableCanvas == null || tableCanvas.gameObject == gameObject) continue;
                string canvasName = tableCanvas.gameObject.name;
                if (canvasName.Contains("Bubble") ||
                    canvasName.Contains("Order") ||
                    canvasName.Contains("TableStatus"))
                    Destroy(tableCanvas.gameObject);
            }
        }

        public void ShowOrderButton(Font koreanFont)
        {
            if (orderCanvasObject != null)
            {
                orderCanvasObject.SetActive(true);
                return;
            }

            orderCanvasObject = new GameObject("OrderBubble");
            orderCanvasObject.transform.SetParent(transform, false);
            orderCanvasObject.transform.localPosition = new Vector3(0f, 2f, 0f);
            orderCanvasObject.transform.localScale = Vector3.one * 0.004f;

            Canvas canvas = orderCanvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 100;
            orderCanvasObject.AddComponent<GraphicRaycaster>();

            BoxCollider touchCollider =
                orderCanvasObject.AddComponent<BoxCollider>();
            touchCollider.isTrigger = true;
            touchCollider.size = new Vector3(220f, 100f, 20f);

            TouchOrderTrigger touchTrigger =
                orderCanvasObject.AddComponent<TouchOrderTrigger>();
            touchTrigger.table = this;

            RectTransform canvasRect =
                orderCanvasObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(220f, 100f);

            GameObject buttonObject = new GameObject("OrderButton");
            buttonObject.transform.SetParent(orderCanvasObject.transform, false);
            RectTransform buttonRect = buttonObject.AddComponent<RectTransform>();
            buttonRect.anchorMin = Vector2.zero;
            buttonRect.anchorMax = Vector2.one;
            buttonRect.offsetMin = Vector2.zero;
            buttonRect.offsetMax = Vector2.zero;

            Image image = buttonObject.AddComponent<Image>();
            image.color = new Color(1f, 0.95f, 0.75f, 0.98f);

            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(RequestOrder);

            GameObject textObject = new GameObject("Text");
            textObject.transform.SetParent(buttonObject.transform, false);
            RectTransform textRect = textObject.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            Text text = textObject.AddComponent<Text>();
            text.font = koreanFont;
            text.text = "주문";
            text.fontSize = 48;
            text.color = Color.black;
            text.alignment = TextAnchor.MiddleCenter;
        }

        public void ConsumeOrderRequest()
        {
            OrderRequested = false;
        }

        public void TryRequestOrder()
        {
            if (
                Camera.main != null &&
                Vector3.Distance(
                    Camera.main.transform.position,
                    transform.position
                ) > 4f
            )
            {
                return;
            }

            OrderRequested = true;

            if (orderCanvasObject != null)
            {
                orderCanvasObject.SetActive(false);
            }
        }

        private void RequestOrder()
        {
            TryRequestOrder();
        }

        private void LateUpdate()
        {
            if (orderCanvasObject == null || Camera.main == null)
            {
                return;
            }

            Vector3 direction =
                orderCanvasObject.transform.position - Camera.main.transform.position;

            if (direction.sqrMagnitude > 0.001f)
            {
                orderCanvasObject.transform.rotation = Quaternion.LookRotation(direction);
            }
        }

        public Transform GetSeat(int index)
        {
            return index >= 0 && index < seats.Count ? seats[index] : null;
        }

        private void CreateSeatPoints()
        {
            Transform root = transform.Find("SeatPoints");
            if (root == null)
            {
                GameObject rootObject = new GameObject("SeatPoints");
                rootObject.transform.SetParent(transform, false);
                root = rootObject.transform;
            }

            bool longTable = capacity > 4;

            for (int i = 0; i < capacity; i++)
            {
                GameObject seatObject = new GameObject($"Seat_{i}");
                Transform seat = seatObject.transform;
                seat.SetParent(root, false);

                if (longTable)
                {
                    int sideIndex = i % 3;
                    float x = (sideIndex - 1) * 1.25f;
                    float z = i < 3 ? 1.15f : -1.15f;
                    seat.localPosition = new Vector3(x, 0f, z);
                }
                else
                {
                    Vector3[] positions =
                    {
                        new Vector3(0f, 0f, 1.15f),
                        new Vector3(0f, 0f, -1.15f),
                        new Vector3(-1.15f, 0f, 0f),
                        new Vector3(1.15f, 0f, 0f)
                    };
                    seat.localPosition = positions[i];
                }

                Vector3 lookDirection = -seat.localPosition;
                lookDirection.y = 0f;
                seat.localRotation = Quaternion.LookRotation(lookDirection);
                seats.Add(seat);
            }
        }
    }
}
