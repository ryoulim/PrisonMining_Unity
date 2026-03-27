using UnityEngine;
using PrisonMining.Core;

namespace PrisonMining
{
    /// <summary>
    /// 애니메이션 이벤트는 반드시 Animator가 붙은 오브젝트의 컴포넌트에서 수신됩니다.
    /// PlayerController는 플레이어 루트에 있으므로, 이 컴포넌트가 GraphicModel에 붙어
    /// 이벤트를 대신 받은 후 PlayerController에 중계합니다.
    /// </summary>
    public class AnimationEventReceiver : MonoBehaviour
    {
        public PlayerController playerController;

        // 애니메이션 이벤트: 12프레임 타이밍 - 바위 타격 판정
        public void MineHit()
        {
            SoundManager.Instance?.PlayOneShot("Mining");
            if (playerController != null) playerController.MineHit();
        }

        // 애니메이션 이벤트: 마지막 프레임 - (폴링 방식으로 전환되어 PlayerController 호출 불필요)
        public void MineEnd() { }
    }
}
