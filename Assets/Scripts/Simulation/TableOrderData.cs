using System;
using System.Collections.Generic;
using UnityEngine;

namespace Simulation
{
    [Serializable]
    public class TableOrderData
    {
        public int tableId;
        public string menuName;
        public float cookDuration;
        public float cookElapsed;
        public bool isCooking;
        public bool isReady;
        public bool isServed;
        public bool isEating;
        public bool isFinished;
        [NonSerialized] public GameObject foodObject;
        [NonSerialized] public List<GameObject> servedFoodObjects =
            new List<GameObject>();

        public float Progress =>
            cookDuration <= 0f ? 1f : cookElapsed / cookDuration;
    }
}
