using UnityEngine;

namespace Guild
{
    /// <summary>One of the bodies that a villager can have, with clothes, weapons and tools.</summary>
    public class VillagerLook : MonoBehaviour
    {
        public Puppet puppet;
        public Renderer[] clothes;
        public GameObject[] kits;  // weapons in Job order, then hats in the same order
        public GameObject[] tools; // hatchet, pickaxe, hammer
        public GameObject load;    // bag on the back
    }
}
