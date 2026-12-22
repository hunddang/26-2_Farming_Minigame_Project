using System;
using System.Collections.Generic;
using UnityEngine;

namespace NightCafe
{
    [RequireComponent(typeof(CafeInteractable))]
    public sealed class CafeStorage : MonoBehaviour
    {
        [Serializable]
        public struct Stock
        {
            public InventoryItem item;
            public CafeInteractable source;
        }

        public Stock[] stock;
        public int day;
        public GameObject nearbyLabel;
        internal readonly List<InventoryItem> deposited = new();

        public CafeInteractable Interaction => GetComponent<CafeInteractable>();
    }
}
