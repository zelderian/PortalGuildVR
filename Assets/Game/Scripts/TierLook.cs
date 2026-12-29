using UnityEngine;

namespace Guild
{
    /// <summary>One thing made of stone, bronze, iron or steel: shows the model of the needed tier.</summary>
    public class TierLook : MonoBehaviour
    {
        public GameObject[] looks; // from the first tier

        int shown = -1;

        public void Show(int tier)
        {
            tier = Mathf.Clamp(tier, 1, looks.Length) - 1;
            if (tier == shown) return;
            shown = tier;
            for (int i = 0; i < looks.Length; i++) looks[i].SetActive(i == tier);
        }
    }
}
