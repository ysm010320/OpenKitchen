using System.Collections;
using UnityEngine;
using Unity.XR.CoreUtils;
using Simulation.Compiler;

namespace Simulation
{
    /// <summary>
    /// 음식 조리와 서빙 대기 블록 실행 기능입니다.
    ///
    /// 담당 블록
    /// - MakeFood
    /// - WaitFood
    /// </summary>
    public partial class SimulationRunner
    {
        /// <summary>
        /// 조리 시작 안내 대화를 표시합니다.
        /// </summary>
        private IEnumerator ExecuteMakeFoodBlock(
            CommandData cmd
        )
        {
            ShowSubtitle(
                "주방장: 주문하신 메뉴를 조리 중입니다. " +
                "잠시만 기다려 주세요.\n" +
                "<size=30>(좌클릭 또는 컨트롤러 버튼을 누르세요!)</size>"
            );

            yield return StartCoroutine(
                WaitDialogueAdvance(true)
            );

            HideSubtitle();
        }

        /// <summary>
        /// 지정된 시간 동안 조리 진행률을 표시하고,
        /// 음식 가져오기와 테이블 서빙이 완료될 때까지 기다립니다.
        /// </summary>
        private IEnumerator ExecuteWaitFoodBlock(
            CommandData cmd
        )
        {
            if (cookingCanvasObj == null)
            {
                CreateCookingUI();
            }

            cookingCanvasObj.SetActive(true);
            bringFoodBtnObj.SetActive(false);

            loadingFill.rectTransform.anchorMax =
                new Vector2(0, 1);

            ShowSubtitle(
                "주방장: 요리 중입니다... 조리대로 이동하세요.\n" +
                "<size=30>[이동: WASD, 컨트롤러 / " +
                "회전: 우클릭 드래그,고개 회전]</size>"
            );

            SetPlayerInteractive(true);

            float waitTime =
                Mathf.Max(1f, cmd.count);

            float elapsed = 0f;

            while (elapsed < waitTime)
            {
                elapsed += Time.deltaTime;

                float progress =
                    Mathf.Clamp01(
                        elapsed / waitTime
                    );

                loadingFill.rectTransform.anchorMax =
                    new Vector2(progress, 1);

                yield return null;
            }

            HideSubtitle();
            bringFoodBtnObj.SetActive(true);
            isBringFoodClicked = false;

            while (!isBringFoodClicked)
            {
                bool next = false;

#if ENABLE_LEGACY_INPUT_MANAGER
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    next = true;
                }

                if (Input.GetMouseButtonDown(0))
                {
                    next = true;
                }
#endif

#if ENABLE_INPUT_SYSTEM
                if (
                    UnityEngine.InputSystem.Keyboard.current != null &&
                    UnityEngine.InputSystem.Keyboard.current
                        .spaceKey.wasPressedThisFrame
                )
                {
                    next = true;
                }

                if (
                    UnityEngine.InputSystem.Mouse.current != null &&
                    UnityEngine.InputSystem.Mouse.current
                        .leftButton.wasPressedThisFrame
                )
                {
                    next = true;
                }
#endif

                if (next)
                {
                    break;
                }

                yield return null;
            }

            cookingCanvasObj.SetActive(false);

            if (rightHandFood.foodObj != null)
            {
                Destroy(rightHandFood.foodObj);
                rightHandFood.foodObj = null;
            }

            if (basicChickenFoodPrefab != null)
            {
                rightHandFood.foodObj =
                    Instantiate(basicChickenFoodPrefab);

                rightHandFood.foodObj.name = "Chicken";
            }
            else
            {
                Debug.LogError(
                    "[Food] Chicken Prefab이 연결되지 않았습니다."
                );

                yield break;
            }

            if (Camera.main != null)
            {
                rightHandFood.foodObj.transform.SetParent(
                    Camera.main.transform,
                    false
                );

                rightHandFood.foodObj.transform.localPosition =
                    new Vector3(
                        0.5f,
                        -0.3f,
                        0.8f
                    );
            }
            else if (foodSpawnPoint != null)
            {
                rightHandFood.foodObj.transform.position =
                    foodSpawnPoint.position;
            }

            rightHandFood.orderTableId = -1;
            rightHandFood.unit = null;
            rightHandFood.isHolding = true;
            rightHandFood.isServed = false;

            ShowSubtitle(
                "주방장: 음식이 준비되었습니다!\n" +
                "<size=30>손님이 있는 테이블로 " +
                "다가가 터치하세요.</size>"
            );

            while (!rightHandFood.isServed)
            {
                yield return null;
            }

            HideSubtitle();

            ShowGuestSubtitle(
                "손님: 감사합니다!\n" +
                "<size=30>(좌클릭 또는 컨트롤러 버튼을 누르세요!!)</size>"
            );

            yield return StartCoroutine(
                WaitDialogueAdvance(true)
            );

            HideGuestSubtitle();
            SetPlayerInteractive(true);
        }

        /// <summary>
        /// 플레이어 이동 가능 여부를 설정합니다.
        /// </summary>
        private void SetPlayerInteractive(
            bool isInteractive
        )
        {
            XROrigin xrOrigin = FindFirstObjectByType<XROrigin>(
                FindObjectsInactive.Exclude
            );
            Transform playerRoot = xrOrigin != null
                ? xrOrigin.transform
                : Camera.main != null
                    ? Camera.main.transform.root
                    : null;

            if (playerRoot == null)
            {
                return;
            }

            PlayerLocomotion loco =
                playerRoot.GetComponent<PlayerLocomotion>();

            if (loco != null)
            {
                if (xrOrigin != null && xrOrigin.Camera != null)
                {
                    loco.xrCamera = xrOrigin.Camera.transform;
                }

                loco.isInteractivePhase =
                    isInteractive;
            }
        }
    }
}
