using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Simulation.Compiler;

namespace Simulation
{
    public class TouchAdvanceTrigger : MonoBehaviour
    {
        public SimulationRunner runner;
        private void OnTriggerEnter(Collider other)
        {
            // UI끼리의 충돌, 손님 캡슐(배경)과의 충돌로 인해 즉시 넘어가는 현상 방지
            // (VR 컨트롤러의 손은 보통 isTrigger=true 이므로 isTrigger 조건으로 막으면 안 됨)
            if (other.GetComponent<TestGuest>() != null) return;
            if (other.gameObject.name.Contains("Guest")) return;
            if (other.gameObject.name.Contains("Canvas")) return;
            if (other.gameObject.name.Contains("Text")) return;

            if (runner != null) runner.NotifyTouch();
        }
    }

    public class TouchBringFoodTrigger : MonoBehaviour
    {
        public SimulationRunner runner;
        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<TestGuest>() != null) return;
            if (other.gameObject.name.Contains("Guest")) return;
            if (other.gameObject.name.Contains("Canvas")) return;
            if (other.gameObject.name.Contains("Text")) return;

            if (runner != null) runner.OnBringFoodClicked();
        }
    }

    public class TouchTableTrigger : MonoBehaviour
    {
        
                        float elapsed = 0f;
                        while (elapsed < waitTime)
                        {
                            elapsed += Time.deltaTime;
                            float progress = Mathf.Clamp01(elapsed / waitTime);
                            loadingFill.rectTransform.anchorMax = new Vector2(progress, 1);
                            yield return null;
                        }

                        HideSubtitle();
                        bringFoodBtnObj.SetActive(true); // Show button
                        
                        isBringFoodClicked = false;
                        
                        // VR 컨트롤러 터치 또는 마우스 클릭 대기
                        while (!isBringFoodClicked)
                        {
                            bool next = false;
#if ENABLE_LEGACY_INPUT_MANAGER
                            if (Input.GetKeyDown(KeyCode.Space)) next = true;
                            if (Input.GetMouseButtonDown(0)) next = true;
#endif
#if ENABLE_INPUT_SYSTEM
                            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.spaceKey.wasPressedThisFrame) next = true;
                            if (UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame) next = true;
#endif
                            if (next) break;
                            yield return null;
                        }

                        cookingCanvasObj.SetActive(false);

                        // 음식 오브젝트 생성 및 들기
                        if (heldFoodObj != null)