using System.Collections;
using UnityEngine;
using Simulation.Compiler;

namespace Simulation
{
    /// <summary>
    /// 음식 선택 및 주문 블록 실행 기능입니다.
    ///
    /// 담당 블록
    /// - ChooseFood
    /// - OrderFood
    /// </summary>
    public partial class SimulationRunner
    {
        /// <summary>
        /// ChooseFood 블록의 음식 종류 수를 저장하고
        /// 주문 시작 대화를 진행합니다.
        /// </summary>
        private IEnumerator ExecuteChooseFoodBlock(
            CommandData cmd
        )
        {
            selectedFoodCount = cmd.count;

            if (selectedFoodCount <= 0)
            {
                selectedFoodCount = 1;
            }

            isFirstFood = true;
            hasOrderedFood = false;

            ShowSubtitle(
                "주방장: 주문 도와드릴까요?\n" +
                "<size=30>(좌클릭 또는 컨트롤러 버튼을 누르세요!)</size>"
            );

            yield return StartCoroutine(
                WaitDialogueAdvance(true)
            );

            HideSubtitle();

            ShowGuestSubtitle(
                $"손님: 네, {selectedFoodCount}가지 주문할게요.\n" +
                "<size=30>(좌클릭 또는 컨트롤러 버튼을 누르세요!)</size>"
            );

            yield return StartCoroutine(
                WaitDialogueAdvance(true)
            );

            HideGuestSubtitle();
        }

        /// <summary>
        /// OrderFood 블록에 입력된 음식 이름으로
        /// 첫 주문 또는 추가 주문 대화를 진행합니다.
        /// </summary>
        private IEnumerator ExecuteOrderFoodBlock(
            CommandData cmd
        )
        {
            string foodName =
                (cmd.textParam ?? "").Trim();

            if (string.IsNullOrEmpty(foodName))
            {
                foodName = "치킨";
            }

            if (!hasOrderedFood)
            {
                hasOrderedFood = true;
                isFirstFood = true;
            }

            if (isFirstFood)
            {
                ShowGuestSubtitle(
                    $"손님: {foodName} 하나 주세요.\n" +
                    "<size=30>(좌클릭 또는 컨트롤러 버튼을 누르세요!)</size>"
                );

                yield return StartCoroutine(
                    WaitDialogueAdvance(true)
                );

                HideGuestSubtitle();

                ShowSubtitle(
                    "주방장: 네, 알겠습니다.\n" +
                    "<size=30>(좌클릭 또는 컨트롤러 버튼을 누르세요!)</size>"
                );

                yield return StartCoroutine(
                    WaitDialogueAdvance(true)
                );

                HideSubtitle();

                isFirstFood = false;
            }
            else
            {
                ShowGuestSubtitle(
                    $"손님: 그리고 {foodName}도 주세요.\n" +
                    "<size=30>(좌클릭 또는 컨트롤러 버튼을 누르세요!)</size>"
                );

                yield return StartCoroutine(
                    WaitDialogueAdvance(true)
                );

                HideGuestSubtitle();

                ShowSubtitle(
                    $"주방장: 네, {foodName}도 함께 준비해 드리겠습니다.\n" +
                    "<size=30>(좌클릭 또는 컨트롤러 버튼을 누르세요!)</size>"
                );

                yield return StartCoroutine(
                    WaitDialogueAdvance(true)
                );

                HideSubtitle();
            }
        }
    }
}
