using UnityEngine;

namespace PrisonMining
{
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public float smoothSpeed = 10f; // 현재는 사용하지 않지만 확장을 위해 남겨둠

        private float initialY;

        private void Start()
        {
            // 처음에 설정된 카메라의 절대 높이(Y)를 기준으로 고정
            initialY = transform.position.y;
        }

        private void LateUpdate()
        {
            if (target == null) return;

            // 플레이어와 카메라의 Y 높이 차이를 계산
            float heightDif = initialY - target.position.y;

            // 카메라가 아래를 바라보는 각도(forward.y)에 비례하여 중심에 플레이어가 오도록 떨어질 실제 거리(Distance) 자동 연산
            // (forward.y 가 내려다보는 방향이면 음수이므로 역수로 나눔)
            float requiredDistance = heightDif / -transform.forward.y;

            // 회전은 유지한 채, 대상에서 계산된 거리만큼 반대(뒤쪽)로 뺀 값을 카메라의 새 위치로 지정
            Vector3 desiredPosition = target.position - transform.forward * requiredDistance;
            
            // Y값은 initialY로 완벽하게 유지되면서 XZ가 정확히 중앙으로 맞춰짐
            transform.position = desiredPosition;
        }
    }
}
