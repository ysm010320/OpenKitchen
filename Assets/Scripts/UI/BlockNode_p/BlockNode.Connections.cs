namespace NodeSystem
{
    /// <summary>
    /// BlockNode와 연결된 입력·출력 핀의 연결선 위치 갱신을 담당
    /// </summary>
    public partial class BlockNode
    {
        /// <summary>
        /// 이 블록의 모든 입력 핀과 출력 핀을 순회하며 연결선 위치를 갱신
        /// </summary>
        public void UpdateAllConnections()
        {
            foreach (NodePin pin in inputPins)
            {
                if (pin != null)
                {
                    pin.UpdateLinePositions();
                }
            }

            foreach (NodePin pin in outputPins)
            {
                if (pin != null)
                {
                    pin.UpdateLinePositions();
                }
            }
        }
    }
}
