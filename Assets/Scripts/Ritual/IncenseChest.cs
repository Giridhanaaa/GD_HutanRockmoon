using UnityEngine;

namespace Hutan.Ritual
{
    public sealed class IncenseChest : MonoBehaviour, IInteractable
    {
        [SerializeField] private int _initialStock = 4;
        [SerializeField] private Transform _lid;
        [SerializeField] private GameObject[] _stockVisuals;
        [SerializeField] private PickupItem _pickupPrefab;
        [SerializeField] private PickupItem[] _storedItems;
        [Tooltip("Jika aktif, peti terkunci sampai pemain membawa kunci.")]
        [SerializeField] private bool _requiresKey = true;
        public int Stock { get; private set; }
        public bool Locked { get; private set; }
        public bool RequiresKey => _requiresKey;
        private Quaternion _closedRotation;
        private bool _cached;

        public bool TryUnlock(KeyInventory keys)
        {
            if (!Locked) return true;
            if (keys == null || !keys.TryUseKey()) return false;
            Locked = false;
            OpenLid();
            return true;
        }
        /// <summary>Dipakai spawner runtime yang tidak memunculkan kunci.</summary>
        public void SetRequiresKey(bool value)
        {
            _requiresKey = value;
            if (!value && Locked) { Locked = false; }
        }
        public bool TryTakeIncense(PlayerInteract player)
        {
            if (Locked || Stock <= 0 || player == null || player.IsHolding) return false;
            bool authored = _storedItems != null && _storedItems.Length == _initialStock;
            if (!authored && _pickupPrefab == null) return false;
            var pickup = authored ? _storedItems[Stock - 1] : Instantiate(_pickupPrefab, transform.position, Quaternion.identity, transform.parent);
            if (pickup == null) return false;
            if (!player.TryHold(pickup)) { if (!authored) Destroy(pickup.gameObject); return false; }
            Stock--;
            OpenLid();
            RefreshVisuals();
            return true;
        }
        private void Awake() { CacheLid(); ResetSession(); }
        private void CacheLid()
        {
            if (_cached) return;
            if (_lid != null) _closedRotation = _lid.localRotation;
            _cached = true;
        }
        private void OpenLid()
        {
            if (_lid != null) _lid.localRotation = _closedRotation * Quaternion.Euler(65f, 0f, 0f);
        }
        public void ResetSession()
        {
            CacheLid();
            Stock = _initialStock;
            Locked = _requiresKey;
            if (_lid != null) _lid.localRotation = _closedRotation;
            if (_storedItems != null)
                foreach (var item in _storedItems) if (item != null) item.PrepareStored();
            RefreshVisuals();
        }
        public string GetPrompt(IncenseInventory inventory)
        {
            if (Locked) return "Peti terkunci — cari kuncinya";
            if (Stock == 0) return "Peti kosong";
            return inventory.HasIncense ? "Tangan penuh — taruh dupa dahulu" : "[E] Ambil dupa dari peti (" + Stock + " tersisa)";
        }
        public string Interact(IncenseInventory inventory)
        {
            if (Locked) return "Peti terkunci — cari kuncinya";
            if (Stock <= 0) return "Peti kosong";
            if (!inventory.TryTakeIncense()) return "Hanya bisa membawa satu dupa";
            Stock--;
            OpenLid();
            RefreshVisuals();
            return "Dupa diambil dari peti — " + Stock + " tersisa";
        }
        private void RefreshVisuals()
        {
            if (_stockVisuals == null) return;
            for (int i = 0; i < _stockVisuals.Length; i++)
                if (_stockVisuals[i] != null) _stockVisuals[i].SetActive(i < Stock);
        }
    }
}
