using UnityEngine;

namespace PrisonMining.Player
{
    /// <summary>
    /// 도구가 부착될 소켓 위치 마커. 캐릭터의 손 본 등에 붙입니다.
    /// MiningTool.socketName과 일치하는 소켓에 도구가 자동으로 부착됩니다.
    /// 캐릭터마다 소켓 위치가 달라도 socketName만 같으면 올바른 위치에 부착됩니다.
    /// </summary>
    public class ToolSocket : MonoBehaviour
    {
        [Tooltip("소켓 식별자. 도구의 MiningTool.socketName과 일치해야 합니다.")]
        public string socketName = "RightHand";
    }
}
