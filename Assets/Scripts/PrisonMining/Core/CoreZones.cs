using UnityEngine;
using System.Collections;
using PrisonMining.Player;

namespace PrisonMining
{
    public class MineZone : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player"))
                PlayerController.Instance?.GetComponent<PlayerToolController>()?.SetToolActive(true);
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player"))
                PlayerController.Instance?.GetComponent<PlayerToolController>()?.SetToolActive(false);
        }
    }

    public class CraftStation : MonoBehaviour
    {
        public float craftingDelay = 1f;
        public int requiredOre = 2; // 수갑 하나 제작에 필요한 광물

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                StartCoroutine(CraftingRoutine());
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                StopAllCoroutines();
            }
        }

        private IEnumerator CraftingRoutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(craftingDelay);

                var inv = Player.PlayerInventory.Instance;
                if (inv.Ores >= requiredOre)
                {
                    if (inv.AddHandcuffs(1)) // 수갑 획득 (한도 체크 포함)
                    {
                        inv.UseOres(requiredOre);
                        Debug.Log($"수갑 1개 제작! 현재 수갑: {inv.Handcuffs}");
                    }
                }
            }
        }
    }
}
