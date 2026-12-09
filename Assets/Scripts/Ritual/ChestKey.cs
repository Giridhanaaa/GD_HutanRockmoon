using UnityEngine;

namespace Hutan.Ritual
{
    /// <summary>Kunci di dunia yang harus diambil pemain untuk membuka peti dupa.</summary>
    public sealed class ChestKey : MonoBehaviour
    {
        [SerializeField] private Transform _visual;
        [SerializeField] private float _spinSpeed = 90f;
        [SerializeField] private float _bobHeight = .08f;
        [SerializeField] private float _bobSpeed = 2f;
        private Vector3 _visualHome;
        private bool _cached;
        public bool Collected { get; private set; }

        private void Awake() { Cache(); }
        private void Cache()
        {
            if (_cached) return;
            if (_visual != null) _visualHome = _visual.localPosition;
            _cached = true;
        }

        public void ResetSession()
        {
            Cache();
            Collected = false;
            if (_visual != null) _visual.localPosition = _visualHome;
            gameObject.SetActive(true);
        }

        public bool TryCollect(KeyInventory keys)
        {
            if (Collected || keys == null || !keys.TryTakeKey()) return false;
            Collected = true;
            gameObject.SetActive(false);
            return true;
        }

        private void Update()
        {
            if (_visual == null) return;
            _visual.Rotate(0f, _spinSpeed * Time.deltaTime, 0f, Space.World);
            var p = _visualHome;
            p.y += Mathf.Sin(Time.time * _bobSpeed) * _bobHeight;
            _visual.localPosition = p;
        }
    }
}
