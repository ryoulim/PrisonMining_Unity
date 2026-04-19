using Unity.Netcode.Components;
using UnityEngine;

namespace PrisonMining.Network
{
    /// <summary>
    /// Owner 권위 NetworkTransform.
    ///
    /// [학습 포인트]
    /// NGO의 기본 NetworkTransform은 "서버만 위치를 쓰고 클라이언트는 읽기 전용" 모드.
    /// 그대로 쓰면 클라이언트가 MovePosition으로 자기 캐릭터를 움직여도
    /// 다음 네트워크 틱에 서버 위치(스폰 자리)가 덮어써져서 캐릭터가 안 움직이는 것처럼 보임.
    ///
    /// 이 서브클래스는 "Owner가 쓰고 서버/다른 클라이언트는 읽기 전용" 으로 반전.
    /// NGO 공식 멀티플레이어 샘플(Boss Room 등)에서 사용하는 표준 패턴입니다.
    ///
    /// 단점: Owner(클라이언트)가 보낸 위치를 서버가 검증 없이 그대로 신뢰하므로
    /// 핵/순간이동에 취약. 프로덕션이면 서버 권위 이동 + 클라 예측/재조정이 정석이지만
    /// 이 학습 프로젝트는 단순성을 우선.
    /// </summary>
    [DisallowMultipleComponent]
    public class ClientNetworkTransform : NetworkTransform
    {
        protected override bool OnIsServerAuthoritative() => false;
    }
}
