using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// SimulationRunner의 환경 오브젝트 검색 기능을 담당
    ///
    /// 주요 기능
    /// - 손님 생성 위치 검색
    /// - 주방 UI 위치 검색
    /// - 현재 환경 또는 씬에서 이름으로 오브젝트 검색
    /// </summary>
    public partial class SimulationRunner
    {
        /// <summary>
        /// 손님 생성 지점과 주방 UI 지점을 환경에서 찾음
        /// Inspector에 직접 연결된 값이 있으면 그대로 사용
        /// </summary>
        private void CreateEnvironment()
        {
            if (guestSpawnPoint == null)
            {
                guestSpawnPoint =
                    FindInEnvironment("GuestSpawnPoint");
            }

            if (kitchenUIPoint == null)
            {
                kitchenUIPoint =
                    FindInEnvironment("KitchenUIPoint");
            }
        }

        /// <summary>
        /// 현재 환경의 자식 또는 씬 전체에서
        /// 지정한 이름의 Transform을 찾음
        /// </summary>
        /// <param name="objectName">찾을 오브젝트 이름</param>
        /// <returns>찾은 Transform. 없으면 null</returns>
        private Transform FindInEnvironment(
            string objectName
        )
        {
            if (currentEnvironment != null)
            {
                Transform found =
                    currentEnvironment.transform.Find(objectName);

                if (found != null)
                {
                    return found;
                }

                Transform[] children =
                    currentEnvironment
                        .GetComponentsInChildren<Transform>(true);

                foreach (Transform child in children)
                {
                    if (child.name == objectName)
                    {
                        return child;
                    }
                }
            }

            GameObject sceneObj =
                GameObject.Find(objectName);

            if (sceneObj != null)
            {
                return sceneObj.transform;
            }

            return null;
        }
    }
}
