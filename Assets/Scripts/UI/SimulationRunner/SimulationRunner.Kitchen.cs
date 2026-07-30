using UnityEngine;
using UnityEngine.UI;

namespace Simulation
{
    /// <summary>
    /// SimulationRunner의 주방과 조리 UI 기능을 담당
    ///
    /// 주요 기능
    /// - 주방 카운터 검색
    /// - 주방 간판 생성
    /// - 음식 생성 지점 생성
    /// - 조리 진행 UI와 음식 가져오기 버튼 생성
    /// </summary>
    public partial class SimulationRunner
    {
        /// <summary>
        /// 음식 가져오기 버튼이 눌렸음을 기록
        /// </summary>
        public void OnBringFoodClicked()
        {
            isBringFoodClicked = true;
        }

        /// <summary>
        /// 환경에서 주방 카운터를 찾고,
        /// 간판과 음식 생성 지점을 준비함
        /// </summary>
        private void CreateKitchen()
        {
            if (kitchenCounter != null)
            {
                return;
            }

            if (kitchenUIPoint == null)
            {
                kitchenUIPoint =
                    FindInEnvironment("KitchenUIPoint");
            }

            Transform kitchenTrans =
                FindInEnvironment("KitchenCounter");

            if (kitchenTrans != null)
            {
                kitchenCounter =
                    kitchenTrans.gameObject;
            }

            if (kitchenCounter == null)
            {
                Debug.LogError(
                    "KitchenCounter가 없습니다."
                );

                return;
            }

            Transform signTrans =
                kitchenCounter.transform.Find(
                    "KitchenSign"
                );

            if (signTrans == null)
            {
                GameObject sign =
                    new GameObject("KitchenSign");

                Canvas signCanvas =
                    sign.AddComponent<Canvas>();

                signCanvas.renderMode =
                    RenderMode.WorldSpace;

                if (kitchenUIPoint != null)
                {
                    sign.transform.SetParent(
                        kitchenUIPoint,
                        false
                    );

                    sign.transform.localPosition =
                        kitchenSignLocalPosition;

                    sign.transform.localRotation =
                        Quaternion.Euler(0f, 90f, 0f);
                }
                else
                {
                    sign.transform.SetParent(
                        kitchenCounter.transform,
                        false
                    );

                    sign.transform.localPosition =
                        new Vector3(0f, 1.5f, 0f);

                    sign.transform.localRotation =
                        Quaternion.Euler(0f, 90f, 0f);
                }

                sign.transform.localScale =
                    Vector3.one * 0.01f;

                GameObject signText =
                    new GameObject("SignText");

                signText.transform.SetParent(
                    sign.transform,
                    false
                );

                Text st =
                    signText.AddComponent<Text>();

                st.font = GetKoreanUIFont();
                st.fontSize = 40;
                st.color = Color.yellow;
                st.alignment =
                    TextAnchor.MiddleCenter;

                RectTransform stRect =
                    signText.GetComponent<RectTransform>();

                stRect.sizeDelta =
                    new Vector2(200, 100);
            }
            else if (kitchenUIPoint != null)
            {
                signTrans.SetParent(
                    kitchenUIPoint,
                    false
                );

                signTrans.localPosition =
                    kitchenSignLocalPosition;

                signTrans.localRotation =
                    Quaternion.Euler(0f, 90f, 0f);
            }

            Transform fp =
                kitchenCounter.transform.Find(
                    "FoodSpawnPoint"
                );

            if (fp == null)
            {
                GameObject foodPoint =
                    new GameObject("FoodSpawnPoint");

                foodPoint.transform.SetParent(
                    kitchenCounter.transform,
                    false
                );

                foodPoint.transform.localPosition =
                    new Vector3(0, 0.6f, 0);

                foodSpawnPoint =
                    foodPoint.transform;
            }
            else
            {
                foodSpawnPoint = fp;
            }
        }

        /// <summary>
        /// 조리 진행률과 음식 가져오기 버튼을 포함한
        /// 월드 스페이스 주방 UI를 생성
        /// </summary>
        private void CreateCookingUI()
        {
            cookingCanvasObj =
                new GameObject("CookingCanvas");

            Canvas canvas =
                cookingCanvasObj.AddComponent<Canvas>();

            canvas.renderMode =
                RenderMode.WorldSpace;

            if (kitchenUIPoint == null)
            {
                kitchenUIPoint =
                    FindInEnvironment("KitchenUIPoint");
            }

            if (kitchenUIPoint != null)
            {
                cookingCanvasObj.transform.SetParent(
                    kitchenUIPoint,
                    false
                );

                cookingCanvasObj.transform.localPosition =
                    cookingUILocalPosition;

                cookingCanvasObj.transform.localRotation =
                    Quaternion.Euler(0f, 90f, 0f);
            }
            else if (kitchenCounter != null)
            {
                cookingCanvasObj.transform.SetParent(
                    kitchenCounter.transform,
                    false
                );

                cookingCanvasObj.transform.localPosition =
                    new Vector3(0f, 1.2f, 0.5f);

                cookingCanvasObj.transform.localRotation =
                    Quaternion.Euler(0f, 90f, 0f);
            }

            cookingCanvasObj.transform.localScale =
                Vector3.one * 0.002f;

            GameObject bgObj =
                new GameObject("LoadingBG");

            bgObj.transform.SetParent(
                cookingCanvasObj.transform,
                false
            );

            Image bgImg =
                bgObj.AddComponent<Image>();

            bgImg.color =
                new Color(0.2f, 0.2f, 0.2f, 0.8f);

            RectTransform bgRect =
                bgObj.GetComponent<RectTransform>();

            bgRect.sizeDelta =
                new Vector2(500, 40);

            bgRect.anchoredPosition =
                new Vector2(0, 50);

            GameObject fillObj =
                new GameObject("LoadingFill");

            fillObj.transform.SetParent(
                bgObj.transform,
                false
            );

            loadingFill =
                fillObj.AddComponent<Image>();

            loadingFill.color = Color.green;

            RectTransform fillRect =
                fillObj.GetComponent<RectTransform>();

            fillRect.anchorMin =
                new Vector2(0, 0);

            fillRect.anchorMax =
                new Vector2(0, 1);

            fillRect.pivot =
                new Vector2(0, 0.5f);

            fillRect.sizeDelta =
                new Vector2(0, 0);

            fillRect.anchoredPosition =
                Vector2.zero;

            bringFoodBtnObj =
                new GameObject("BringFoodButton");

            bringFoodBtnObj.transform.SetParent(
                cookingCanvasObj.transform,
                false
            );

            Image btnImg =
                bringFoodBtnObj.AddComponent<Image>();

            btnImg.color =
                new Color(1f, 0.6f, 0f);

            RectTransform btnRect =
                bringFoodBtnObj
                    .GetComponent<RectTransform>();

            btnRect.sizeDelta =
                new Vector2(350, 80);

            btnRect.anchoredPosition =
                new Vector2(0, -30);

            BoxCollider col =
                bringFoodBtnObj
                    .AddComponent<BoxCollider>();

            col.isTrigger = true;
            col.size =
                new Vector3(350, 80, 20);

            TouchBringFoodTrigger trigger =
                bringFoodBtnObj
                    .AddComponent<TouchBringFoodTrigger>();

            trigger.runner = this;

            GameObject textObj =
                new GameObject("Text");

            textObj.transform.SetParent(
                bringFoodBtnObj.transform,
                false
            );

            Text bringFoodBtnText =
                textObj.AddComponent<Text>();

            bringFoodBtnText.font =
                GetKoreanUIFont();

            bringFoodBtnText.fontSize = 40;
            bringFoodBtnText.color = Color.white;
            bringFoodBtnText.alignment =
                TextAnchor.MiddleCenter;

            bringFoodBtnText.text =
                "음식 가져오기";

            RectTransform textRect =
                textObj.GetComponent<RectTransform>();

            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = Vector2.zero;

            cookingCanvasObj.SetActive(false);
        }
    }
}
