using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;


public class HandAnimation : MonoBehaviour
{
    public InputActionProperty leftPinch;
    public InputActionProperty leftGrip;

    public InputActionProperty rightPinch;
    public InputActionProperty rightGrip;

    public Animator animator;

    private void OnEnable()
    {
        leftPinch.action?.Enable();
        leftGrip.action?.Enable();
        rightPinch.action?.Enable();
        rightGrip.action?.Enable();
    }

    void Update()
    {
        if (animator == null) return;

        // 맨손(핸드 트래킹)이 추적 중이면 그 손의 주먹/핀치 값을, 아니면 컨트롤러 입력을 씁니다.
        bool leftHandTracked = HandTrackingBridge.TryGet(true, out float leftHandGrip, out float leftHandPinch);
        bool rightHandTracked = HandTrackingBridge.TryGet(false, out float rightHandGrip, out float rightHandPinch);

        float leftTriggerValue = leftHandTracked ? leftHandPinch : leftPinch.action.ReadValue<float>();
        animator.SetFloat("Left Trigger", leftTriggerValue);

        float leftGripValue = leftHandTracked ? leftHandGrip : leftGrip.action.ReadValue<float>();
        animator.SetFloat("Left Grip", leftGripValue);


        float rightTriggerValue = rightHandTracked ? rightHandPinch : rightPinch.action.ReadValue<float>();
        animator.SetFloat("Right Trigger", rightTriggerValue);

        float rightGripValue = rightHandTracked ? rightHandGrip : rightGrip.action.ReadValue<float>();
        animator.SetFloat("Right Grip", rightGripValue);
    }
}
