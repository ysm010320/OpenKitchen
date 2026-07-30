namespace Simulation
{
    /// <summary>
    /// 손님 한 명의 현재 서비스 진행 상태입니다.
    /// 불만 시스템은 이 상태를 확인하여 적절한 손님만 대상으로 선택합니다.
    /// </summary>
    public enum GuestState
    {
        Entering,
        WaitingForTable,
        WaitingForOrder,
        WaitingForFood,
        Eating,
        Leaving
    }
}
