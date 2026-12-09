using UnityEngine;

namespace Hutan.Ritual
{
    public sealed class RitualHUD : MonoBehaviour
    {
        [SerializeField] private IncenseInventory _inventory;
        [SerializeField] private RitualManager _manager;
        [SerializeField] private TMPro.TextMeshProUGUI _status;
        [Header("Kunci Peti")]
        [SerializeField] private KeyInventory _keys;
        [SerializeField] private PlayerInteract _interactor;
        [Tooltip("Root indikator kunci; aktif hanya saat pemain membawa kunci.")]
        [SerializeField] private GameObject _keyIndicator;
        [Tooltip("Teks pesan singkat (opsional). Jika kosong, pesan ditampilkan di teks status.")]
        [SerializeField] private TMPro.TextMeshProUGUI _message;
        [SerializeField] private float _messageDuration = 2.5f;
        private string _currentMessage;
        private float _messageUntil;

        private void OnEnable()
        {
            if (_inventory != null)
            {
                if (_keys == null) _keys = _inventory.GetComponent<KeyInventory>();
                if (_interactor == null) _interactor = _inventory.GetComponent<PlayerInteract>();
                _inventory.Changed += Refresh;
            }
            if (_manager != null) _manager.Changed += Refresh;
            if (_keys != null) _keys.Changed += Refresh;
            if (_interactor != null) _interactor.Feedback += ShowMessage;
            Refresh();
        }
        private void OnDisable()
        {
            if (_inventory != null) _inventory.Changed -= Refresh;
            if (_manager != null) _manager.Changed -= Refresh;
            if (_keys != null) _keys.Changed -= Refresh;
            if (_interactor != null) _interactor.Feedback -= ShowMessage;
        }
        private void Update()
        {
            if (_currentMessage != null && Time.unscaledTime >= _messageUntil)
            {
                _currentMessage = null;
                Refresh();
            }
        }
        public void ShowMessage(string message)
        {
            _currentMessage = message;
            _messageUntil = Time.unscaledTime + _messageDuration;
            Refresh();
        }
        public void Refresh()
        {
            bool hasKey = _keys != null && _keys.HasKey;
            if (_keyIndicator != null) _keyIndicator.SetActive(hasKey);
            if (_message != null) _message.text = _currentMessage ?? string.Empty;
            if (_inventory == null || _manager == null || _status == null) return;
            string text = "RITUAL DUPA  " + _manager.PlacedCount + "/7\n" +
                (_inventory.HasIncense ? "Dibawa: 1 dupa" : "Dibawa: kosong");
            if (_keyIndicator == null && _keys != null) text += "\nKunci peti: " + (hasKey ? "ada" : "belum ada");
            if (_message == null && _currentMessage != null) text += "\n<color=#FFD966>" + _currentMessage + "</color>";
            _status.text = text;
        }
    }
}
