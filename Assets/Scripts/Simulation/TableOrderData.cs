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
        public List<string> menuNames = new List<string>();
        public float cookDuration;
        public float cookElapsed;
        public bool isCooking;
        public bool isReady;
        public bool isServed;
        public bool isEating;
        public bool isFinished;
        [NonSerialized] public float cookingStartedAt = -1f;
        [NonSerialized] public bool incidentSelectionMade;
        [NonSerialized] public GameObject foodObject;
        [NonSerialized] public List<GameObject> foodObjects =
            new List<GameObject>();
        [NonSerialized] public int servedDishCount;
        [NonSerialized] public bool willIncidentOccur;
        [NonSerialized] public bool incidentTriggered;
        [NonSerialized] public bool incidentSucceeded;
        [NonSerialized] public bool incidentFailed;
        [NonSerialized] public int readyKitchenSlotIndex = -1;
        [NonSerialized] public List<GameObject> servedFoodObjects =
            new List<GameObject>();

        public float Progress =>
            cookDuration <= 0f ? 1f : cookElapsed / cookDuration;
    }
}
