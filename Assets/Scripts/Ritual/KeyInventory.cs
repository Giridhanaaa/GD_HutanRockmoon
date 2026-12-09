using System;
using UnityEngine;

namespace Hutan.Ritual
{
    /// <summary>Menyimpan status kunci peti yang dibawa pemain.</summary>
    public sealed class KeyInventory : MonoBehaviour
    {
        public bool HasKey { get; private set; }
        public event Action Changed;

        public void ResetSession()
        {
            HasKey = false;
            Changed?.Invoke();
        }

        public bool TryTakeKey()
        {
            if (HasKey) return false;
            HasKey = true;
            Changed?.Invoke();
            return true;
        }

        public bool TryUseKey()
        {
            if (!HasKey) return false;
            HasKey = false;
            Changed?.Invoke();
            return true;
        }
    }
}
