/// <summary>
/// 플레이어 조작법 안내 문구 (일시정지·라운드 시작 UI 공용)
/// </summary>
public static class GameplayControlsText
{
    public const string Body =
        "A / D : 좌우 이동\n" +
        "Space : 점프\n" +
        "마우스 좌클릭 : 근접 공격\n" +
        "마우스 우클릭 : 사격\n" +
        "Shift : 대시\n" +
        "S : 숙이기\n\n" +
        "Esc : 일시정지";

    public const string InGameHint =
        "인게임에서는 Esc 화면에서\n조작법을 확인하실 수 있습니다.";

    public static string BuildFirstStartBriefing()
    {
        return Body + "\n\n" + InGameHint;
    }
}
