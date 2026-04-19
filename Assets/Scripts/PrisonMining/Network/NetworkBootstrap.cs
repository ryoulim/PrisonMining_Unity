using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

namespace PrisonMining.Network
{
    /// <summary>
    /// 네트워크 시작 메뉴.
    ///
    /// [학습 포인트]
    /// ─ Host : 서버 역할 + 자기 자신도 클라이언트 1명으로 참여 (=Server + Client_0)
    /// ─ Server: Dedicated Server 모드 (렌더링 없이 서버 로직만)
    /// ─ Client: 다른 호스트/서버에 접속만 하는 클라이언트
    ///
    /// 이 프로젝트는 호스트 권위(Host-Authoritative) 모델로 설계되어 있어서
    /// 실제 모바일에서는 Host 하나가 Dedicated Server + Client 역할을 겸합니다.
    /// Dedicated Server 배포 시에는 NetworkManager.Singleton.StartServer()로만 기동하고
    /// 이 메뉴는 개발/테스트 용도로만 씁니다.
    ///
    /// 씬 설정: 이 컴포넌트를 NetworkManager와 같은 오브젝트(또는 형제)에 붙이세요.
    /// </summary>
    public class NetworkBootstrap : MonoBehaviour
    {
        [Header("연결 설정")]
        [Tooltip("클라이언트 접속 대상 IP")]
        [SerializeField] private string _address = "127.0.0.1";
        [Tooltip("접속 포트")]
        [SerializeField] private ushort _port    = 7777;

        [Header("자동 시작")]
        [Tooltip("빌드된 Dedicated Server에선 자동으로 StartServer() 호출")]
        [SerializeField] private bool _autoStartServerInHeadless = true;

        private bool _started;

        private void Start()
        {
#if UNITY_SERVER || UNITY_EDITOR
            // Dedicated Server 빌드는 커맨드라인 -mlapi server 옵션으로도 자동 시작
            if (_autoStartServerInHeadless && Application.isBatchMode)
            {
                StartServer();
            }
#endif
        }

        // ─────────────────────────────────────────
        // OnGUI 디버그 메뉴 — 실제 게임 UI가 아니라 개발 테스트용
        // ─────────────────────────────────────────
        private void OnGUI()
        {
            if (NetworkManager.Singleton == null) return;
            if (_started) return;

            GUILayout.BeginArea(new Rect(20, 20, 260, 220), GUI.skin.box);
            GUILayout.Label("── NGO Bootstrap ──", GUI.skin.label);

            _address = GUILayout.TextField(_address);
            string portStr = GUILayout.TextField(_port.ToString());
            if (ushort.TryParse(portStr, out var p)) _port = p;

            if (GUILayout.Button("Host (Server + Local Client)"))  StartHost();
            if (GUILayout.Button("Server (Dedicated)"))            StartServer();
            if (GUILayout.Button("Client (Connect)"))              StartClient();

            GUILayout.EndArea();
        }

        // ─────────────────────────────────────────
        // 시작 헬퍼
        // ─────────────────────────────────────────
        public void StartHost()
        {
            ConfigureTransport();
            NetworkManager.Singleton.StartHost();
            _started = true;
        }

        public void StartServer()
        {
            ConfigureTransport();
            NetworkManager.Singleton.StartServer();
            _started = true;
        }

        public void StartClient()
        {
            ConfigureTransport();
            NetworkManager.Singleton.StartClient();
            _started = true;
        }

        private void ConfigureTransport()
        {
            var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
            if (transport != null)
                transport.SetConnectionData(_address, _port);
        }
    }
}
