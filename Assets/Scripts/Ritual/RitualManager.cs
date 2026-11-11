using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hutan.Ritual
{
    public sealed class RitualManager : MonoBehaviour
    {
        private readonly HashSet<RitualStone> _stones = new HashSet<RitualStone>();
        private readonly HashSet<RitualStone> _filled = new HashSet<RitualStone>();
        public const int RequiredIncense = 7;
        public int PlacedCount => _filled.Count;
        public bool Completed { get; private set; }
        public event Action Changed;

        public void Initialize(RitualStone[] stones)
        {
            _stones.Clear();
            _filled.Clear();
            Completed = false;
            foreach (var stone in stones)
            {
                if (stone == null || !_stones.Add(stone)) continue;
                stone.Initialize(OnPlaced);
            }
            if (_stones.Count != RequiredIncense) Debug.LogError("Ritual harus memiliki tepat tujuh batu unik", this);
            Changed?.Invoke();
        }

        private void OnPlaced(RitualStone stone)
        {
            if (Completed || !_stones.Contains(stone) || !stone.Filled || !_filled.Add(stone)) return;
            if (_filled.Count == RequiredIncense)
            {
                Completed = true;
            }
            Changed?.Invoke();
        }
    }
}
