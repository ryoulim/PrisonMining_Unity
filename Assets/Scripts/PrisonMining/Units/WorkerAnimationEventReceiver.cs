using UnityEngine;
using PrisonMining.Core;

namespace PrisonMining.Units
{
    /// <summary>
    /// PrisonerWorkerAI의 Animator가 붙은 자식 오브젝트에 자동으로 추가됩니다.
    /// 채굴 애니메이션 이벤트(MineHit)를 받아 PrisonerWorkerAI로 중계합니다.
    /// </summary>
    public class WorkerAnimationEventReceiver : MonoBehaviour
    {
        [HideInInspector] public PrisonerWorkerAI worker;

        // 애니메이션 이벤트: 타격 판정 프레임
        public void MineHit()
        {
            SoundManager.Instance?.PlayOneShot("Mining", 1f / 5f);
            worker?.MineHit();
        }
    }
}
