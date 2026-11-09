using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 목록 줄이 자리를 옮길 때 순간이동하지 않고, 살짝 지나쳤다가 돌아오는 탄성으로 움직이게 합니다.
/// 메뉴판 줄 끌기(MenuRowDrag)와 불러오기 목록 끌기(ProjectRowDrag)가 같이 씁니다.
///
/// 레이아웃 그룹이 줄을 새 자리로 옮긴 직후 MoveFrom(줄, 옮기기 전 위치)를 부르면,
/// 줄을 옛 위치로 되돌려 놓고 새 자리까지 용수철처럼 움직입니다.
/// 움직이는 도중에 레이아웃이 다시 자리를 바꾸면 그 새 자리를 목표로 이어서 움직입니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class UiSpring : MonoBehaviour
{
    // 임계 감쇠(2√k ≈ 36)보다 작은 감쇠라서 목표를 살짝 지나쳤다 돌아온다.
    private const float Stiffness = 320f;
    private const float Damping = 22f;
    private const float StopDistance = 0.3f;
    private const float StopSpeed = 3f;
    private const float ScaleStop = 0.0005f;

    private RectTransform rect;

    private bool moving;
    private Vector2 target;
    private Vector2 position;
    private Vector2 velocity;
    private Vector2 lastWritten;

    private bool scaling;
    private Vector3 baseScale = Vector3.one;
    private float scale = 1f;
    private float scaleTarget = 1f;
    private float scaleVelocity;

    private static UiSpring Get(RectTransform target)
    {
        UiSpring spring = target.GetComponent<UiSpring>();
        if (spring == null)
        {
            spring = target.gameObject.AddComponent<UiSpring>();
            spring.rect = target;
            spring.baseScale = target.localScale;
        }
        spring.rect = target;
        return spring;
    }

    /// <summary>줄이 지금 위치(새 자리)까지 from에서부터 탄성 있게 움직이게 합니다.</summary>
    public static void MoveFrom(RectTransform target, Vector2 from)
    {
        if (target == null) return;
        UiSpring spring = Get(target);
        Vector2 to = target.anchoredPosition;
        if ((from - to).sqrMagnitude < 0.01f && !spring.moving) return;

        if (!spring.moving) spring.velocity = Vector2.zero;
        spring.target = to;
        spring.position = from;
        spring.moving = true;
        target.anchoredPosition = from;
        spring.lastWritten = from;
        spring.enabled = true;
    }

    /// <summary>움직임을 멈추고 목표 자리에 바로 둡니다. 끌기 시작한 줄처럼 직접 옮길 줄에 씁니다.</summary>
    public static void Stop(RectTransform target)
    {
        UiSpring spring = target != null ? target.GetComponent<UiSpring>() : null;
        if (spring == null || !spring.moving) return;
        target.anchoredPosition = spring.target;
        spring.moving = false;
        spring.velocity = Vector2.zero;
    }

    /// <summary>움직이는 중이면 도착할 자리, 아니면 지금 위치. 놓일 순서를 정할 때 흔들리지 않게 씁니다.</summary>
    public static Vector2 RestingPosition(RectTransform target)
    {
        UiSpring spring = target != null ? target.GetComponent<UiSpring>() : null;
        return spring != null && spring.moving ? spring.target : target.anchoredPosition;
    }

    /// <summary>원래 크기의 몇 배로 탄성 있게 커지거나 돌아갑니다. 1이면 원래 크기.</summary>
    public static void ScaleTo(RectTransform target, float multiplier)
    {
        if (target == null) return;
        UiSpring spring = Get(target);
        if (!spring.scaling && Mathf.Approximately(spring.scale, 1f))
            spring.baseScale = target.localScale;
        spring.scaleTarget = multiplier;
        spring.scaling = true;
        spring.enabled = true;
    }

    /// <summary>부모 아래 줄들의 지금 위치를 적어 둡니다(skip은 빼고). 레이아웃을 다시 계산하기 직전에 부릅니다.</summary>
    public static Dictionary<RectTransform, Vector2> Capture(RectTransform parent, RectTransform skip)
    {
        var positions = new Dictionary<RectTransform, Vector2>();
        if (parent == null) return positions;
        for (int i = 0; i < parent.childCount; i++)
        {
            RectTransform child = parent.GetChild(i) as RectTransform;
            if (child == null || child == skip || !child.gameObject.activeSelf) continue;
            positions[child] = child.anchoredPosition;
        }
        return positions;
    }

    /// <summary>Capture로 적어 둔 위치에서 지금(새 레이아웃) 자리까지 줄들을 탄성 있게 움직입니다.</summary>
    public static void AnimateFrom(Dictionary<RectTransform, Vector2> positions)
    {
        foreach (KeyValuePair<RectTransform, Vector2> pair in positions)
            MoveFrom(pair.Key, pair.Value);
    }

    private void LateUpdate()
    {
        if (rect == null)
        {
            enabled = false;
            return;
        }

        float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);

        if (moving)
        {
            // 레이아웃이 그사이 자리를 다시 정했으면 그 자리를 새 목표로 삼는다.
            if ((rect.anchoredPosition - lastWritten).sqrMagnitude > 0.0001f)
                target = rect.anchoredPosition;

            Vector2 acceleration = -Stiffness * (position - target) - Damping * velocity;
            velocity += acceleration * dt;
            position += velocity * dt;
            if ((position - target).magnitude < StopDistance && velocity.magnitude < StopSpeed)
            {
                position = target;
                velocity = Vector2.zero;
                moving = false;
            }
            rect.anchoredPosition = position;
            lastWritten = position;
        }

        if (scaling)
        {
            float acceleration = -Stiffness * (scale - scaleTarget) - Damping * scaleVelocity;
            scaleVelocity += acceleration * dt;
            scale += scaleVelocity * dt;
            if (Mathf.Abs(scale - scaleTarget) < ScaleStop && Mathf.Abs(scaleVelocity) < ScaleStop * 10f)
            {
                scale = scaleTarget;
                scaleVelocity = 0f;
                scaling = false;
            }
            rect.localScale = baseScale * scale;
        }

        if (!moving && !scaling)
            enabled = false;
    }
}
