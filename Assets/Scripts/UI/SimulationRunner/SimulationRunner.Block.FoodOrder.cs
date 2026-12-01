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

            // 예전 블록의 주문 시작 대화는 지웠습니다.
            yield break;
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

            // 예전 블록의 주문 대화는 지웠습니다.
            Debug.Log($"[OrderFood] {foodName} 주문");
            isFirstFood = false;
            yield break;
        }
    }
}
