using System;
using System.Collections.Generic;
using UnityEngine;

namespace Guild
{
    /// <summary>Shows the structures of the settlement: the list comes from the host, the models are made here.</summary>
    public class StructureSet : MonoBehaviour
    {
        public StructureView[] prefabs; // in Structure order

        readonly Dictionary<int, StructureView> views = new Dictionary<int, StructureView>();
        readonly List<int> gone = new List<int>();

        public static StructureSet Instance { get; private set; }
        public IEnumerable<StructureView> Views => views.Values;

        void Awake() => Instance = this;

        void Update()
        {
            World world = World.Instance;
            if (world == null) return;
            foreach (Placed placed in world.Structures)
            {
                if (!views.TryGetValue(placed.Id, out StructureView view))
                {
                    view = Instantiate(prefabs[(int)placed.Type], placed.Position, placed.Rotation);
                    views[placed.Id] = view;
                }
                view.Show(placed);
            }
            if (views.Count == world.Structures.Count) return;
            gone.Clear();
            foreach (int id in views.Keys) if (!world.TryGetStructure(id, out _)) gone.Add(id);
            foreach (int id in gone)
            {
                if (views[id] != null) Destroy(views[id].gameObject);
                views.Remove(id);
            }
        }

        public StructureView Nearest(Vector3 from, float range, Func<StructureView, bool> fits)
        {
            StructureView best = null;
            foreach (StructureView view in views.Values)
            {
                if (view == null || !fits(view)) continue;
                float distance = Victims.Flat(view.transform.position - from).magnitude;
                if (distance >= range) continue;
                range = distance;
                best = view;
            }
            return best;
        }

        /// <summary>Where villagers bring what they gathered: the closest depot or the heart of the settlement.</summary>
        public Vector3 DepotFor(Vector3 from)
        {
            Vector3 core = Places.Instance.core.position;
            StructureView depot = Nearest(from, Victims.Flat(core - from).magnitude, v => v.Data.Built && v.Data.Type == Structure.Depot);
            return depot != null ? depot.transform.position : core;
        }
    }
}
