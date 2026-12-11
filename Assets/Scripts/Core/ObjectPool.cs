using System.Collections.Generic;
using UnityEngine;

namespace SortIt.Core
{
    /// <summary>
    /// Zero-allocation reusable component pool for particles, droplets, bubbles, and tubes.
    /// </summary>
    public sealed class ObjectPool<T> where T : Component
    {
        private readonly T _prefab;
        private readonly Transform _container;
        private readonly Stack<T> _inactive = new Stack<T>(16);
        private readonly List<T> _allSpawned = new List<T>(16);

        public ObjectPool(T prefab, Transform container, int initialPrewarm = 0)
        {
            _prefab = prefab;
            _container = container;

            for (int i = 0; i < initialPrewarm; i++)
            {
                T item = CreateInstance();
                item.gameObject.SetActive(false);
                _inactive.Push(item);
            }
        }

        public T Get(Vector3 worldPos, Quaternion rotation)
        {
            T item = null;
            while (_inactive.Count > 0 && item == null)
                item = _inactive.Pop();

            if (item == null)
                item = CreateInstance();

            item.transform.SetPositionAndRotation(worldPos, rotation);
            item.gameObject.SetActive(true);
            return item;
        }

        public void Release(T item)
        {
            if (item == null)
                return;

            item.gameObject.SetActive(false);
            if (_container != null)
                item.transform.SetParent(_container, false);
            if (!_inactive.Contains(item))
                _inactive.Push(item);
        }

        public void ReleaseAll()
        {
            _inactive.Clear();
            for (int i = 0; i < _allSpawned.Count; i++)
            {
                T item = _allSpawned[i];
                if (item == null)
                    continue;
                item.gameObject.SetActive(false);
                if (_container != null)
                    item.transform.SetParent(_container, false);
                _inactive.Push(item);
            }
        }

        private T CreateInstance()
        {
            T instance = Object.Instantiate(_prefab, _container);
            _allSpawned.Add(instance);
            return instance;
        }
    }
}
