using UnityEngine;
using Unity.Netcode.Components;

namespace PrisonMining.Network
{
    /// <summary>
    /// Owner 권위 NetworkAnimator.
    ///
    /// [학습 포인트]
    /// NGO의 기본 NetworkAnimator는 서버 권위. 서버에서 Animator.SetBool/SetTrigger 를 호출해야
    /// 다른 클라에 복제됩니다.
    /// 이 프로젝트는 Owner가 자기 캐릭터의 애니메이션을 로컬에서 재생하는 구조라
    /// Owner 권위로 뒤집어 주는 게 자연스럽습니다 (ClientNetworkTransform과 같은 패턴).
    ///
    /// Player 프리팹에 이 컴포넌트를 붙이면:
    /// - Owner의 Animator 파라미터(IsMoving, IsMining 등)가 자동으로 모든 클라에 복제
    /// - 리모트 플레이어 아바타의 Animator가 Owner 쪽 파라미터를 그대로 반영해 같은 애니메이션 재생
    ///
    /// 주의:
    /// - NetworkAnimator는 파라미터 변경만 복제하고 애니메이션 스테이트 자체는 각 클라 Animator가 로컬 계산
    /// - 그래서 Animator Controller가 모든 클라에 동일해야 함 (프리팹으로 공유되니 문제 없음)
    /// - Trigger 파라미터는 자동 감지가 덜 확실해서 NetworkAnimator.SetTrigger() 명시적 호출 권장
    /// </summary>
    [DisallowMultipleComponent]
    public class OwnerNetworkAnimator : NetworkAnimator
    {
        protected override bool OnIsServerAuthoritative() => false;
    }
}
