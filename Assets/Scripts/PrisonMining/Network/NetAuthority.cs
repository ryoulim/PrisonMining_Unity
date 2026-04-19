using Unity.Netcode;

namespace PrisonMining.Network
{
    /// <summary>
    /// 네트워크 권위 판정 헬퍼.
    ///
    /// [학습 포인트 — 점진적 마이그레이션]
    /// 씬 스케일의 매니저/AI를 전부 NetworkBehaviour로 바꾸지 않고도 네트워크 환경에서
    /// 안전하게 동작하도록 하려면, "이 로직은 서버에서만 돌려야 한다"는 판정이 필요합니다.
    /// 이 헬퍼는 그 판정을 한 줄로 축약해 줍니다.
    ///
    ///   if (!NetAuthority.IsServerOrOffline) return;
    ///
    /// 의미: 네트워크가 시작되지 않았으면(=싱글플레이) 그냥 실행, 시작됐으면 서버에서만 실행.
    /// 개발 중에는 NetworkManager 없이도 기존 씬을 돌려볼 수 있고,
    /// Host/Server 환경에선 클라이언트 측의 중복 실행을 차단합니다.
    /// </summary>
    public static class NetAuthority
    {
        /// <summary>네트워크가 돌고 있지 않거나, 서버에서 호출되었으면 true.</summary>
        public static bool IsServerOrOffline
        {
            get
            {
                var nm = NetworkManager.Singleton;
                if (nm == null) return true;               // NetworkManager 없음 → 싱글
                if (!nm.IsListening) return true;          // 접속 전 → 싱글
                return nm.IsServer;                        // Host 포함
            }
        }

        /// <summary>네트워크가 돌고 있지 않거나, 이 객체의 오너에서 호출되었으면 true.</summary>
        public static bool IsOwnerOrOffline(NetworkBehaviour nb)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening) return true;
            return nb != null && nb.IsOwner;
        }
    }
}
