using System.Collections.Generic;
using UnityEngine;

namespace CandyKart.Systems
{
    /// <summary>
    /// A plain prefab pool. Instances are created once, parented under a holder and
    /// then switched on and off - nothing is ever instantiated or destroyed while the
    /// run is live, which is what keeps the frame time flat on mobile.
    /// </summary>
    public sealed class PrefabPool
    {
        private readonly GameObject _prefab;
        private readonly Transform _holder;
        private readonly Stack<GameObject> _idle;
        private readonly List<GameObject> _all;

        public int TotalCreated => _all.Count;
        public IReadOnlyList<GameObject> All => _all;

        public PrefabPool(GameObject prefab, Transform holder, int prewarm)
        {
            _prefab = prefab;
            _holder = holder;
            _idle = new Stack<GameObject>(Mathf.Max(1, prewarm));
            _all = new List<GameObject>(Mathf.Max(1, prewarm));

            for (int i = 0; i < prewarm; i++) _idle.Push(Create());
        }

        private GameObject Create()
        {
            GameObject go = Object.Instantiate(_prefab, _holder);
            go.name = $"{_prefab.name} ({_all.Count:00})";
            go.SetActive(false);
            _all.Add(go);
            return go;
        }

        /// <summary>Takes an instance from the pool, growing it if the prewarm ran dry.</summary>
        public GameObject Take()
        {
            GameObject go = _idle.Count > 0 ? _idle.Pop() : Create();
            go.SetActive(true);
            return go;
        }

        public T Take<T>() where T : Component => Take().GetComponent<T>();

        public void Return(GameObject go)
        {
            if (go == null) return;
            go.SetActive(false);
            if (go.transform.parent != _holder) go.transform.SetParent(_holder, false);
            _idle.Push(go);
        }

        public void Return(Component component)
        {
            if (component != null) Return(component.gameObject);
        }

        /// <summary>Switches every live instance off and hands them all back.</summary>
        public void ReturnAll()
        {
            _idle.Clear();
            for (int i = 0; i < _all.Count; i++)
            {
                GameObject go = _all[i];
                if (go == null) continue;
                go.SetActive(false);
                _idle.Push(go);
            }
        }
    }
}
